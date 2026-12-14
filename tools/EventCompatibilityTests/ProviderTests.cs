using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using Config;
using EC2BUnofficialPatch.Core;
using EC2BUnofficialPatch.Features.Mechanics;
using EC2BUnofficialPatch.Features.Optimization;
using EC2BUnofficialPatch.Services;
using EC2BUnofficialPatch.Services.EventCompatibility;
using Newtonsoft.Json.Linq;
using UnityEngine.InputSystem;
using EC2BUnofficialPatch.Workshop;

partial class LogicTests
{
    static string Source(ulong mod) => Path.Combine(Paths.Root, mod.ToString(), "Cfgs", "zh-cn");
    static void Write(ulong mod, string table, string json) =>
        File.WriteAllText(Path.Combine(Source(mod), table + "Cfg.json"), json.Replace('\'', '"'));

    static void Load(ModCtrl loader, ulong mod)
    {
        string directory = Source(mod);
        ModCfgOverridePatches.LoadModCfgsPrefix(loader, mod, ref directory);
        // Simulate native first-wins input. The directory is selected by the real prefix.
        foreach (string file in Directory.GetFiles(directory, "*Cfg.json"))
        {
            string type = "Config." + Path.GetFileNameWithoutExtension(file);
            if (!loader.cfgMaps.TryGetValue(type, out var rows)) loader.cfgMaps[type] = rows = new();
            foreach (var row in JObject.Parse(File.ReadAllText(file)).Properties())
                rows.TryAdd(int.Parse(row.Name), row.Value);
        }
    }

    static void Merge(ModCtrl loader)
    {
        GameModCfgHotReload.CaptureBaseBeforeModMerge(loader);
        foreach (var table in loader.cfgMaps)
        {
            var type = typeof(Cfg).Assembly.GetType(table.Key);
            var map = (IDictionary)typeof(Cfg).GetProperty(type.Name + "Map").GetValue(null);
            foreach (var row in table.Value) map[row.Key] = ((JToken)row.Value).ToObject(type);
        }
    }

    static void F9()
    {
        Keyboard.current.wasPressedThisFrame = true;
        JsonHotReloadRuntime.Tick();
        Keyboard.current.wasPressedThisFrame = false;
    }

    public static int RunProvider(string mode)
    {
        Paths.Root = Directory.CreateTempSubdirectory("up-provider-").FullName;
        try
        {
            string registry = Path.Combine(Paths.ConfigPath, "StudentAge.EventCompat", "id-map.json");
            string cache = Path.Combine(Paths.CachePath, "EC2BUnofficialPatch", "EventCompatibility");
            var loader = new ModCtrl();
            if (mode == "standalone")
                AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("SyntheticStandalone"), AssemblyBuilderAccess.RunAndCollect)
                    .DefineDynamicModule("fixture").DefineType("StudentAge.EventCompat.Plugin").CreateType();
            const string oldRegistry = """{"Version":1,"Owners":{"EvtCfg/70001":"10"},"Aliases":{"20/EvtCfg/70001":8007079}}""";
            if (mode == "replace-failure")
            {
                Directory.CreateDirectory(registry + ".bak");
                File.WriteAllText(registry, oldRegistry);
                File.WriteAllText(registry + ".created", "existing");
            }
            if (mode == "damaged")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(registry));
                File.WriteAllText(registry, "{}");
                File.WriteAllText(registry + ".created", "existing");
            }
            if (mode == "write-failure") Directory.CreateDirectory(registry + ".created");
            PluginConfig.EventIdCompatibility.Value = mode != "disabled";
            PluginConfig.LoveDrawExternalResources.Value = true;
            ModCfgOverridePatches.Initialize(new ContentRootCatalog
            {
                Roots = new[] {new ContentRoot { Path = Path.Combine(Paths.Root, "20") }}
            });
            EventIdCompatibilityService.Initialize();
            JsonHotReloadRuntime.Initialize();
            foreach (ulong mod in loader.activeMods)
            {
                Directory.CreateDirectory(Source(mod));
                Write(mod, "Evt", "{'1':{'id':1,'title':'" + mod + "'},'70001':{'id':70001,'title':'" + mod + "','talkId':['70002']}}");
                Write(mod, "Talk", "{'70002':{'id':70002,'content':'old'}}");
                Write(mod, "Option", "{'70003':{'id':70003}}");
            }
            Write(20, "Action", "{'9':{'id':9,'ExpReward':[['50','2','70001',0,9]]}}");
            const string originalItems = "{'4':{'id':4,'name':'old'},'5':{'id':5,'TalkId':'70002'}}";
            Write(20, "Item", originalItems);
            if (mode == "active")
            {
                PluginConfig.MapExtend.Value = true;
                Write(10, "LoveDraw", "");
                Write(10, "Map", "{'70':{'id':70,'floors':[70,501]},'501':{'id':501,'type':2}}");
                Write(20, "Map", "{'70':{'id':70,'floors':[70,502]},'502':{'id':502,'type':2},'71':{'id':71,'cond':[[3,1,70001]]}}");
            }
            Load(loader, 10);
            if (mode == "active") Write(20, "Item", originalItems.Replace("old", "during-load"));
            Load(loader, 20);
            Merge(loader);
            Check(Cfg.EvtCfgMap[1].title == "10" && Cfg.EvtCfgMap[70001].title == "10", mode + " native override and first owner");
            var reload = JsonHotReloadApi.Snapshot().Single(p => p.Id == "up.game-mod-cfg");
            if (mode != "active")
            {
                Check(!EventIdCompatibilityApi.Applied && Cfg.EvtCfgMap.Count == 2, mode + " no partial activation");
                if (mode == "damaged" || mode == "write-failure" || mode == "replace-failure")
                {
                    Check(PatchLog.Errors.Count == 1 && !Directory.EnumerateDirectories(cache).Any(), mode + " failed generation retired");
                    if (mode == "damaged") Check(File.ReadAllText(registry) == "{}", "damaged disk data untouched");
                    else if (mode == "replace-failure")
                        Check(File.ReadAllText(registry) == oldRegistry && !Directory.EnumerateFiles(Path.GetDirectoryName(registry), "*.tmp").Any(),
                            "loader retains exact previous registry after failed replace");
                    else Check(!File.Exists(registry) && !Directory.EnumerateFiles(Path.GetDirectoryName(registry), "*.tmp").Any(), "marker write failure left no partial registry");
                }
                else
                {
                    Write(10, "Map", "{'70':{'floors':[4,5]}}");
                    Check(reload.Reload().Success && Cfg.MapCfgMap[70].floors.Count == 2, mode + " unrelated ordinary CFG still reloads");
                    Write(10, "Evt", "{'70001':{'id':70001,'title':'edited'}}");
                    F9();
                    Check(Cfg.EvtCfgMap[70001].title == (mode == "disabled" ? "edited" : "10"), mode + " ordinary provider policy");
                    Check(!File.Exists(registry) && !Directory.Exists(cache), mode + " no UP compatibility files");
                }
                return count;
            }
            GameModCfgHotReload.RebuildMapFloors();
            Check(Cfg.MapCfgMap[70].floors.SequenceEqual(new[] {70,501,502}), "first map merge with event aliases");
            int e = EventIdCompatibilityApi.Resolve(20,"EvtCfg",70001);
            int t = EventIdCompatibilityApi.Resolve(20,"TalkCfg",70002);
            Check(EventIdCompatibilityApi.Applied && e == 8007079 && Cfg.EvtCfgMap[e].talkId.Single() == t,
                "staged loader and API agree");
            Check(Cfg.ActionCfgMap[9].expReward[0][2] == e && Cfg.ItemCfgMap[5].talkId == t, "typed mastery and mixed-case quoted talk");
            Check(Cfg.ItemCfgMap[4].name == "old", "startup consumed first snapshot");
            Check(Cfg.MapCfgMap[71].cond[0][2] == e && Cfg.LoveDrawCfgMap.Count == 0,
                "empty auxiliary CFG does not suppress map condition mapping");
            Write(10, "LoveDraw", "{}");
            var order = Cfg.EvtCfgMap.Keys.ToArray();
            var events = loader.cfgMaps["Config.EvtCfg"];
            var originalEvent = Cfg.EvtCfgMap[e];
            string saved = File.ReadAllText(registry);
            JsonHotReloadRuntime.Tick();
            Check(PluginRuntime.ExtensionCalls == 0, "no spurious F9 dispatch");
            F9();
            Check(Cfg.ItemCfgMap[4].name == "during-load" && reload.Reload().Skipped, "startup edit detected once by F9");
            Check(Cfg.ItemCfgMap[5].talkId == t && (int)((JObject)loader.cfgMaps["Config.ItemCfg"][5])["TalkId"] == t,
                "untouched mapped neighbor retained in both maps");
            string ownerEvent = File.ReadAllText(Path.Combine(Source(10), "EvtCfg.json"));
            Write(10, "Evt", ownerEvent.Replace("10", "safe"));
            Check(reload.Reload().Success && Cfg.EvtCfgMap[70001].title == "safe" && Cfg.EvtCfgMap[e].title == "20" &&
                  order.SequenceEqual(Cfg.EvtCfgMap.Keys), "owner event edited in place with stable alias and priority");
            originalEvent = Cfg.EvtCfgMap[e];
            events = loader.cfgMaps["Config.EvtCfg"];
            Write(10,"Talk","{'70002':{'id':70002,'content':'new'}}");
            F9();
            Check(Cfg.TalkCfgMap[70002].content == "new" && Cfg.TalkCfgMap[t].content == "old",
                "owner dialogue edit leaves alias intact");
            Check(order.SequenceEqual(Cfg.EvtCfgMap.Keys) && events == loader.cfgMaps["Config.EvtCfg"] &&
                originalEvent == Cfg.EvtCfgMap[e], "dialogue-only edit preserves event order and objects");
            string talk = File.ReadAllText(Path.Combine(Source(20), "TalkCfg.json"));
            Write(20, "Map", "{'70':{'id':70,'floors':[70,503]},'503':{'id':503,'type':2},'71':{'id':71,'cond':[[3,1,70001]]}}");
            Write(20, "Talk", talk.Replace("old","unsafe"));
            Write(20, "Item", originalItems.Replace("old","pending"));
            F9();
            Check(Cfg.ItemCfgMap[4].name == "during-load" && Cfg.TalkCfgMap[t].content == "old" &&
                PatchLog.Errors.Last().Contains("重启") && !reload.Reload().Success, "mixed batch refused before writes, still pending");
            Check(Cfg.MapCfgMap[70].floors.SequenceEqual(new[] {70,501,502}) && !Cfg.MapCfgMap.ContainsKey(503),
                "unsafe event batch leaves floors unchanged");
            Check(PluginRuntime.ExtensionCalls == 3, "other F9 providers unaffected by refusal");
            Write(20, "Talk", talk);
            F9();
            Check(Cfg.MapCfgMap[70].floors.SequenceEqual(new[] {70,501,503}) && !Cfg.MapCfgMap.ContainsKey(502) &&
                Cfg.EvtCfgMap[e].talkId.Single() == t, "safe retry merges new floors without changing aliases");
            Check(Cfg.MapCfgMap[71].cond[0][2] == e, "unmodified map condition keeps startup alias");
            string safeMap = File.ReadAllText(Path.Combine(Source(20), "MapCfg.json"));
            Write(20, "Map", safeMap.Replace("70001", "1"));
            Check(!reload.Reload().Success && Cfg.MapCfgMap[71].cond[0][2] == e &&
                Cfg.MapCfgMap[70].floors.SequenceEqual(new[] {70,501,503}), "mapped map edit requires restart");
            Write(20, "Map", safeMap);
            Check(Cfg.ItemCfgMap[4].name == "pending", "safe edit remains reloadable after retry");
            Write(20, "Item", "{'4':{'id':4,'TalkId':'70002'},'5':{'id':5,'TalkId':'70002'}}");
            Check(!reload.Reload().Success && Cfg.ItemCfgMap[4].talkId == 0, "new reference requiring mapping refused");
            Write(20, "Item", originalItems.Replace("old","pending"));
            Write(20, "Action", "{}");
            Check(!reload.Reload().Success && Cfg.ActionCfgMap[9].expReward[0][2] == e, "mapped reference deletion refused");
            Write(20, "Action", "{'9':{'id':9,'ExpReward':[['50','2','70001',0,9]]}}");
            Write(20, "Talk", "{'70002':{'id':70002,'content':'old'},'70018':{'id':70018}}");
            Check(!reload.Reload().Success && !Cfg.TalkCfgMap.ContainsKey(70018), "new mod declaration requires restart");
            Write(20, "Talk", "invalid");
            Write(20, "Item", originalItems.Replace("old","valid"));
            Check(!reload.Reload().Success && Cfg.ItemCfgMap[4].name == "valid" && Cfg.TalkCfgMap.ContainsKey(t),
                "invalid input retains last good while unrelated edit applies");
            Check(File.ReadAllText(registry) == saved && !File.Exists(registry + ".bak") &&
                Directory.EnumerateDirectories(cache).Count() == 1, "F9 never stages or persists mappings");
            Write(20, "Talk", talk);
            string enhanced = Directory.CreateDirectory(Path.Combine(Paths.Root, "20", "LoveDraw")).FullName;
            string selected = Path.Combine(enhanced, "LoveDrawCfg.json");
            File.WriteAllText(selected, """{"7":{"id":7,"talkId":[70002]}}""");
            string overlay = Path.Combine(Paths.CachePath, "EC2BUnofficialPatch", "CfgOverlay", "20");
            Check(!reload.Reload().Success && !Directory.Exists(overlay) && Cfg.LoveDrawCfgMap.Count == 0,
                "unsafe enhanced source rejected before any overlay or table write");
            File.WriteAllText(selected, """{"7":{"id":7,"talkId":[1]}}""");
            Check(reload.Reload().Success && Cfg.LoveDrawCfgMap[7].talkId.Single() == 1 && !Directory.Exists(overlay),
                "safe enhanced injection uses upstream selection without copying");
            EventIdCompatibilityService.Shutdown();
            Check(!Directory.EnumerateDirectories(cache).Any() && File.ReadAllText(registry) == saved,
                "shutdown releases active generation, preserves registry");
            return count;
        }
        finally { Directory.Delete(Paths.Root, true); }
    }
}
