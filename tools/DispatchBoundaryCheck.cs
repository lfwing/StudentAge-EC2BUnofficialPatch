using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Condition;
using Effect;
using HarmonyLib;
using Increase;
using Newtonsoft.Json.Linq;

internal static partial class EffectExtensionCheck
{
    private sealed class NativeDispatchCase
    {
        internal List<float> Row;
        internal string Signature;
    }
    private static readonly List<NativeDispatchCase> nativeDispatch = new List<NativeDispatchCase>();
    private static readonly Dictionary<List<double>,string> nativeConditions = new Dictionary<List<double>,string>();
    private static string ConditionSignature(List<double> row)
    {
        try
        {
            var c=CommonEvtMgr.GenConditioner(row,null);
            return c==null ? "null" : c.GetType().FullName+":"+string.Join(";",c.GetType().GetFields(All)
                .Where(f=>!f.IsStatic && (f.FieldType.IsPrimitive || f.FieldType==typeof(string)))
                .OrderBy(f=>f.Name).Select(f=>f.Name+"="+f.GetValue(c)));
        }
        catch(Exception ex) { return "throws:"+ex.GetType().FullName; }
    }
    private static void ProbeDispatchDefects()
    {
        Action<string,Func<object>> probe=(name,run)=> {
            try { Console.WriteLine("PROBE " + name + " => " + run()); }
            catch(Exception ex) {
                while(ex is TargetInvocationException && ex.InnerException!=null) ex=ex.InnerException;
                Console.WriteLine("PROBE " + name + " => throws " + ex.GetType().Name);
            }
        };
        probe("native-unlock",()=>E(22,999,1,103)?.GetType().Name);
        probe("missing-visibility-id",()=>E(22,999,2)?.ToString());
        probe("missing-mod-id",()=>C(101,100).IsMatch());
        probe("fractional-video-family",()=>E(1164.5f,0)?.GetType().Name ?? "native null");
        probe("fractional-anime-family",()=>E(36.00001f,2,1)?.GetType().Name ?? "native null");
        probe("fractional-audio-mode",()=> {
            object[] args={new List<float>{1163,0.5f},null,null};
            AccessTools.Method(up.GetType("LFBetterAudio.Effects.BetterAudioEffectEncoding",true),"TryParse").Invoke(null,args);
            return args[2] ?? "accepted";
        });
        probe("fractional-video-mode",()=> {
            object[] args={new List<float>{1164,0.5f},null,null};
            return AccessTools.Method(T("Features.ScreenEffects.ScreenVideoModule"),"TryParse").Invoke(null,args);
        });
    }
    private static string FactorySignature(List<float> row)
    {
        try
        {
            var e = CommonEvtMgr.GenEffector(row, null, 102, 3);
            if (e == null) return "null";
            // Constructor state as well as type: an unchanged class alone does not
            // prove that the extension left native parameter interpretation alone.
            return e.GetType().FullName + ":" + string.Join(";", e.GetType().GetFields(All)
                .Where(f => !f.IsStatic && (f.FieldType.IsPrimitive || f.FieldType == typeof(string)))
                .OrderBy(f => f.Name).Select(f => f.Name + "=" + f.GetValue(e)));
        }
        catch (Exception ex) { return "throws:" + ex.GetType().FullName; }
    }
    private static bool RepairedNative(List<float> e) => e.Count >= 2 &&
        (e[0] == 1 && (e[1] == 97 || e[1] == 1001) || e[0] == 20 &&
        new float[] {520,-520,521,-521,-522,-523,-524,-525}.Contains(e[1]));

    private static void CaptureNativeDispatch(string cfg)
    {
        var rows = new Dictionary<string,List<float>>();
        var conditionRows = new Dictionary<string,List<double>>();
        foreach (string directory in new[] {cfg, Path.Combine(Path.GetDirectoryName(cfg), "DLC_zh-cn")})
        {
            if (!Directory.Exists(directory)) continue;
            foreach (string file in Directory.GetFiles(directory, "*.json"))
            foreach (var field in JObject.Parse(File.ReadAllText(file)).Descendants().OfType<JProperty>())
            {
                // screenEffect / roles / miniGame are separate protocols.
                bool isEffect=string.Equals(field.Name,"effect",StringComparison.OrdinalIgnoreCase);
                bool isCondition=new[]{"condition","precondition","cond","check"}.Contains(field.Name.ToLowerInvariant());
                if(!isEffect && !isCondition) continue;
                if (!(field.Value is JArray values)) continue;
                foreach (var row in values.OfType<JArray>())
                {
                    if (row.Count == 0 || row.Any(t => t.Type != JTokenType.Integer && t.Type != JTokenType.Float)) continue;
                    if(isCondition)
                    {
                        var condition=row.Select(t=>(double)t).ToList();
                        if(condition.Count>=2 && (condition[0]==7 && condition[1]==2 || condition[0]==101 && condition[1]==100)) continue;
                        conditionRows[string.Join(",",condition)]=condition;
                        continue;
                    }
                    var data = row.Select(t => (float)t).ToList();
                    if (!RepairedNative(data)) rows[string.Join(",",data)] = data;
                }
            }
        }
        foreach (var row in new[] {
            new float[]{22,999,1,103}, new float[]{22,999,1,204}, new float[]{22,999,1,114514},
            new float[]{23,1,301}, new float[]{23,-1,301}, new float[]{23,2,501}, new float[]{23,98},
            new float[]{23,99,1}, new float[]{23,-99,1}, new float[]{23,100,1}, new float[]{23,200,1},
            new float[]{1,102,10,361,1,2}, new float[]{999,50,1,7,20}, new float[]{101,1,160},
            new float[]{100,10,1}, new float[]{100,-10,1}, new float[]{20,63,102,1,2},
            new float[]{1164.5f,0}, new float[]{36.00001f,2,1}})
            rows[string.Join(",",row)] = row.ToList();
        foreach (var row in rows.Values)
            nativeDispatch.Add(new NativeDispatchCase{Row=row,Signature=FactorySignature(row)});
        foreach(var row in conditionRows.Values) nativeConditions[row]=ConditionSignature(row);
        Console.WriteLine("Captured native EFFECT dispatch rows: " + nativeDispatch.Count);
        Console.WriteLine("Captured native condition dispatch rows: " + nativeConditions.Count);
    }

    private static void VerifyDispatchBoundaries()
    {
        var extra = new Harmony("qa.dispatch.additional-extensions");
        var factory = AccessTools.Method(typeof(CommonEvtMgr), "GenEffector", new[]{typeof(List<float>),typeof(Effector),typeof(int),typeof(int)});
        extra.Patch(factory, prefix:new HarmonyMethod(up.GetType("LFBetterAudio.Patches.GenEffector1163Patch",true),"Prefix"));
        extra.Patch(factory, prefix:new HarmonyMethod(T("Features.ScreenEffects.ScreenVideoModule"),"GenEffectorPrefix"));
        extra.Patch(factory, prefix:new HarmonyMethod(T("Features.Effects.AnimeEffectPatches"),"GenEffectorPrefix"));
        Call("Features.Mechanics.MapExtend.MapExtendEffects","Install",extra);
        T("Features.Effects.RelationEffectModule").GetMethod("Load").Invoke(Activator.CreateInstance(T("Features.Effects.RelationEffectModule"),true),new object[]{extra,null});
        try
        {
            ProbeDispatchDefects();
            var main = Reset();
            foreach (int id in new[]{103,204,114514})
            {
                var unlock = E(22,999,1,id);
                Check(unlock is EffectorNpc,"native 22/999/1 keeps EffectorNpc for " + id);
                unlock.Run();
                Equal(main.IncCtrl.GetValue(RoleIncType.ToggleRole,id),1,"native unlock writes ToggleRole for " + id);
                Check(Call("Features.Mechanics.RoleVisibilityState","Get","S/"+id)==null,"native unlock does not write social override for " + id);
            }
            foreach (var item in nativeDispatch)
                Check(FactorySignature(item.Row)==item.Signature,"native factory unaffected: " + string.Join(",",item.Row));
            foreach(var item in nativeConditions)
                Check(ConditionSignature(item.Key)==item.Value,"native condition factory unaffected: "+string.Join(",",item.Key));
            foreach (var row in new[] {new float[]{22,999,2},new float[]{22,999,3},new float[]{23,3,1},new float[]{23,3,-2}})
            {
                var prior = E(1,1,0,2);
                var e = CommonEvtMgr.GenEffector(row.ToList(),prior,0,0);
                Check(e != null && e.ToString().Contains("此项不生效"),"owned malformed effect has safe description: " + string.Join(",",row));
                float before=main.GetAttr(0); e.Run();
                Equal(main.GetAttr(0),before+2,"malformed visibility keeps predecessor effect");
            }
            foreach (var row in new[]{new float[]{22,999,4,103},new float[]{23,3,4,301}})
                Check(!(E(row) is EffectorSpecial),"unknown shared mode stays native: "+string.Join(",",row));
            var invalidMod=C(101,100);
            Check(!invalidMod.IsMatch() && invalidMod.ToString().Contains("无效"),"truncated Mod condition is false and describable before native narrowing");
            Check(invalidMod.GetProgress().Item1==0,"truncated Mod condition has false progress");
            var parent=C(7,2,102,999);
            var chained=CommonEvtMgr.GenConditioner(new List<double>{101,100,3672553808d},parent);
            Check(!chained.IsMatch(),"Mod condition preserves false predecessor");
            var roundTrip=MessagePack.MessagePackSerializer.Deserialize<Conditioner>(MessagePack.MessagePackSerializer.Serialize<Conditioner>(invalidMod));
            Check(!roundTrip.IsMatch(),"invalid Mod condition remains safe after native union serialization");
            Call("Features.Mechanics.MapExtend.WorldMapsRuntime","EnsureFunction");
            Check(E(101,1,160) is EffectorUI && E(101,1,160).OnToString()!=null,"native open-function effect remains describable with maps installed");
            Check(C(101,1,160).IsMatch() && !C(101,-1,160).IsMatch(),"native UI conditions retain native evaluation");
            Npc(102,150);
            Check(C(7,1,102,100).IsMatch() && !C(7,1,102,200).IsMatch(),"native favor threshold conditions remain independent of rank extension");
            float mood=main.GetAttr(0);
            new IncreaserAttrPerAttr2(null){otherAttrId=903,attrId=30,attrId2=0,value=.1f,max=10}.Run(-20);
            Equal(main.GetAttr(0),mood+2,"1001 repair leaves native shop spending reward branch intact");
            VerifyMediaParsing();
        }
        finally { extra.UnpatchSelf(); }
    }

    private static void VerifyMediaParsing()
    {
        var audio=up.GetType("LFBetterAudio.Effects.BetterAudioEffectEncoding",true);
        foreach(var row in new[]{new float[]{1163,0},new float[]{1163,1,1,1,-1,0},new float[]{1163,2,1,3,1,102,-1},
            new float[]{1163,3,1,1},new float[]{1163,10,1,0,-1,0,0,2},new float[]{1163,20,1,1,1,102,-1,1,2},new float[]{1163,30,1,2},new float[]{1163,99,10}})
        {
            object[] args={row.ToList(),null,null};
            Check((bool)AccessTools.Method(audio,"TryParse").Invoke(null,args) && args[1]!=null && args[2]==null,"audio standard subcommand retained: "+string.Join(",",row));
            Check(E(row)?.GetType().Name=="EffectorBetterAudio","audio standard factory: "+string.Join(",",row));
        }
        foreach(var row in new[]{new float[]{1164,0},new float[]{1164,1,1}})
        {
            object[] args={row.ToList(),null,null};
            Check((bool)AccessTools.Method(T("Features.ScreenEffects.ScreenVideoModule"),"TryParse").Invoke(null,args),"video standard parser retained: "+string.Join(",",row));
            Check(E(row)?.GetType().Name=="EffectorScreenVideo","video standard factory: "+string.Join(",",row));
        }
        foreach(var row in new[]{new float[]{1163,0.5f},new float[]{1163,1.5f,1,1,-1,0},new float[]{1163,1,1.5f,1,-1,0}})
        {
            object[] args={row.ToList(),null,null};
            Check((bool)AccessTools.Method(audio,"TryParse").Invoke(null,args) && args[2]!=null,"audio rejects fractional protocol fields: "+string.Join(",",row));
        }
        foreach(var row in new[]{new float[]{1164,0.5f},new float[]{1164,1,float.NaN},new float[]{1164,1,1.5f},new float[]{1164,1,2147483648f}})
        {
            object[] args={row.ToList(),null,null};
            Check(!(bool)AccessTools.Method(T("Features.ScreenEffects.ScreenVideoModule"),"TryParse").Invoke(null,args),"video rejects invalid protocol fields: "+string.Join(",",row));
        }
        foreach(var row in new[]{new float[]{1163,0.5f},new float[]{1164,0.5f}})
        {
            var prior=E(1,1,0,1);
            Check(ReferenceEquals(CommonEvtMgr.GenEffector(row.ToList(),prior,0,0),prior),"invalid media preserves predecessor: "+string.Join(",",row));
        }
    }
}
