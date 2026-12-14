using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Config;
using EC2BUnofficialPatch.Core;
using EC2BUnofficialPatch.Features.Mechanics;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EC2BUnofficialPatch.Services.EventCompatibility
{
    /// <summary>Runs after UP's enhanced CFG selection, before native first-wins merging.</summary>
    internal static class EventIdCompatibilityService
    {
        private static bool _enabled;
        private static bool _attempted;
        private static bool _standalone;
        private static CollisionPlan _plan;
        private static CompatibilityCache _cache;
        private static List<GameModCfgHotReload.CfgFileDescriptor> _startupFiles;
        private static Dictionary<string, string> PathsByMod;

        // Deliberately retain the standalone prototype's durable identity registry.
        private static string RegistryPath => Path.Combine(Paths.ConfigPath, "StudentAge.EventCompat", "id-map.json");
        internal static bool Applied => _plan != null;

        internal static void Initialize()
        {
            _enabled = PluginConfig.EventIdCompatibility?.Value == true;
            _standalone = AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
                assembly.GetType("StudentAge.EventCompat.Plugin", false) != null);
            if (_standalone)
                PatchLog.Warning("机制模块-检测到独立事件兼容补丁，UP 不重复映射；涉及事件引用的普通 CFG 修改需重启。请移除独立 DLL，开启 UP 的多mod事件ID兼容并重启。");
            else if (_enabled)
                PatchLog.Registration("机制模块-多mod事件ID兼容已启用：新增事件隔离，原版/DLC覆盖保持原规则。");
        }

        internal static void BeforeLoad(ModCtrl loader, ulong modId, ref string path)
        {
            if (!_enabled || _standalone) return;
            if (!_attempted)
            {
                _attempted = true;
                try { Prepare(loader, modId, path); }
                catch (Exception exception)
                {
                    _plan = null;
                    PathsByMod = null;
                    PatchLog.Error("机制模块-事件ID兼容未应用，本次保留原版加载规则；请修复后重启：" + exception);
                }
            }
            if (_plan == null) return;
            if (!PathsByMod.TryGetValue(modId.ToString(), out string transformed))
                throw new InvalidOperationException("事件兼容计划生成后 Mod 集合发生变化，请重启游戏：" + modId);
            path = transformed;
        }

        private static void Prepare(ModCtrl loader, ulong currentId, string currentPath)
        {
            var provider = Features.Mechanics.MapExtend.MapExtendCompatibility.CfgProvider;
            if (provider != null && provider.Assembly != typeof(GameModCfgHotReload).Assembly)
                throw new InvalidOperationException("普通 CFG 已由外部插件管理，无法保护重映射 ID，请先由 UP 加载。");
            var raw = AccessTools.Field(typeof(ModCtrl), "cfgMaps").GetValue(loader)
                as Dictionary<string, Dictionary<int, object>>;
            if (raw == null || raw.Any(pair => pair.Value.Count != 0))
                throw new InvalidOperationException("介入 Mod CFG 加载过晚，无法可靠捕获原版基线。");
            var baseline = new Dictionary<string, HashSet<int>>();
            foreach (string table in CollisionPlan.Tables)
            {
                var map = typeof(Cfg).GetProperty(table + "Map", BindingFlags.Public | BindingFlags.Static)
                    ?.GetValue(null, null) as IDictionary;
                if (map == null || map.Count == 0)
                    throw new InvalidOperationException("原版配置尚未加载：" + table);
                baseline[table] = new HashSet<int>(map.Keys.Cast<int>());
            }
            var ids = (loader.activeMods ?? new List<ulong>()).Distinct().ToList();
            if (!ids.Contains(currentId)) ids.Add(currentId);
            var mods = new List<ModInput>();
            var files = new List<GameModCfgHotReload.CfgFileDescriptor>();
            foreach (ulong id in ids)
            {
                string path = id == currentId ? currentPath : Path.Combine(ModDirectory(id), "Cfgs", "zh-cn");
                if (id != currentId && ModCfgOverridePatches.TryBuildOverlay(id, path, out string overlay, out _))
                    path = overlay;
                var mod = new ModInput { Id = id.ToString() };
                mods.Add(mod);
                if (!Directory.Exists(path)) continue;
                foreach (string file in Directory.GetFiles(path, "*Cfg.json", SearchOption.TopDirectoryOnly))
                {
                    string table = Path.GetFileNameWithoutExtension(file);
                    Type type = typeof(Cfg).Assembly.GetType("Config." + table);
                    if (type == null) continue;
                    string content = File.ReadAllText(file);
                    // 空的辅助表没有可改写的行。仍由 F9 扫描原文件并提示解析错误。
                    // 三张身份表始终严格校验，避免遗漏存档依赖的声明。
                    if (content.Length == 0 && !CollisionPlan.Tables.Contains(table)) continue;
                    mod.Tables.Add(table, ParseSource(content));
                    if (provider != null && GameModCfgHotReload.ResolveCfgMapProperty(table) != null)
                        files.Add(new GameModCfgHotReload.CfgFileDescriptor(id, table, type, file, content));
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(RegistryPath));
            using (new FileStream(RegistryPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var cache = new CompatibilityCache(Path.Combine(Paths.CachePath, "EC2BUnofficialPatch", "EventCompatibility"));
                try
                {
                    var store = new RegistryStore(RegistryPath);
                    var prepared = new CollisionPlan(mods, baseline, store.Saved);
                    var staged = new Dictionary<string, string>();
                    foreach (ModInput mod in mods)
                    {
                        string target = Path.Combine(cache.DirectoryPath, mod.Id, "Cfgs", "zh-cn");
                        Directory.CreateDirectory(target);
                        foreach (var table in prepared.Output[mod.Id])
                            File.WriteAllText(Path.Combine(target, table.Key + ".json"), table.Value.ToString(Formatting.None));
                        staged.Add(mod.Id, target);
                    }
                    store.Commit(prepared.Registry);
                    prepared.Output.Clear();
                    if (provider == null) prepared.Transformed.Clear();
                    PathsByMod = staged;
                    _startupFiles = files;
                    _cache = cache;
                    _plan = prepared;
                }
                catch { cache.Dispose(); throw; }
            }
            PatchLog.Info("机制模块-事件兼容计划应用：重映射=" + _plan.Report.Count(line => line.StartsWith("REMAP ")));
        }

        private static string ModDirectory(ulong id) => Sdk.PlatformAPI.Platform.Current.GetModInstallPath(id.ToString());

        internal static JObject ParseSource(string content) =>
            JObject.Parse(content, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

        internal static List<GameModCfgHotReload.CfgFileDescriptor> TakeStartupFiles()
        {
            var files = _startupFiles;
            _startupFiles = null;
            return files;
        }

        internal static void Shutdown()
        {
            _startupFiles = null;
            PathsByMod = null;
            _plan = null;
            _attempted = false;
            _cache?.Dispose();
            _cache = null;
        }

        internal static CollisionPlan StartupPlan => _plan;
        internal static bool Standalone => _standalone;

        internal static int Resolve(ulong modId, string table, int id) => _plan?.Resolve(modId.ToString(), table, id) ?? id;
    }
}
