using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using JsonPatchLib;

public class ContractProxy : DispatchProxy {
 public System.Func<MethodInfo,object[],object> Call;
 protected override object Invoke(MethodInfo m, object[] a)=>Call(m,a);
 public static T Make<T>(System.Func<MethodInfo,object[],object> f) where T:class {var x=Create<T,ContractProxy>();((ContractProxy)(object)x).Call=f;return x;}
}
public partial class ContractTest {
 static Dictionary<string,IAsset> assets=new();static int checks, failures;static ICoreAPI api;
 static object Def(Type t)=>t==typeof(void)?null:t.IsValueType?Activator.CreateInstance(t):null;
 static JToken Read(string k)=>JToken.Parse(Encoding.UTF8.GetString(assets[k].Data));
 static void Check(bool v,string label){checks++;if(!v)failures++;Console.WriteLine((v?"PASS ":"FAIL ")+label);}
 // Use the bundled library's path evaluator as the oracle, not a second copy of
 // the replacement traversal. Preserve each original operation, including zero-hit
 // spellings, and compare every concrete value it could validly mutate.
 static void DependencyEquivalence(Dictionary<string,string> raw, Type repair, bool baseline){
  const string retarget="combatoverhaul:jsonpatches/retarget-combatoverhaul-compat.json";
  var operations=JArray.Parse(raw[retarget]).Children<JObject>().ToArray();
  Check(operations.Length==24,"original bundled retarget has all 24 operations (six path/file families x four key spellings)");
  int mutations=0, matchedAssets=0;var unique=new HashSet<string>();
  var parsed=new Dictionary<string,JToken>();var invalid=new List<string>();
  foreach(var pair in raw.Where(p=>p.Key!=retarget&&operations.Any(op=>System.Text.RegularExpressions.Regex.IsMatch(p.Key,((string)op["file"]).Substring(2)))))
   try{parsed[pair.Key]=JToken.Parse(pair.Value);}catch(JsonReaderException){invalid.Add(pair.Key);}
  Console.WriteLine("RETARGET unparsable original assets (not valid mutation targets): "+string.Join(",",invalid));
  for(int index=0;index<operations.Length;index++){
   var op=operations[index];var regex=new System.Text.RegularExpressions.Regex(((string)op["file"]).Substring(2));
   var path=new JsonObjectPath((string)op["path"]);int hits=0;var missing=new List<string>();
   foreach(var pair in parsed.Where(p=>regex.IsMatch(p.Key))){
    // Get returns only concrete existing leaves: broad no-match probes are not mutations.
    var leaves=path.Get(pair.Value,api);if(leaves.Count>0)matchedAssets++;
    var actual=Read(pair.Key);
    foreach(var leaf in leaves){
     hits++;mutations++;unique.Add(pair.Key+"#"+leaf.Path);
     if(!JToken.DeepEquals(actual.SelectToken(leaf.Path),op["value"]))missing.Add(pair.Key+"#"+leaf.Path);
    }
   }
   Check(missing.Count==0,$"retarget original operation {index+1:00}: {hits} valid mutations preserved; {op["path"]}"+(missing.Count==0?"":" missing="+string.Join(",",missing.Take(4))));
  }
  Check(mutations>0&&unique.Count>0,"retarget oracle is non-vacuous on original pack");
  Console.WriteLine($"RETARGET originalOperations={operations.Length} validMutationVisits={mutations} uniqueLeaves={unique.Count} matchingAssetVisits={matchedAssets}");
  // All original dependency objects must be preserved exactly, except the intended
  // id value and the independently authored Equus Cartwright inverted guard.
  int dependencyArrays=0;var differences=new List<string>();
  foreach(var pair in parsed.Where(p=>new[]{"patches/","jsonpatches/","compatibility/"}.Any(c=>new AssetLocation(p.Key).Path.StartsWith(c)))){
   var actual=Read(pair.Key);
   foreach(var prop in ((JContainer)pair.Value).DescendantsAndSelf().OfType<JObject>().SelectMany(o=>o.Properties()).Where(p=>p.Name.Equals("dependsOn",StringComparison.OrdinalIgnoreCase))){
    if(prop.Value is not JArray deps)continue;dependencyArrays++;
    var expected=(JArray)deps.DeepClone();
    foreach(var id in expected.OfType<JObject>().SelectMany(o=>o.Properties()).Where(p=>p.Name.Equals("modid",StringComparison.OrdinalIgnoreCase)))if((string)id.Value=="combatoverhaul")id.Value="combatoverhaulfork";
    var observed=actual.SelectToken(prop.Value.Path)?.DeepClone();
    if(pair.Key=="equusdestrier:patches/wearables.json"&&observed is JArray equus)
     foreach(var guard in equus.OfType<JObject>().Where(o=>(string)o["modid"]=="cartwrightscaravan"&&!deps.OfType<JObject>().Any(d=>(string)d["modid"]=="cartwrightscaravan")).ToArray())guard.Remove();
    if(!JToken.DeepEquals(expected,observed))differences.Add(pair.Key+"#"+prop.Value.Path);
   }
  }
  Check(dependencyArrays>0&&differences.Count==0,$"all {dependencyArrays} original dependency arrays preserve order, casing, invert, versions, unrelated ids and primitive members"+(differences.Count==0?"":" differences="+string.Join(",",differences.Take(6))));
  if(baseline)return;
  // Exercise every original operation positively even when the real pack has no
  // examples of that spelling/shape. No fixture files or production assets are edited.
  var saved=assets;assets=new();
  try{
   foreach(var key in new[]{"modid","modId","modID","ModID"})foreach(var family in new[]{"patches/","jsonpatches/","compatibility/provider/patches/","patches/compatibility/provider/patches/"})foreach(var shape in new[]{"flat","nested","value"})foreach(bool invert in new[]{false,true}){
    var dependency=new JObject{[key]="combatoverhaul",["invert"]=invert,["version"]="1.2.3",["note"]="combatoverhaul"};
    var patch=new JObject{["dependsOn"]=new JArray(dependency,new JObject{[key]="othermod"},"combatoverhaul",null,17),["value"]="unchanged"};
    JToken root=shape=="nested"?new JArray{new JArray{patch}}:shape=="value"?new JArray(new JObject{["value"]=patch}):new JArray(patch);
    string location="contract:"+family+key+"-"+shape+"-"+invert+".json";
    assets[location]=new Vintagestory.Common.Asset(Encoding.UTF8.GetBytes(root.ToString()),new AssetLocation(location),null);
   }
   var expected=assets.ToDictionary(p=>p.Key,p=>Read(p.Key));var coverage=new int[operations.Length];
   foreach(var pair in expected)for(int i=0;i<operations.Length;i++){
    var op=operations[i];if(!System.Text.RegularExpressions.Regex.IsMatch(pair.Key,((string)op["file"]).Substring(2)))continue;
    var selector=new JsonObjectPath((string)op["path"]);
    coverage[i]+=selector.Get(Read(pair.Key),api).Count;
    selector.Set(pair.Value,op["value"].DeepClone(),api);
   }
   repair.GetMethod("BeforePatches").Invoke(null,new object[]{api});
   Check(expected.Count==96&&expected.All(p=>JToken.DeepEquals(p.Value,Read(p.Key))),"96 synthetic original-valid combinations: casing x category x depth x inversion exactly equal native path mutations");
   // Also exercise the original nested-compatibility regex under a supported
   // top-level category rather than an invented asset root.
   Check(coverage.All(n=>n>0),"every one of the 24 bundled retarget operations has a positive native-path witness: "+string.Join(",",coverage));
   var once=assets.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());repair.GetMethod("BeforePatches").Invoke(null,new object[]{api});
   Check(assets.All(p=>p.Value.Data.SequenceEqual(once[p.Key])),"targeted dependency retarget is byte-idempotent");
  }finally{assets=saved;}
 }
 public static int Main(string[] args){
 AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{string n=new AssemblyName(e.Name).Name+".dll";foreach(var d in new[]{args[1],args[1]+"/Lib",args[1]+"/Mods",args[2]}){var p=System.IO.Path.Combine(d,n);if(System.IO.File.Exists(p))return Assembly.LoadFrom(p);}return null;};
 var raw=JsonConvert.DeserializeObject<Dictionary<string,string>>(System.IO.File.ReadAllText(args[0]));
 foreach(var p in raw){byte[] data=Encoding.UTF8.GetBytes(p.Value);string k=p.Key;assets[k]=ContractProxy.Make<IAsset>((m,a)=>{if(m.Name=="get_Data")return data;if(m.Name=="set_Data"){data=(byte[])a[0];return null;}if(m.Name=="get_Location")return new AssetLocation(k);if(m.Name=="ToObject")return JsonConvert.DeserializeObject(Encoding.UTF8.GetString(data),m.GetGenericArguments()[0]);return Def(m.ReturnType);});}
 var manager=ContractProxy.Make<IAssetManager>((m,a)=>{if(m.Name=="TryGet"||m.Name=="Get")return assets.GetValueOrDefault(a[0].ToString());if(m.Name=="GetMany")return assets.Where(p=>p.Key.Split(':')[1].StartsWith((string)a[0])&&(a.Length<2||a[1]==null||p.Key.StartsWith((string)a[1]+":"))).Select(p=>p.Value).ToList();return Def(m.ReturnType);});
 var mods=ContractProxy.Make<IModLoader>((m,a)=>m.Name=="IsModEnabled"?(object)new[]{"cartwrightscaravan","combatoverhaulfork","armoryfork","quiversfork","walkingstick"}.Contains((string)a[0]):Def(m.ReturnType));
 var logger=ContractProxy.Make<ILogger>((m,a)=>Def(m.ReturnType));
 api=ContractProxy.Make<ICoreAPI>((m,a)=>m.Name=="get_Assets"?manager:m.Name=="get_ModLoader"?mods:m.Name=="get_Logger"?logger:m.Name=="get_Side"?EnumAppSide.Server:Def(m.ReturnType));
 bool baseline=args.Contains("--baseline");
 var type=typeof(ContractTest).Assembly.GetType("Pszczoly112Compat.ContractsRepair");
 if(!baseline) type?.GetMethod("BeforePatches").Invoke(null,new object[]{api});
 DependencyEquivalence(raw,type,baseline);
 var replacement=Read("temporalsymphony:patches/shapes/thunderlord.json").OfType<JObject>().First(p=>(string)p["path"]=="/animations")["value"].OfType<JObject>().Select(a=>(string)a["code"]).ToArray();Check(!Read("temporalsymphony:patches/thunderlord/animations.json").OfType<JObject>().Any(p=>(string)p["path"]=="/animations/-" && replacement.Contains((string)p["value"]?["code"])),"Temporal duplicate named animation appends migrated into authoritative replacement independently of loader ordering");
 var syrup=(JArray)Read("saucealot:compatibility/expandedfoods/patches/pietoppings.json");
 Check(syrup.Skip(9).Take(3).All(p=>((string)p["file"]).Contains(":compatibility/")),"Saucealot three nested EF targets resolve actual assets");
 Check(((JArray)Read("equusdestrier:patches/wearables.json"))[3]["dependsOn"] is JArray deps && deps.Any(d=>(string)d["modid"]=="cartwrightscaravan" && (bool)d["invert"]),"Equus legacy bed removal gated against Cartwright competing removal");
 Check(Read("combatoverhaul:jsonpatches/retarget-combatoverhaul-compat.json").Count()==0,"broad dependency retarget replaced by targeted semantic traversal");
 Check(!assets.Where(p=>!p.Key.Contains("retarget-combatoverhaul") && (p.Key.Contains(":patches/") || p.Key.Contains(":jsonpatches/"))).SelectMany(p=>Read(p.Key).SelectTokens("$..dependsOn[*].modid")).Any(t=>(string)t=="combatoverhaul"),"fork dependency references repaired without scanning primitive dependency array members");
 foreach(var animal in new[]{"bear","pig-wild"}){
 var p=Read("combatoverhaul:jsonpatches/entities/animals/"+animal+".json");
 var entity=Read(animal=="bear"?"game:entities/animal/mammal/bear-adult.json":"game:entities/animal/mammal/hooved/pig-adult.json");
 bool paths=true;int count=0;
 foreach(var op in p.Children<JObject>().Where(p=>((string)p["path"]).Contains("aitasks"))){
 var path=new JsonObjectPath((string)op["path"]);var parents=path.GetParent(entity,out string child,api);
 paths &= parents.Count>0 && parents.All(t=>(string)t["code"]=="meleeattack");count++;
 }
 Check(paths&&count>0,"bundled JsonPatchesLib paths address "+animal+" melee tasks, never seekentity");
 }
 // Simulate post-provider empty variant chain, not a crafted repair input.
 var club=Read("game:itemtypes/tool/club.json");club["allowedVariants"]=new JArray();assets["game:itemtypes/tool/club.json"].Data=Encoding.UTF8.GetBytes(club.ToString());
 var before=assets.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());
 if(!baseline)type?.GetMethod("BeforeRegistries").Invoke(null,new object[]{api});
 Check((string)Read("chiseltools:blocktypes/tiles.json")["shape"]?["base"]=="game:block/basic/cube","ChiselTools full-cube tiles reuse actual native cube geometry instead of missing shape");
 Check((bool?)Read("game:itemtypes/tool/club.json")["enabled"]==false,"disable only accidental bare vanilla club when fork replacement exists and allowedVariants is empty");
 int cups=0;
 foreach(var p in assets.Where(p=>p.Key.StartsWith("bricklayers:blocktypes/clay/")&&new[]{"cupcolored.json","mugcolored.json","mugglazed.json"}.Any(p.Key.EndsWith))){foreach(var props in Read(p.Key).SelectTokens("$..liquidContainerProps").OfType<JObject>()){
 cups++;Check((float?)props["drinkPortionSize"]==(float)props["capacityLitres"],"drink portion matches authored capacity "+p.Key);
 var native=props.ToObject<Vintagestory.GameContent.LiquidTopOpenContainerProps>();Check(native.DrinkPortionSize==native.CapacityLitres,"native liquid props retain fractional drink size");}}
 Check(cups>=4,"all Bricklayers cup attribute branches tested");
 var codes=new List<string>();int added=0;bool smithingExpansionCodes=true;
 foreach(var p in assets.Where(p=>p.Key.Contains(":recipes/smithing/")&&new[]{"walkingstick:","combatoverhaul:","armory:","quiversandsheaths:"}.Any(p.Key.StartsWith))){var root=Read(p.Key);foreach(var rec in root is JArray a?a.Children<JObject>().ToArray():new[]{(JObject)root}){codes.Add((string)rec["code"]);var native=rec.ToObject<Vintagestory.GameContent.SmithingRecipe>();if(native.Code!=null)added++;string variant=(string)rec["ingredient"]?["name"];if(variant!=null && ((string)rec["ingredient"]?["code"]??"").Contains('*')){var c=native.Clone();var i=native.Clone();var fill=typeof(Vintagestory.GameContent.SmithingRecipe).GetMethod("FillPlaceHolder",BindingFlags.Instance|BindingFlags.NonPublic);fill.Invoke(c,new object[]{variant,"copper"});fill.Invoke(i,new object[]{variant,"iron"});smithingExpansionCodes &= c.Code!=null && i.Code!=null && c.Code!=i.Code;}}}
 Check(smithingExpansionCodes,"native SmithingRecipe placeholder expansion generates distinct copper/iron recipe identities");
 Check(codes.Count>30&&codes.All(c=>!string.IsNullOrEmpty(c))&&codes.Distinct().Count()==codes.Count,"smithing recipe templates have unique stable codes ("+codes.Count+")");
 Check(added==codes.Count,"native SDK smithing deserialization accepts every template code");
 if(!baseline){var once=assets.ToDictionary(p=>p.Key,p=>p.Value.Data.ToArray());type.GetMethod("BeforeRegistries").Invoke(null,new object[]{api});Check(assets.All(p=>p.Value.Data.SequenceEqual(once[p.Key])),"late repair idempotent");}
 if(!baseline)NativePhases();
 Console.WriteLine($"{checks-failures}/{checks} checks passed; failures={failures}; baseline={baseline}");return failures==0?0:1;
 }
}
