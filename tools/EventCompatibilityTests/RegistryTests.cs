using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using EC2BUnofficialPatch.Services.EventCompatibility;

partial class LogicTests
{
    static void ReservationTests()
    {
        foreach (string table in CollisionPlan.Tables)
        {
            ModInput Single(string mod, int id)
            {
                var input = new ModInput { Id = mod };
                input.Tables.Add(table, new JObject { [id.ToString()] = new JObject { ["id"] = id } });
                return input;
            }
            var pair = new[] { Single("10", 70001), Single("20", 70001) };
            int retired = new CollisionPlan(pair, Baseline(), null).Own("20", table, 70001);
            var owner = Single("30", retired);
            var first = new CollisionPlan(new[] {owner}, Baseline(), null);
            var second = new CollisionPlan(pair, Baseline(), first.Registry);
            int alias = second.Own("20", table, 70001);
            Check(alias != retired && alias != 70001, table + " reserves absent owner " + retired);
            var third = new CollisionPlan(pair.Append(owner).Reverse().ToArray(), Baseline(), second.Registry);
            Check(third.Own("30", table, retired) == retired && third.Own("20", table, 70001) == alias,
                table + " re-enabled owner and stable alias");
            var native = Baseline();
            native[table].Add(retired);
            Throws(() => new CollisionPlan(pair, native, first.Registry), table + " disabled owner now native");
            second.Registry.Aliases["20/" + table + "/70001"] = retired;
            Throws(() => new CollisionPlan(pair, Baseline(), second.Registry), table + " alias intersects owner");
        }
    }

    static void ReferenceTests(ModInput a, int e, int t, int o)
    {
        var b = Mod("20");
        b.Tables["EvtCfg"] = JObject.Parse(@"{
            '70001':{'ID':'70001','TalkId':['70002',70002],'OPTIONS':['70003'],
            'CONDITION':[['3','-30','70002','1',70002],['111',1,'70001',0,70001]],
            'eFfEcT':[['50','1','70001','70001'],['50','3','70001']]}}");
        b.Tables["ActionCfg"] = JObject.Parse(@"{
            '12':{'id':12,'expReward':[[50,2,70001,0,9]],'effect':[[50,2,70001,0,9]]},
            '13':{'id':13,'EXPREWARD':[['50','2','7.0001e4',0,'70001']]}}");
        var plan = new CollisionPlan(new[] {a,b}, Baseline(), null);
        var output = plan.Output["20"];
        var row = output["EvtCfg"][e.ToString()];
        Check((int)row["ID"] == e && row["id"] == null, "case insensitive declaration updated once");
        Check(row["TalkId"].All(x => (int)x == t) && (int)row["OPTIONS"][0] == o, "quoted direct references and varied casing");
        Check((int)row["CONDITION"][0][2] == t && (int)row["CONDITION"][0][4] == 70002 &&
              (int)row["CONDITION"][1][2] == e, "quoted negative history and variable conditions");
        Check((int)row["eFfEcT"][0][2] == e && (int)row["eFfEcT"][0][3] == e &&
              row["eFfEcT"][1][2].Type == JTokenType.String, "quoted effects and adjacent type protocol");
        var action = output["ActionCfg"]["12"];
        Check((int)action["expReward"][0][2] == e && JToken.DeepEquals(action["effect"], action["expReward"]),
            "mastery expReward follows normal ActionCfg.effect");
        Check((int)output["ActionCfg"]["13"]["EXPREWARD"][0][2] == e &&
              (string)output["ActionCfg"]["13"]["EXPREWARD"][0][4] == "70001", "quoted mastery amount untouched");
        b.Tables["EvtCfg"]["70001"]["talkId"] = new JArray(70002);
        Throws(() => new CollisionPlan(new[] {a,b}, Baseline(), null), "duplicate case variants rejected");
        b.Tables["EvtCfg"]["70001"]["talkId"].Parent.Remove();
        b.Tables["EvtCfg"]["70001"]["TalkId"] = new JArray(70002.4);
        Throws(() => new CollisionPlan(new[] {a,b}, Baseline(), null), "fractional direct ID rejected");
    }

    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (Exception ex) when (ex is JsonException || ex is InvalidDataException ||
            ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
        { Check(true, label); return; }
        throw new Exception("Expected failure: " + label);
    }

    static void RegistryTests()
    {
        string root = Directory.CreateTempSubdirectory("up-registry-").FullName;
        string path = Path.Combine(root, "id-map.json");
        try
        {
            const string legacy = "{ \"Version\":1,\"Owners\":{\"EvtCfg/70001\":\"10\"},\"Aliases\":{\"20/EvtCfg/70001\":8007079}}";
            File.WriteAllText(path, legacy);
            var store = new RegistryStore(path);
            var plan = new CollisionPlan(Array.Empty<ModInput>(), Baseline(), store.Saved);
            store.Commit(plan.Registry);
            Check(File.ReadAllText(path) == legacy && File.Exists(path + ".created"), "v1 no-op migration preserves bytes");
            var pair = new[] {Mod("20"), Mod("10")};
            plan = new CollisionPlan(pair, Baseline(), store.Saved);
            Check(plan.Own("20","EvtCfg",70001) == 8007079 && plan.Own("10","EvtCfg",70001) == 70001,
                "standalone owner and alias survive reversed load");
            store.Commit(plan.Registry);
            Check(File.ReadAllText(path + ".bak") == legacy && new RegistryStore(path).Saved.Aliases.Count == 3,
                "actual filesystem replacement and backup");
            Reject(() => store.Commit(plan.Registry), "stale writer refused");
            File.Delete(path);
            Reject(() => new RegistryStore(path), "missing registry with marker");
            File.Delete(path + ".created");
            Reject(() => new RegistryStore(path), "missing registry with backup only");
            File.WriteAllText(path + ".created", "existing");
            string[] invalid = {
                "{}", "null", "{", "{'Version':1,'Owners':{}}", "{'Version':1,'Aliases':{}}",
                "{'Owners':{},'Aliases':{}}", "{'Version':1,'Owners':null,'Aliases':{}}",
                legacy.Replace("1,", "2,"), legacy.Replace("8007079", "\"8007079\""),
                legacy.Replace("\"10\"", "10"), legacy.Replace("20/Evt", "10/Evt"),
                legacy.Replace("20/Evt", "020/Evt"), legacy.Replace("20/Evt", "X/Evt"),
                legacy.Replace("70001", "070001"), legacy.Replace("70001", "1"),
                legacy.Replace("EvtCfg", "NoCfg"), legacy.Replace("20/EvtCfg/70001", "20/EvtCfg/70002"),
                legacy.Replace("8007079", "16000000"), legacy.Replace("8007079", "7999999"),
                legacy.Replace("8007079", "8007079,\"30/EvtCfg/70001\":8007079"),
                legacy.Replace("8007079", "8007079,\"20/EvtCfg/70001\":8007080")
            };
            foreach (string json in invalid)
            {
                File.WriteAllText(path, json);
                Reject(() => new CollisionPlan(pair, Baseline(), new RegistryStore(path).Saved), "reject invalid v1 " + json);
                if (File.ReadAllText(path) != json) throw new Exception("corrupt registry overwritten");
            }
            File.WriteAllText(path, legacy);
            File.Delete(path + ".bak");
            Directory.CreateDirectory(path + ".bak");
            Reject(() => new RegistryStore(path).Commit(plan.Registry), "real replace failure with blocked backup");
            Check(File.ReadAllText(path) == legacy && !Directory.EnumerateFiles(root, "*.tmp").Any(),
                "failed replace keeps previous registry and removes temporary file");

            string old = Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;
            string unrelated = Directory.CreateDirectory(Path.Combine(root, "not-a-generation")).FullName;
            string link = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateSymbolicLink(link, unrelated);
            using (var active = new CompatibilityCache(root))
            using (var another = new CompatibilityCache(root))
            {
                Check(!Directory.Exists(old) && Directory.Exists(active.DirectoryPath), "retire orphan without deleting live generation");
                Check(Directory.Exists(link) && Directory.Exists(unrelated), "skip symlink and non-generation paths");
            }
            Check(Directory.GetDirectories(root).Length == 3 && File.Exists(path), "dispose staging without deleting registry");
        }
        finally { Directory.Delete(root, true); }
    }
}
