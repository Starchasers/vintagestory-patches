using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Pszczoly112Compat;
public class CurrentProxy : DispatchProxy
{
    public System.Func<MethodInfo,object[],object> Call;
    protected override object Invoke(MethodInfo m,object[] a)=>Call(m,a);
    public static T Make<T>(System.Func<MethodInfo,object[],object> call) where T:class
    {var p=Create<T,CurrentProxy>();((CurrentProxy)(object)p).Call=call;return p;}
}
public static class CurrentTests
{
    static Dictionary<string,IAsset> assets;
    static int checks,failures;
    static object Default(Type t)=>t==typeof(void)?null:t.IsValueType?Activator.CreateInstance(t):null;
    static JObject Read(string k)=>JObject.Parse(Encoding.UTF8.GetString(assets[k].Data));
    static void Check(bool ok,string s){checks++;if(!ok)failures++;Console.WriteLine((ok?"PASS ":"FAIL ")+s);}
    static ICoreAPI Api(EnumAppSide side){
        var manager=CurrentProxy.Make<IAssetManager>((m,a)=>{if(m.Name=="TryGet"){assets.TryGetValue(((AssetLocation)a[0]).ToString(),out var v);return v;}return Default(m.ReturnType);});
        var logger=CurrentProxy.Make<ILogger>((m,a)=>Default(m.ReturnType));
        return CurrentProxy.Make<ICoreAPI>((m,a)=>m.Name=="get_Assets"?manager:m.Name=="get_Logger"?logger:m.Name=="get_Side"?(object)side:Default(m.ReturnType));
    }
    public static int Main(string[] args){
        AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{string n=new AssemblyName(e.Name).Name+".dll";string game=args[1]+"/";foreach(var d in new[]{game,game+"Lib/",game+"Mods/"})if(System.IO.File.Exists(d+n))return Assembly.LoadFrom(d+n);return null;};
        var raw=JsonConvert.DeserializeObject<Dictionary<string,string>>(System.IO.File.ReadAllText(args[0]));
        var changed=new HashSet<string>{"heraldrybanners:shapes/item/banner-normal.json","heraldrybanners:shapes/item/banner-detailed.json","capes:shapes/item/cape-normal.json","heraldry:shapes/block/heraldryworkbench.json","heraldrybanners:shapes/block/pole/banner-ground1x3.json","heraldrybanners:shapes/block/pole/banner-wall2.json","heraldrybanners:shapes/block/pole/flag-ground1x4.json","saucealot:shapes/item/food/meat/red.json","saucealot:shapes/item/food/meat/primemeat.json","saucealot:shapes/item/food/meat/bushmeat-nugget.json","fromgoldencombs:lang/en.json","equusdestrier:shapes/entity/destrier/horsejuvenile.json"};
        foreach(var side in new[]{EnumAppSide.Client,EnumAppSide.Server}){
            assets=new();foreach(var pair in raw){byte[] data=Convert.FromBase64String(pair.Value);string key=pair.Key;assets[key]=CurrentProxy.Make<IAsset>((m,a)=>{if(m.Name=="get_Data")return data;if(m.Name=="ToText")return Encoding.UTF8.GetString(data);if(m.Name=="set_Data"){data=(byte[])a[0];return null;}if(m.Name=="get_Location")return new AssetLocation(key);return Default(m.ReturnType);});}
            var before=assets.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());VisualRepair.Apply(Api(side));
            foreach(var key in changed)Check(!assets[key].Data.SequenceEqual(before[key]),side+" changed exact target "+key);
            foreach(var key in changed.Where(k=>!k.StartsWith("fromgoldencombs:lang/"))){
                var original=JObject.Parse(Encoding.UTF8.GetString(before[key]));var current=Read(key);
                var oldTextures=(JObject)original["textures"];var newTextures=(JObject)current["textures"];
                Check(oldTextures.Properties().Select(p=>p.Name).SequenceEqual(newTextures.Properties().Select(p=>p.Name)),side+" texture slots preserved "+key);
                original.Remove("textures");current.Remove("textures");Check(JToken.DeepEquals(original,current),side+" all non-texture content preserved "+key);
            }
            foreach(var key in new[]{"heraldrybanners:shapes/item/banner-normal.json","heraldrybanners:shapes/item/banner-detailed.json","capes:shapes/item/cape-normal.json"})Check((string)Read(key)["textures"]["pattern"]=="game:block/cloth/linen/blue",side+" game blue namespace "+key);
            Check((string)Read("heraldry:shapes/block/heraldryworkbench.json")["textures"]["oak1"]=="game:block/wood/planks/oak1",side+" oak namespace");
            foreach(var shape in new[]{"red","primemeat"}){
                string key="saucealot:shapes/item/food/meat/"+shape+".json";string slot=shape=="red"?"meat":"raw";string target=shape=="red"?"saucealot:item/food/bbqmeat/raw":"butchering:item/food/rawprimemeat";
                Check((string)Read(key)["textures"][slot]==target,side+" shape defaults "+shape);
                var native=JsonConvert.DeserializeObject<Shape>(Encoding.UTF8.GetString(assets[key].Data));Check(native.Textures[slot]==target,side+" native Shape JSON consumption "+shape);
            }
            Check((string)Read("saucealot:shapes/item/food/meat/bushmeat-nugget.json")["textures"]["raw"]=="expandedfoods:item/food/grain/breading/flax-raw",side+" breading exact provider");
            string lang="fromgoldencombs:lang/en.json";var expected=JObject.Parse(Encoding.UTF8.GetString(before[lang]));string guide="fromgoldencombs:langstrothguide-text";expected[guide]=((string)expected[guide]).Replace("inventory slot!</i></strong>","inventory slot!</strong></i>");Check(JToken.DeepEquals(expected,Read(lang)),side+" handbook only crossed closing pair, all prose preserved");
            Check((string)Read("equusdestrier:shapes/entity/destrier/horsejuvenile.json")["textures"]["skin"]=="equusdestrier:entity/destrier/destrier-dapplegrey",side+" exact equus absolute path repaired");
            Check(assets.Where(p=>!changed.Contains(p.Key)).All(p=>p.Value.Data.SequenceEqual(before[p.Key])),side+" all blockers and unrelated assets byte-identical");
            var once=assets.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());VisualRepair.Apply(Api(side));Check(assets.All(p=>p.Value.Data.SequenceEqual(once[p.Key])),side+" idempotence");
            foreach(var key in before.Keys.Where(k=>k.EndsWith(".png")).ToArray())assets.Remove(key);
            foreach(var key in changed.Where(k=>k!=lang))assets[key].Data=before[key];VisualRepair.Apply(Api(side));Check(changed.Where(k=>k!=lang).All(k=>assets[k].Data.SequenceEqual(before[k])),side+" no substitution without destination texture");
        }
        Console.WriteLine($"Checks {checks}; failures {failures}");return failures==0?0:1;
    }
}
