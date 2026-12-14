using EC2BUnofficialPatch.Features.Mechanics.MapExtend;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Config;
using EC2BUnofficialPatch.Core;
using EC2BUnofficialPatch.Services.EventCompatibility;
using EC2BUnofficialPatch.Features.Mechanics;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EC2BUnofficialPatch.Services
{
    /// <summary>
    /// 所有已启用 Mod 的原版类型 *Cfg.json 热重载。
    /// 每个文件独立保留上一次有效文档；单个坏文件不会阻断其他 Mod，最终 CfgMap 仍事务替换。
    /// </summary>
    internal static class GameModCfgHotReload
    {
        private static readonly object SyncRoot = new object();
        private static readonly FieldInfo CfgMapsField = AccessTools.Field(typeof(ModCtrl), "cfgMaps");
        private static readonly List<ModCfgSource> Sources = new List<ModCfgSource>();
        private static readonly HashSet<string> SourceKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, Dictionary<int, object>> _baseMaps;
        private static Dictionary<int, List<int>> _baseMapFloors;
        private static Dictionary<string, HashSet<int>> _appliedModIds;
        private static Dictionary<string, AcceptedCfgFile> _acceptedFiles;
        private static Dictionary<string, string> _fileFingerprints;
        private static List<string> _orderedFileKeys;
        private static ModCtrl _owner;
        private static bool _retryFloors;
        // 原版可能已经接纳了出错文件中的部分条目，不能用残缺的来源集替换该表。
        private static readonly Dictionary<string, string> MissingBaseline =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static void RecordSource(ulong modId, string originalCfgPath)
        {
            if (MapExtendCompatibility.RecordSharedSource(modId, originalCfgPath)) return;
            if (string.IsNullOrWhiteSpace(originalCfgPath) || !Path.IsPathRooted(originalCfgPath)) return;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(originalCfgPath).TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch { return; }

            string key = modId + "|" + fullPath;
            lock (SyncRoot)
            {
                if (SourceKeys.Add(key)) Sources.Add(new ModCfgSource(modId, fullPath));
            }
        }

        public static void CaptureBaseBeforeModMerge(ModCtrl __instance)
        {
            if (__instance == null || CfgMapsField == null) return;
            lock (SyncRoot)
            {
                if (_baseMaps != null) return;
                _owner = __instance;
                _baseMaps = CaptureAllCfgMaps();
                _baseMapFloors = CaptureBaseMapFloors(_baseMaps);
                _appliedModIds = ReadRawCfgMaps(__instance).ToDictionary(
                    pair => NormalizeConfigName(pair.Key),
                    pair => new HashSet<int>(pair.Value.Keys),
                    StringComparer.Ordinal);
                _acceptedFiles = new Dictionary<string, AcceptedCfgFile>(StringComparer.OrdinalIgnoreCase);
                _fileFingerprints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    List<CfgFileDescriptor> files = EventIdCompatibilityService.TakeStartupFiles() ?? DiscoverFiles();
                    _orderedFileKeys = files.Select(file => file.Key).ToList();
                    foreach (CfgFileDescriptor file in files)
                    {
                        try
                        {
                            _acceptedFiles[file.Key] = ParseFile(file);
                            _fileFingerprints[file.Key] = file.Fingerprint;
                        }
                        catch (Exception)
                        {
                            // 启动时保留原版表，用户按 F9 重新解析时再报告文件错误。
                            MissingBaseline[file.Key] = file.ConfigName;
                        }
                    }
                    PatchLog.Info(
                        "优化模块-.json热重载已捕获原版 CFG 基线：" +
                        $"maps={_baseMaps.Count}, modTypes={_appliedModIds.Count}, " +
                        $"enabledMods={Sources.Count}, cfgFiles={files.Count}");
                }
                catch (Exception exception)
                {
                    PatchLog.Warning("优化模块-.json热重载建立普通 Mod CFG 文件基线失败：" + DescribeError(exception));
                }
            }
        }

        internal static JsonHotReloadResult Reload()
        {
            lock (SyncRoot)
            {
                if (_baseMaps == null || _owner == null)
                    return JsonHotReloadResult.Skip("游戏尚未完成 Mod CFG 初始化");
                if (_orderedFileKeys == null)
                    return JsonHotReloadResult.Failed("普通 CFG 来源扫描未完成，保留原版数据，请检查启动日志");
                if (Sources.Count == 0 && !_retryFloors)
                    return JsonHotReloadResult.Skip("当前没有已启用 Mod 的 CFG 来源");
                try
                {
                    List<CfgFileDescriptor> orderedFiles = DiscoverFiles();
                    Dictionary<string, CfgFileDescriptor> current = orderedFiles.ToDictionary(
                        file => file.Key, StringComparer.OrdinalIgnoreCase);
                    string[] changedKeys = FindChangedKeys(current);
                    if (changedKeys.Length == 0 && !_retryFloors && MissingBaseline.Count == 0)
                        return JsonHotReloadResult.Skip("普通 Mod CFG 未变化");

                    var candidate = new Dictionary<string, AcceptedCfgFile>(
                        _acceptedFiles ?? new Dictionary<string, AcceptedCfgFile>(),
                        StringComparer.OrdinalIgnoreCase);
                    var changes = new List<CfgFileChange>();
                    var rejected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string key in changedKeys)
                    {
                        candidate.TryGetValue(key, out AcceptedCfgFile previous);
                        if (!current.TryGetValue(key, out CfgFileDescriptor descriptor))
                        {
                            candidate.Remove(key);
                            CfgFileChange deleted = Compare(previous, null);
                            if (deleted.HasChanges) changes.Add(deleted);
                            continue;
                        }

                        try
                        {
                            AcceptedCfgFile parsed = ParseFile(descriptor);
                            candidate[key] = parsed;
                            CfgFileChange change = Compare(previous, parsed);
                            if (change.HasChanges) changes.Add(change);
                        }
                        catch (Exception exception)
                        {
                            rejected.Add(key);
                            PatchLog.Error(
                                "优化模块-普通 Mod CFG 热重载文件失败，已保留该文件上一次有效注册：" +
                                $"mod={descriptor.ModId}, type={descriptor.ConfigName}, " +
                                $"file={descriptor.DisplayPath}, reason={DescribeError(exception)}");
                        }
                    }

                    var blocked = new HashSet<string>(MissingBaseline
                        .Where(pair => current.ContainsKey(pair.Key) && !candidate.ContainsKey(pair.Key))
                        .Select(pair => pair.Value), StringComparer.Ordinal);
                    var affected = new HashSet<string>(changes.Select(change => change.ConfigName), StringComparer.Ordinal);
                    affected.UnionWith(MissingBaseline.Values);
                    affected.ExceptWith(blocked);
                    changes.RemoveAll(change => blocked.Contains(change.ConfigName));

                    // 暂缓整张缺少基线的表。保留旧文档和指纹，修好后 F9 可重新比较。
                    var nextFingerprints = new Dictionary<string, string>(_fileFingerprints, StringComparer.OrdinalIgnoreCase);
                    foreach (string key in changedKeys)
                    {
                        if (rejected.Contains(key)) continue;
                        string name = current.TryGetValue(key, out CfgFileDescriptor file)
                            ? file.ConfigName : _acceptedFiles[key].ConfigName;
                        if (blocked.Contains(name))
                        {
                            if (_acceptedFiles.TryGetValue(key, out AcceptedCfgFile old)) candidate[key] = old;
                            else candidate.Remove(key);
                        }
                        else if (file == null) nextFingerprints.Remove(key);
                        else nextFingerprints[key] = file.Fingerprint;
                    }

                    var orderedKeys = orderedFiles.Select(file => file.Key).ToList();
                    bool rebuild = !blocked.Contains("MapCfg") && (_retryFloors ||
                        (affected.Count > 0 && (PluginConfig.MapExtend?.Value == true ||
                        PluginConfig.MapFloorHierarchyExtension?.Value == true || MapExtendCompatibility.FloorProvider != null)));
                    if (affected.Count > 0 || rebuild)
                    {
                        CollisionPlan startup = EventIdCompatibilityService.StartupPlan;
                        if (startup != null || EventIdCompatibilityService.Standalone)
                        {
                            try { CheckCompatibility(startup, changes, affected, candidate); }
                            catch (InvalidOperationException ex)
                            {
                                return JsonHotReloadResult.Failed("修改涉及事件 ID 兼容，请重启游戏。普通 CFG 未写入：" + ex.Message);
                            }
                        }
                        ReloadPlan plan = BuildPlan(orderedFiles, candidate, startup, affected);
                        ApplyPlan(plan, affected, () =>
                        {
                            if (affected.Contains("FuncCfg")) MapExtendCompatibility.EnsureActiveFunction();
                            if (rebuild) RebuildMapFloors(orderedKeys, candidate);
                        });
                        if (rebuild) _retryFloors = false;
                        foreach (string key in MissingBaseline.Keys.Where(k => affected.Contains(MissingBaseline[k])).ToArray())
                            MissingBaseline.Remove(key);
                    }
                    _acceptedFiles = candidate;
                    _fileFingerprints = nextFingerprints;
                    _orderedFileKeys = orderedKeys;
                    foreach (CfgFileChange change in changes)
                    {
                        PatchLog.Info(
                            "优化模块-普通 Mod CFG 已热重载：" +
                            $"mod={change.ModId}, type={change.ConfigName}, " +
                            $"新增={FormatIds(change.Added)}, 修改={FormatIds(change.Modified)}, " +
                            $"删除={FormatIds(change.Removed)}, file={change.DisplayPath}");
                    }
                    if (rejected.Count > 0)
                        return JsonHotReloadResult.Failed($"解析失败={rejected.Count}，已应用有效变更={changes.Count}，" +
                            "保留失败文件的旧数据，可修正后按 F9 重试");
                    if (affected.Count == 0 && !rebuild) return JsonHotReloadResult.Skip("文件内容语义未变化");
                    int changedEntries = changes.Sum(change =>
                        change.Added.Count + change.Modified.Count + change.Removed.Count);
                    return JsonHotReloadResult.Completed(
                        changes.Count, changedEntries,
                        $"变更文件={changes.Count}, 启用Mod={Sources.Count}, 解析错误={rejected.Count}");
                }
                catch (Exception exception)
                {
                    return JsonHotReloadResult.Failed(DescribeError(exception));
                }
            }
        }

        internal static MapFloorRebuildResult RebuildMapFloors()
        {
            lock (SyncRoot)
            {
                _retryFloors = true;
                if (_baseMaps == null || _orderedFileKeys == null)
                    throw new InvalidOperationException("地图配置基线不完整，保留原版地图数据");
                if (MissingBaseline.ContainsValue("MapCfg"))
                    return MapFloorRebuildResult.Empty;
                MapFloorRebuildResult result = RebuildMapFloors(_orderedFileKeys, _acceptedFiles);
                _retryFloors = false;
                return result;
            }
        }

        private static MapFloorRebuildResult RebuildMapFloors(
            IReadOnlyList<string> orderedFileKeys,
            IReadOnlyDictionary<string, AcceptedCfgFile> accepted)
        {
            var documents = new List<MapFloorCfgDocument>();
            foreach (string key in orderedFileKeys ?? Array.Empty<string>())
            {
                if (accepted == null ||
                    !accepted.TryGetValue(key, out AcceptedCfgFile file) ||
                    !string.Equals(file.ConfigName, "MapCfg", StringComparison.Ordinal))
                {
                    continue;
                }

                var entries = new List<MapFloorCfgEntry>();
                foreach (KeyValuePair<int, AcceptedCfgEntry> pair in file.Entries)
                    entries.Add(new MapFloorCfgEntry(pair.Key, pair.Value.OriginalFloors));
                documents.Add(new MapFloorCfgDocument(file.ModId, entries));
            }

            return MapExtendCompatibility.RebuildFloors(
                _baseMapFloors,
                documents,
                PluginConfig.MapExtend?.Value == true,
                PluginConfig.MapFloorHierarchyExtension?.Value == true);
        }

        private static List<CfgFileDescriptor> DiscoverFiles()
        {
            var result = new List<CfgFileDescriptor>();
            foreach (ModCfgSource source in Sources)
            {
                string effectivePath = source.OriginalPath;
                var enhancedSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                // Preflight compatibility edits using the same source selection as
                // startup, without deleting or recreating even the overlay cache.
                bool readOnly = EventIdCompatibilityService.Applied || EventIdCompatibilityService.Standalone;
                List<CfgOverlayDecision> decisions;
                if (readOnly) decisions = ModCfgOverridePatches.SelectOverrides(source.OriginalPath);
                else if (ModCfgOverridePatches.TryBuildOverlay(source.ModId, source.OriginalPath,
                    out string overlayPath, out decisions))
                    effectivePath = overlayPath;
                foreach (CfgOverlayDecision decision in decisions)
                    enhancedSources[decision.CanonicalFileName] = decision.SourcePath;

                IEnumerable<string> names = Directory.Exists(effectivePath)
                    ? Directory.GetFiles(effectivePath, "*Cfg.json", SearchOption.TopDirectoryOnly).Select(Path.GetFileName)
                    : Enumerable.Empty<string>();
                if (readOnly)
                    names = names.Where(name => !enhancedSources.ContainsKey(name)).Concat(enhancedSources.Keys);
                foreach (string fileName in names)
                {
                    string configName = Path.GetFileNameWithoutExtension(fileName);
                    Type configType = typeof(Cfg).Assembly.GetType("Config." + configName, false, false);
                    if (configType == null || ResolveCfgMapProperty(configName) == null) continue;
                    string displayPath = enhancedSources.TryGetValue(fileName, out string enhanced)
                        ? enhanced : Path.Combine(source.OriginalPath, fileName);
                    string content;
                    try { content = File.ReadAllText(readOnly ? displayPath : Path.Combine(effectivePath, fileName)); }
                    catch (Exception exception)
                    {
                        throw new IOException(
                            $"无法读取普通 Mod CFG：file={displayPath}, reason={exception.Message}", exception);
                    }
                    result.Add(new CfgFileDescriptor(
                        source.ModId, configName, configType, displayPath, content));
                }
            }
            return result;
        }

        private static AcceptedCfgFile ParseFile(CfgFileDescriptor descriptor)
        {
            JObject document;
            try
            {
                document = EventIdCompatibilityService.Applied
                    ? EventIdCompatibilityService.ParseSource(descriptor.Content)
                    : JObject.Parse(descriptor.Content);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException(
                    $"JSON 解析失败：file={descriptor.DisplayPath}, reason={ModuleHost.GetReason(exception)}",
                    exception);
            }

            var entries = new Dictionary<int, AcceptedCfgEntry>();
            JsonSerializer serializer = JsonSerializer.CreateDefault();
            foreach (JProperty property in document.Properties())
            {
                if (!int.TryParse(property.Name, out int id) || entries.ContainsKey(id))
                {
                    if (EventIdCompatibilityService.Applied)
                        throw new InvalidDataException("事件兼容 CFG 条目 ID 无效或重复：" + property.Name);
                    continue; // 普通加载沿用原版首条优先。
                }
                if (EventIdCompatibilityService.Applied && !(property.Value is JObject))
                    throw new InvalidDataException("CFG 条目格式错误：" + property.Name);
                object typed;
                try { typed = property.Value.ToObject(descriptor.ConfigType, serializer); }
                catch (Exception exception)
                {
                    throw new InvalidDataException(
                        $"CFG 条目反序列化失败：file={descriptor.DisplayPath}, id={id}, " +
                        $"type={descriptor.ConfigType.FullName}, reason={ModuleHost.GetReason(exception)}", exception);
                }
                if (typed == null)
                    throw new InvalidDataException($"CFG 条目为空：file={descriptor.DisplayPath}, id={id}");
                entries[id] = new AcceptedCfgEntry(property.Value.DeepClone(), typed);
            }
            return new AcceptedCfgFile(
                descriptor.ModId, descriptor.ConfigName, descriptor.DisplayPath, entries);
        }

        private static string[] FindChangedKeys(IReadOnlyDictionary<string, CfgFileDescriptor> current)
        {
            Dictionary<string, string> previous = _fileFingerprints ??
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return current.Keys
                .Where(key => !previous.TryGetValue(key, out string fingerprint) ||
                              fingerprint != current[key].Fingerprint)
                .Concat(previous.Keys.Where(key => !current.ContainsKey(key)))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static CfgFileChange Compare(AcceptedCfgFile previous, AcceptedCfgFile current)
        {
            AcceptedCfgFile identity = current ?? previous;
            if (identity == null) return CfgFileChange.Empty;
            IReadOnlyDictionary<int, AcceptedCfgEntry> oldEntries = previous?.Entries ??
                new Dictionary<int, AcceptedCfgEntry>();
            IReadOnlyDictionary<int, AcceptedCfgEntry> newEntries = current?.Entries ??
                new Dictionary<int, AcceptedCfgEntry>();
            int[] added = newEntries.Keys.Except(oldEntries.Keys).OrderBy(id => id).ToArray();
            int[] removed = oldEntries.Keys.Except(newEntries.Keys).OrderBy(id => id).ToArray();
            int[] modified = newEntries.Keys.Intersect(oldEntries.Keys)
                .Where(id => !JToken.DeepEquals(oldEntries[id].Raw, newEntries[id].Raw))
                .OrderBy(id => id).ToArray();
            return new CfgFileChange(
                identity.ModId, identity.ConfigName, identity.DisplayPath,
                added, modified, removed);
        }

        private static void CheckCompatibility(CollisionPlan startup, List<CfgFileChange> changes,
            HashSet<string> tables, Dictionary<string, AcceptedCfgFile> candidate)
        {
            if (tables.Overlaps(MissingBaseline.Values))
                throw new InvalidOperationException("启动时未能完整读取 " + string.Join(", ", tables.Intersect(MissingBaseline.Values)));

            if (startup == null)
            {
                // Standalone owns the mappings. Only rebuild tables that cannot
                // contain transformed declarations or references, including deletions.
                if (tables.Overlaps(CollisionPlan.Tables))
                    throw new InvalidOperationException("独立事件兼容 DLL 管理事件、对白和选项。");
                foreach (var source in _acceptedFiles.Values.Concat(candidate.Values))
                {
                    if (!tables.Contains(source.ConfigName)) continue;
                    foreach (var entry in source.Entries.Values)
                        if (entry.Raw is JObject row)
                            ReferenceRules.Rewrite(source.ConfigName, row, (target, id) => id <= 1 ? id :
                                throw new InvalidOperationException(source.DisplayPath));
                }
                return;
            }

            foreach (var change in changes)
            {
                string mod = change.ModId.ToString();
                candidate.TryGetValue(mod + "|" + change.ConfigName, out var file);
                foreach (int id in change.Added)
                    startup.CheckEdit(mod, change.ConfigName, id, true, (JObject)file.Entries[id].Raw);
                foreach (int id in change.Removed)
                    startup.CheckEdit(mod, change.ConfigName, id, true, null);
                foreach (int id in change.Modified)
                    startup.CheckEdit(mod, change.ConfigName, id, false, (JObject)file.Entries[id].Raw);
            }
        }

        private static ReloadPlan BuildPlan(
            IReadOnlyList<CfgFileDescriptor> orderedFiles,
            IReadOnlyDictionary<string, AcceptedCfgFile> accepted,
            CollisionPlan startup, HashSet<string> changedTables)
        {
            var rawMaps = new Dictionary<string, Dictionary<int, object>>(StringComparer.Ordinal);
            var typedMaps = new Dictionary<string, Dictionary<int, object>>(StringComparer.Ordinal);
            foreach (CfgFileDescriptor descriptor in orderedFiles)
            {
                if (!changedTables.Contains(descriptor.ConfigName)) continue;
                if (!accepted.TryGetValue(descriptor.Key, out AcceptedCfgFile file)) continue;
                if (!rawMaps.TryGetValue(file.ConfigName, out Dictionary<int, object> raw))
                {
                    raw = new Dictionary<int, object>();
                    rawMaps[file.ConfigName] = raw;
                    typedMaps[file.ConfigName] = new Dictionary<int, object>();
                }
                Dictionary<int, object> typed = typedMaps[file.ConfigName];
                string mod = startup == null ? null : file.ModId.ToString();
                foreach (KeyValuePair<int, AcceptedCfgEntry> pair in file.Entries)
                {
                    // An untouched row in the same table may still require its startup view.
                    int id = startup?.Own(mod, file.ConfigName, pair.Key) ?? pair.Key;
                    if (raw.ContainsKey(id)) continue;
                    if (startup != null && startup.Transformed.TryGetValue(
                        CollisionPlan.Key(mod, file.ConfigName, pair.Key), out JObject frozen))
                    {
                        raw[id] = frozen.DeepClone();
                        typed[id] = frozen.ToObject(descriptor.ConfigType);
                    }
                    else
                    {
                        raw[id] = pair.Value.Raw.DeepClone();
                        typed[id] = pair.Value.Typed;
                    }
                }
            }
            return new ReloadPlan(rawMaps, typedMaps);
        }

        private static void ApplyPlan(ReloadPlan plan, HashSet<string> affected, Action finalize)
        {
            var nextIds = new Dictionary<string, HashSet<int>>(_appliedModIds, StringComparer.Ordinal);
            var rollback = new Dictionary<string, Dictionary<int, object>>(StringComparer.Ordinal);
            Dictionary<string, Dictionary<int, object>> liveRaw = ReadRawCfgMaps(_owner);
            // 下方只替换整表引用，不修改旧字典中的条目。
            var rawRollback = new Dictionary<string, Dictionary<int, object>>(liveRaw, liveRaw.Comparer);
            try
            {
                foreach (string configName in affected)
                {
                    IDictionary map = GetCfgMap(configName);
                    if (map == null) throw new MissingMemberException("找不到运行时 CFG Map：" + configName + "Map");
                    rollback[configName] = CloneMap(map);
                    if (_appliedModIds != null &&
                        _appliedModIds.TryGetValue(configName, out HashSet<int> oldIds))
                    {
                        _baseMaps.TryGetValue(configName, out Dictionary<int, object> baseline);
                        foreach (int id in oldIds)
                        {
                            if (plan.TypedMaps.TryGetValue(configName, out var next) && next.ContainsKey(id))
                                continue; // 保留现有条目的字典顺序。
                            if (baseline != null && baseline.TryGetValue(id, out object baseValue)) map[id] = baseValue;
                            else map.Remove(id);
                        }
                    }
                    if (plan.TypedMaps.TryGetValue(configName, out Dictionary<int, object> replacements))
                    {
                        foreach (KeyValuePair<int, object> pair in replacements) map[pair.Key] = pair.Value;
                    }
                }
                foreach (string name in affected)
                {
                    liveRaw.Remove("Config." + name);
                    nextIds.Remove(name);
                    if (!plan.RawMaps.TryGetValue(name, out Dictionary<int, object> raw)) continue;
                    liveRaw["Config." + name] = raw;
                    nextIds[name] = new HashSet<int>(raw.Keys);
                }
                // 子地点重建也属于本次提交，异常时恢复替换前的表，指纹仍保持旧值。
                finalize();
                _appliedModIds = nextIds;
            }
            catch
            {
                foreach (KeyValuePair<string, Dictionary<int, object>> item in rollback)
                {
                    IDictionary map = GetCfgMap(item.Key);
                    if (map == null) continue;
                    map.Clear();
                    foreach (KeyValuePair<int, object> pair in item.Value) map[pair.Key] = pair.Value;
                }
                liveRaw.Clear();
                foreach (KeyValuePair<string, Dictionary<int, object>> pair in rawRollback)
                    liveRaw[pair.Key] = pair.Value;
                throw;
            }
        }

        private static Dictionary<string, Dictionary<int, object>> CaptureAllCfgMaps()
        {
            var result = new Dictionary<string, Dictionary<int, object>>(StringComparer.Ordinal);
            foreach (PropertyInfo property in typeof(Cfg).GetProperties(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!property.Name.EndsWith("CfgMap", StringComparison.Ordinal) ||
                    !typeof(IDictionary).IsAssignableFrom(property.PropertyType)) continue;
                if (!(property.GetValue(null, null) is IDictionary map)) continue;
                result[property.Name.Substring(0, property.Name.Length - 3)] = CloneMap(map);
            }
            return result;
        }

        private static Dictionary<int, List<int>> CaptureBaseMapFloors(
            IReadOnlyDictionary<string, Dictionary<int, object>> maps)
        {
            var result = new Dictionary<int, List<int>>();
            if (maps == null ||
                !maps.TryGetValue("MapCfg", out Dictionary<int, object> mapCfgs))
            {
                return result;
            }

            foreach (KeyValuePair<int, object> pair in mapCfgs)
            {
                if (pair.Value is MapCfg map)
                    result[pair.Key] = map.floors == null ? null : new List<int>(map.floors);
            }
            return result;
        }

        internal static PropertyInfo ResolveCfgMapProperty(string configName) => typeof(Cfg).GetProperty(
            configName + "Map", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static IDictionary GetCfgMap(string configName) =>
            ResolveCfgMapProperty(configName)?.GetValue(null, null) as IDictionary;
        private static Dictionary<int, object> CloneMap(IDictionary map)
        {
            var clone = new Dictionary<int, object>();
            foreach (DictionaryEntry item in map) if (item.Key is int id) clone[id] = item.Value;
            return clone;
        }
        private static Dictionary<string, Dictionary<int, object>> ReadRawCfgMaps(ModCtrl owner) =>
            CfgMapsField?.GetValue(owner) as Dictionary<string, Dictionary<int, object>>
            ?? throw new MissingMemberException("ModCtrl.cfgMaps 不存在或类型已变化");
        private static string NormalizeConfigName(string typeName) =>
            typeName != null && typeName.StartsWith("Config.", StringComparison.Ordinal)
                ? typeName.Substring("Config.".Length) : typeName ?? string.Empty;
        private static string Hash(string content)
        {
            using (SHA256 sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(content ?? string.Empty)));
        }
        private static string DescribeError(Exception exception)
        {
            Exception current = exception is TargetInvocationException && exception.InnerException != null
                ? exception.InnerException : exception;
            return string.IsNullOrWhiteSpace(current.Message)
                ? current.GetType().Name : current.Message.Replace(Environment.NewLine, " ");
        }
        private static string FormatIds(IReadOnlyList<int> ids)
        {
            if (ids == null || ids.Count == 0) return "0";
            string shown = string.Join(",", ids.Take(12));
            return ids.Count > 12 ? $"{ids.Count}[{shown},…]" : $"{ids.Count}[{shown}]";
        }

        private sealed class ModCfgSource
        {
            internal ModCfgSource(ulong modId, string originalPath) { ModId = modId; OriginalPath = originalPath; }
            internal ulong ModId { get; }
            internal string OriginalPath { get; }
        }
        internal sealed class CfgFileDescriptor
        {
            internal CfgFileDescriptor(ulong modId, string configName, Type configType, string displayPath, string content)
            {
                ModId = modId; ConfigName = configName; ConfigType = configType;
                DisplayPath = displayPath; Content = content; Fingerprint = Hash(content);
                Key = modId + "|" + configName;
            }
            internal string Key { get; }
            internal ulong ModId { get; }
            internal string ConfigName { get; }
            internal Type ConfigType { get; }
            internal string DisplayPath { get; }
            internal string Content { get; }
            internal string Fingerprint { get; }
        }
        private sealed class AcceptedCfgFile
        {
            internal AcceptedCfgFile(ulong modId, string configName, string displayPath, Dictionary<int, AcceptedCfgEntry> entries)
            { ModId = modId; ConfigName = configName; DisplayPath = displayPath; Entries = entries; }
            internal ulong ModId { get; }
            internal string ConfigName { get; }
            internal string DisplayPath { get; }
            internal Dictionary<int, AcceptedCfgEntry> Entries { get; }
        }
        private sealed class AcceptedCfgEntry
        {
            internal AcceptedCfgEntry(JToken raw, object typed)
            {
                Raw = raw;
                Typed = typed;
                if (typed is MapCfg map && map.floors != null)
                    OriginalFloors = new List<int>(map.floors);
            }
            internal IReadOnlyList<int> OriginalFloors { get; }
            internal JToken Raw { get; }
            internal object Typed { get; }
        }
        private sealed class CfgFileChange
        {
            internal static readonly CfgFileChange Empty = new CfgFileChange(
                0, string.Empty, string.Empty, Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());
            internal CfgFileChange(ulong modId, string configName, string displayPath, int[] added, int[] modified, int[] removed)
            { ModId = modId; ConfigName = configName; DisplayPath = displayPath; Added = added; Modified = modified; Removed = removed; }
            internal ulong ModId { get; }
            internal string ConfigName { get; }
            internal string DisplayPath { get; }
            internal IReadOnlyList<int> Added { get; }
            internal IReadOnlyList<int> Modified { get; }
            internal IReadOnlyList<int> Removed { get; }
            internal bool HasChanges => Added.Count + Modified.Count + Removed.Count > 0;
        }
        private sealed class ReloadPlan
        {
            internal ReloadPlan(Dictionary<string, Dictionary<int, object>> rawMaps, Dictionary<string, Dictionary<int, object>> typedMaps)
            { RawMaps = rawMaps; TypedMaps = typedMaps; }
            internal Dictionary<string, Dictionary<int, object>> RawMaps { get; }
            internal Dictionary<string, Dictionary<int, object>> TypedMaps { get; }
        }
    }
}
