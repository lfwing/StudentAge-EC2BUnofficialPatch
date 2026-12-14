#pragma warning disable CS0649 // Fields populated by JSON or supplied by the synthetic host.
// Test-only host. The loader prefix, compatibility service, ordinary CFG provider,
// F9 polling/dispatch and provider registry are linked from production sources.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EC2BUnofficialPatch.Core;
using EC2BUnofficialPatch.Services;
using EC2BUnofficialPatch.Workshop;

class ModCtrl
{
    public readonly List<ulong> activeMods = new List<ulong> { 10, 20 };
    public readonly Dictionary<string, Dictionary<int, object>> cfgMaps = new();
}
namespace Config
{
    class EvtCfg { public int id; public string title; public List<int> talkId; }
    class TalkCfg { public int id; public string content; }
    class OptionCfg { public int id; }
    class LoveDrawCfg { public int id; public List<int> talkId; }
    class ActionCfg { public int id; public List<List<float>> expReward; }
    class MapCfg { public List<int> floors; }
    class ItemCfg { public int id; public string name; public int talkId; }
    static class Cfg
    {
        public static Dictionary<int, EvtCfg> EvtCfgMap { get; } = new() { [1] = new() { id = 1 } };
        public static Dictionary<int, TalkCfg> TalkCfgMap { get; } = new() { [1] = new() { id = 1 } };
        public static Dictionary<int, OptionCfg> OptionCfgMap { get; } = new() { [1] = new() { id = 1 } };
        public static Dictionary<int, ItemCfg> ItemCfgMap { get; } = new();
        public static Dictionary<int, LoveDrawCfg> LoveDrawCfgMap { get; } = new();
        public static Dictionary<int, MapCfg> MapCfgMap { get; } = new();
        public static Dictionary<int, ActionCfg> ActionCfgMap { get; } = new();
    }
}
namespace BepInEx
{
    static class Paths
    {
        public static string Root;
        public static string ConfigPath => Path.Combine(Root, "config");
        public static string CachePath => Path.Combine(Root, "cache");
        public static string PluginPath => Path.Combine(Root, "plugins");
    }
}
namespace Sdk.PlatformAPI
{
    class Platform
    {
        public static readonly Platform Current = new();
        public string GetModInstallPath(string id) => Path.Combine(BepInEx.Paths.Root, id);
    }
}
namespace UnityEngine.InputSystem
{
    class Keyboard
    {
        public static Keyboard current = new();
        public Keyboard f9Key => this;
        public bool wasPressedThisFrame;
    }
}
namespace HarmonyLib
{
    class Harmony { public void Patch(MethodInfo method, HarmonyMethod prefix) {} }
    class HarmonyMethod { public HarmonyMethod(Type type, string name) {} }
    static class AccessTools
    {
        public static FieldInfo Field(Type type, string name) => type.GetField(name);
        public static MethodInfo Method(Type type, string name, Type[] args = null) => type.GetMethod(name);
    }
}
namespace EC2BUnofficialPatch.Workshop
{
    class ContentRootCatalog { public ContentRoot[] Roots = Array.Empty<ContentRoot>(); }
    class ContentRoot { public string Path; }
    static class FeatureContentDiscovery
    {
        public static IEnumerable<string> ConfigFiles(string root, string feature, string name)
        {
            string path = Path.Combine(root, feature, name);
            if (File.Exists(path)) yield return path;
        }
    }
}
namespace EC2BUnofficialPatch.Core
{
    interface IPluginModule {}
    class ModuleLogItem { public ModuleLogItem(string section, string name) {} }
    class PluginServices { public ContentRootCatalog ContentRoots; }
    class Flag { public bool Value; }
    static class PluginConfig
    {
        public static Flag EventIdCompatibility = new(), JsonHotReload = new() {Value = true},
            MapExtend = new(), MapFloorHierarchyExtension = new(), LoveDrawExternalResources = new(), MinigameMechanics = new();
    }
    static class PatchLog
    {
        public static List<string> Errors = new();
        public static void Info(string message) {}
        public static void Registration(string message) {}
        public static void Warning(string message) {}
        public static void Error(string message) => Errors.Add(message);
    }
    static class ModuleHost { public static string GetReason(Exception error) => error.Message; }
    static class PluginRuntime
    {
        public static int ExtensionCalls;
        public static JsonHotReloadResult ReloadExtensionJson() { ExtensionCalls++; return JsonHotReloadResult.Skip("fixture"); }
    }
    static class BetterAudioJsonHotReload
    {
        public static void EnsureBaseline() {}
        public static JsonHotReloadResult Reload() => JsonHotReloadResult.Skip("fixture");
    }
}
namespace EC2BUnofficialPatch.Features.Mechanics.MapExtend
{
    class MapFloorCfgEntry { public MapFloorCfgEntry(int id, IReadOnlyList<int> floors) {} }
    class MapFloorCfgDocument { public MapFloorCfgDocument(ulong mod, List<MapFloorCfgEntry> rows) {} }
    class MapFloorRebuildResult { public static readonly MapFloorRebuildResult Empty = new(); }
    static class MapExtendCompatibility
    {
        public static Type CfgProvider => typeof(GameModCfgHotReload);
        public static Type FloorProvider => null;
        public static void EnsureCfgCapture(HarmonyLib.Harmony harmony) {}
        public static bool RecordSharedSource(ulong mod, string path) => false;
        public static void EnsureActiveFunction() {}
        public static JsonHotReloadResult ReloadCapturedCfg() => GameModCfgHotReload.Reload();
        public static MapFloorRebuildResult RebuildFloors(Dictionary<int,List<int>> baseline,
            List<MapFloorCfgDocument> docs, bool enabled, bool hierarchy) => MapFloorRebuildResult.Empty;
    }
}
