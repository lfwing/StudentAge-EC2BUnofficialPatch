using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace EC2BUnofficialPatch.Services.EventCompatibility
{
    internal static class ReferenceRules
    {
        static readonly Dictionary<string, string> Direct = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> Conditions = new HashSet<string>(new[] { "cond", "conds", "condition", "precondition", "check", "stateCond", "demand", "interactable", "unlock", "appearCond", "unlockCond", "interactCond", "impossible", "gaozhongCond" }, StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> Effects = new HashSet<string>(new[] { "effect", "effects", "effect1", "effect2", "effect3", "effect4", "effect5", "cost", "reward", "fail", "win", "success", "usingEffect", "beginEffect", "endEffect", "fixedEffects", "gameEffect", "buff", "debuff" }, StringComparer.OrdinalIgnoreCase);
        static ReferenceRules()
        {
            Add("EvtCfg", "talkId", "TalkCfg"); Add("EvtCfg", "options", "OptionCfg");
            Add("TalkCfg", "nextTalk nextTalk2", "TalkCfg"); Add("TalkCfg", "option", "OptionCfg");
            Add("OptionCfg", "talkId talkId2", "TalkCfg"); Add("OptionCfg", "nextEvtId", "EvtCfg");
            Add("ActionCfg", "evtId", "EvtCfg"); Add("ActionEvtCfg", "evts", "EvtCfg");
            Add("AnimeConCfg", "evtId", "EvtCfg"); Add("Basketball1On1Cfg", "enableEvtId showEvtId", "EvtCfg");
            Add("ExpoEvtCfg", "evtId", "EvtCfg"); Add("ExpoSiteCfg", "evt", "EvtCfg"); Add("TripSpotCfg", "evtId", "EvtCfg");
            Add("EndingPartCfg", "evt", "EvtCfg");
            Add("CGCfg", "startTalks", "TalkCfg"); Add("GiftEvtCfg", "talkId", "TalkCfg");
            Add("IntentCfg", "failTalk finishTalk", "TalkCfg"); Add("InteractCfg", "talkId", "TalkCfg"); Add("ItemCfg", "talkId", "TalkCfg");
            Add("LoveDrawCfg", "talkId", "TalkCfg"); Add("LoveGreetingCfg", "talkId", "TalkCfg"); Add("NpcActivityCfg", "talkId", "TalkCfg");
            Add("MinigameActionCfg", "loseTalk startTalk winTalk", "TalkCfg"); Add("NegotiationCfg", "talks talks2", "TalkCfg");
            Add("TalkInputMinigameCfg", "talkId jumps", "TalkCfg");
        }
        static void Add(string table, string fields, string target) { foreach (string f in fields.Split(' ')) Direct[table + "." + f] = target; }
        // Json.NET matches public fields without regard to case and converts quoted numbers.
        // Retain the original token for unrelated values and protocols.
        static int Int(JToken token)
        {
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float && token.Type != JTokenType.String))
                return int.MinValue;
            if (!double.TryParse(Convert.ToString(((JValue)token).Value, CultureInfo.InvariantCulture),
                    NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double value) ||
                value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue)
                return int.MinValue;
            return (int)value;
        }

        internal static int RecordId(JObject record)
        {
            var field = record.Property("id", StringComparison.OrdinalIgnoreCase);
            int id = Int(field?.Value);
            if (id == int.MinValue) throw new InvalidOperationException("Missing or invalid config ID");
            return id;
        }

        static void RewriteId(JToken token, string table, Func<string, int, int> resolve)
        {
            if (token is JArray array)
            {
                for (int i = 0; i < array.Count; i++) RewriteId(array[i], table, resolve);
                return;
            }
            if (token.Type == JTokenType.Null) return;
            int id = Int(token);
            if (id == int.MinValue) throw new InvalidOperationException("Ambiguous ID at " + token.Path);
            int runtime = resolve(table, id);
            if (runtime != id) token.Replace(new JValue(runtime));
        }

        static void At(JArray row, int pos, string table, Func<string, int, int> resolve)
        {
            if (pos < row.Count) RewriteId(row[pos], table, resolve);
        }
        public static void Rewrite(string table, JObject record, Func<string, int, int> resolve)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in record.Properties().ToArray())
            {
                if (!seen.Add(p.Name)) throw new InvalidOperationException("Ambiguous CFG field: " + table + "." + p.Name);
                string target;
                if (Direct.TryGetValue(table + "." + p.Name, out target)) { RewriteId(p.Value, target, resolve); continue; }
                if (!(p.Value is JArray)) continue;
                bool dnd = table.StartsWith("DND", StringComparison.Ordinal);
                bool condition = !dnd && Conditions.Contains(p.Name);
                bool effect = dnd ? p.Name.Equals("gameEffect", StringComparison.OrdinalIgnoreCase) :
                    Effects.Contains(p.Name) || (table == "ActionCfg" && p.Name.Equals("expReward", StringComparison.OrdinalIgnoreCase));
                if (!condition && !effect) continue;
                foreach (var item in (JArray)p.Value)
                {
                    var row = item as JArray; if (row == null || row.Count < 2) continue;
                    int code = Int(row[0]), sub = Int(row[1]);
                    if (condition && code == 3)
                    {
                        int abs = Math.Abs(sub == int.MinValue ? 0 : sub);
                        target = abs == 1 ? "EvtCfg" : abs == 2 ? "OptionCfg" : abs == 3 || abs == 30 ? "TalkCfg" : null;
                        if (target != null) { At(row, 2, target, resolve); At(row, 3, target, resolve); }
                    }
                    else if (condition && code == 111) At(row, 2, "EvtCfg", resolve);
                    else if (effect && code == 50)
                    {
                        if (sub == 1) { At(row, 2, "EvtCfg", resolve); At(row, 3, "EvtCfg", resolve); }
                        else if (sub == 2 || sub == 4 || sub == 20 || sub == 100) At(row, 2, "EvtCfg", resolve);
                        else if (sub == 10)
                        {
                            // Native constructor also treats this slot as a value; rewriting it changes both meanings.
                            int id = row.Count > 3 ? Int(row[3]) : 0;
                            if (id == int.MinValue || (id > 0 && resolve("EvtCfg", id) != id)) throw new InvalidOperationException("Effect [50,10] has ambiguous event/value slot; explicit adaptation required");
                        }
                    }
                }
            }
        }
    }
}
