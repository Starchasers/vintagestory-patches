using System;using System.Collections.Generic;using System.Linq;using System.Reflection;using System.Text;using Newtonsoft.Json;using Newtonsoft.Json.Linq;using Vintagestory.API.Common;using Vintagestory.API.Datastructures;using Vintagestory.ServerMods;using Vintagestory.ServerMods.NoObf;using Pszczoly112Compat;
public class ComposeProxy:DispatchProxy{public System.Func<MethodInfo,object[],object> Call;protected override object Invoke(MethodInfo m,object[] a)=>Call(m,a);public static T Make<T>(System.Func<MethodInfo,object[],object> f)where T:class{var x=Create<T,ComposeProxy>();((ComposeProxy)(object)x).Call=f;return x;}}
public class FixtureMod:Mod{public FixtureMod(string id){typeof(Mod).GetProperty("Info").SetValue(this,new ModInfo{ModID=id});}}
public class CompositionTest{
static object Def(Type t)=>t==typeof(void)?null:t.IsValueType?Activator.CreateInstance(t):null;
public static int Main(string[] args){
AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{string n=new AssemblyName(e.Name).Name+".dll";foreach(var d in new[]{args[1],args[1]+"/Lib",args[1]+"/Mods",args[2]}){string p=System.IO.Path.Combine(d,n);if(System.IO.File.Exists(p))return Assembly.LoadFrom(p);}return null;};
bool baseline=args.Contains("--baseline");bool client=args.Contains("--client");var side=client?EnumAppSide.Client:EnumAppSide.Server;
var input=JObject.Parse(System.IO.File.ReadAllText(args[0]));var all=new Dictionary<AssetLocation,IAsset>();
foreach(var p in ((JObject)input["assets"]).Properties()){
byte[] data=Encoding.UTF8.GetBytes((string)p.Value);var loc=new AssetLocation(p.Name);
all[loc]=new Vintagestory.Common.Asset(data,loc,null);}
var messages=new List<string>();var logger=ComposeProxy.Make<ILogger>((m,a)=>{if(a.Length>0){string text=a[0]?.ToString()??"";if(a.Length>1&&a[1]is object[] vals)try{text=string.Format(text,vals);}catch{}messages.Add(m.Name+": "+text);}return Def(m.ReturnType);});
var mods=((JArray)input["modids"]).Values<string>().Select(s=>(Mod)new FixtureMod(s)).ToList();
var loader=ComposeProxy.Make<IModLoader>((m,a)=>m.Name=="get_Mods"?mods:m.Name=="IsModEnabled"?(object)mods.Any(x=>x.Info.ModID==(string)a[0]):Def(m.ReturnType));
var world=ComposeProxy.Make<IWorldAccessor>((m,a)=>m.Name=="get_Logger"?logger:m.Name=="get_Config"?new TreeAttribute():Def(m.ReturnType));
var manager=ComposeProxy.Make<IAssetManager>((m,a)=>{
if(m.Name=="get_AllAssets")return all;
if(m.Name=="TryGet"||m.Name=="Get")return all.GetValueOrDefault((AssetLocation)a[0]);
if(m.Name=="Add"){all[(AssetLocation)a[0]]=(IAsset)a[1];return null;}
if(m.Name=="GetLocations")return all.Keys.Where(k=>k.Path.StartsWith((string)a[0])&&(a.Length<2||a[1]==null||k.Domain==(string)a[1])).ToList();
if(m.Name=="GetMany")return all.Where(p=>p.Key.Path.StartsWith((string)a[0])&&(a.Length<2||a[1]==null||p.Key.Domain==(string)a[1])).Select(p=>p.Value).ToList();
if(m.Name=="GetManyInCategory")return all.Where(p=>p.Key.Path.StartsWith((string)a[0]+"/"+(string)a[1])).Select(p=>p.Value).ToList();
return Def(m.ReturnType);});
var api=ComposeProxy.Make<ICoreAPI>((m,a)=>m.Name=="get_Assets"?manager:m.Name=="get_ModLoader"?loader:m.Name=="get_World"?world:m.Name=="get_Logger"?logger:m.Name=="get_Side"?side:Def(m.ReturnType));
var compat=new ModCompatiblityUtil();compat.StartPre(api);compat.AssetsLoaded(api);
if(!baseline)ContractsRepair.BeforePatches(api);
new JsonPatchLib.JsonPatchLibSystem().AssetsLoaded(api);
new ModJsonPatchLoader().AssetsLoaded(api);
var nativeMessages=messages.ToArray();
if(!baseline){ContractsRepair.BeforeRegistries(api);RecipesRepair.Apply(api);VisualRepair.Apply(api);}
int failures=0;void Check(bool ok,string label){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;}
Check(!nativeMessages.Any(s=>s.Contains("Failed to apply patch")&&s.Contains("retarget-combatoverhaul")),"native JSONPath retarget emits no failed applies");
Check(!nativeMessages.Any(s=>s.Contains("failed")&&s.Contains("equusdestrier:patches/wearables.json")),"native bed patch has no path failure");
Check(!nativeMessages.Any(s=>s.Contains("Failed to apply patch")),"all native JsonPatchesLib operations apply without missing-path failures");
Check(!nativeMessages.Any(s=>s.Contains("not found")&&s.Contains("saucealot:patches/pietoppings.json")),"native Saucealot relocated pie target patches apply");
JToken Read(string k)=>JToken.Parse(Encoding.UTF8.GetString(all[new AssetLocation(k)].Data));
var thunderAnimations=Read("game:shapes/entity/lore/supermech/thunderlord.json")["animations"].OfType<JObject>().ToArray();Check(thunderAnimations.Select(a=>(string)a["code"]).Distinct(StringComparer.OrdinalIgnoreCase).Count()==thunderAnimations.Length,"Temporal Symphony thunderlord animation codes unique after native patch composition");
if(!baseline && !client){var pig=Read("game:entities/animal/mammal/hooved/pig-adult.json");Check(pig.SelectTokens("$.server.behaviors[?(@.code == 'health')].maxhealthByType.*").All(t=>(int)t==12),"fork pig health remains authored 12 after ByType schema migration");Check(pig.SelectTokens("$.server.behaviors[?(@.code == 'taskai')].aitasks[?(@.code == 'meleeattack')].damageTierByType.*").All(t=>(int)t==1),"both pig melee roles receive authored tier 1");var bear=Read("game:entities/animal/mammal/bear-adult.json");Check(bear.SelectTokens("$.server.behaviors[?(@.code == 'taskai')].aitasks[?(@.code == 'meleeattack')].damageTierByType").Count()==2,"both bear melee roles receive tier map, no seek task mutation");}
if(!baseline){Check(client ? (bool?)Read("game:itemtypes/tool/club.json")["enabled"] != false : (bool?)Read("game:itemtypes/tool/club.json")["enabled"]==false,"disable bare club only when server-side fork patch actually emptied allowedVariants");var once=all.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());ContractsRepair.BeforeRegistries(api);RecipesRepair.Apply(api);VisualRepair.Apply(api);Check(all.All(p=>p.Value.Data.SequenceEqual(once[p.Key])),"combined registry-phase repair is idempotent");}
var output=new JObject{["baseline"]=baseline,["side"]=side.ToString(),["native_asset_count"]=all.Count,["errors"]=new JArray(nativeMessages.Where(s=>s.StartsWith("Error:"))),["failed_jsonpatch_count"]=nativeMessages.Count(s=>s.Contains("Failed to apply patch")),["failed_jsonpatch_messages"]=new JArray(nativeMessages.Where(s=>s.Contains("Failed to apply patch")).Take(20)),["message_count"]=nativeMessages.Length,["assertion_failures"]=failures};
System.IO.File.WriteAllText(args[3],output.ToString());
Console.WriteLine($"side={side} baseline={baseline} assets={all.Count} failedJsonPatches={output["failed_jsonpatch_count"]} nativeErrors={((JArray)output["errors"]).Count} assertionsFailed={failures}");return failures==0?0:1;
}}
