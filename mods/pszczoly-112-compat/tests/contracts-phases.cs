using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.Common;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using JsonPatchLib;

public partial class ContractTest {
 sealed class PhaseMod:Mod {public PhaseMod(string id){typeof(Mod).GetProperty("Info").SetValue(this,new ModInfo{ModID=id,Version="1.0.0"});}}
 // Exercise the real ModSystem entry points and native patch engines. The registry
 // loader's order is checked, not invoked: creating a world/registry is out of scope.
 static void NativePhases(){
  var early=new Pszczoly112Compat.PszczolyPatchContracts();
  var late=new Pszczoly112Compat.PszczolyRegistryContracts();
  var compatibility=new ModCompatiblityUtil();var library=new JsonPatchLibSystem();
  var native=new ModJsonPatchLoader();var registry=new ModRegistryObjectTypeLoader();
  var systems=new ModSystem[]{compatibility,early,library,native,late,registry};
  Check(systems.Zip(systems.Skip(1),(a,b)=>a.ExecuteOrder()<b.ExecuteOrder()).All(x=>x),
   "real ModSystem orders: compatibility < patch repair < JsonPatchesLib < native patches < registry repair < native registry: "+string.Join(",",systems.Select(s=>s.GetType().Name+"="+s.ExecuteOrder())));
  foreach(var side in new[]{EnumAppSide.Server,EnumAppSide.Client}){
   var local=new Dictionary<AssetLocation,IAsset>();var log=new List<string>();
   var manager=ContractProxy.Make<IAssetManager>((m,a)=>{
    if(m.Name=="get_AllAssets")return local;
    if(m.Name=="TryGet"||m.Name=="Get")return local.GetValueOrDefault((AssetLocation)a[0]);
    if(m.Name=="Add"){local[(AssetLocation)a[0]]=(IAsset)a[1];return null;}
    if(m.Name=="GetLocations")return local.Keys.Where(k=>k.Path.StartsWith((string)a[0])&&(a.Length<2||a[1]==null||k.Domain==(string)a[1])).ToList();
    if(m.Name=="GetMany")return local.Where(p=>p.Key.Path.StartsWith((string)a[0])&&(a.Length<2||a[1]==null||p.Key.Domain==(string)a[1])).Select(p=>p.Value).ToList();
    if(m.Name=="GetManyInCategory")return local.Where(p=>p.Key.Path.StartsWith((string)a[0]+"/"+(string)a[1])).Select(p=>p.Value).ToList();
    return Def(m.ReturnType);
   });
   void Add(string name,string text){var loc=new AssetLocation(name);local[loc]=new Asset(Encoding.UTF8.GetBytes(text),loc,null);}
   Add("contract:itemtypes/sentinel.json","{marker:'original',compatibilityMarker:false}");
   Add("contract:compatibility/combatoverhaulfork/patches/remapped.json","[{file:'contract:itemtypes/sentinel.json',op:'replace',path:'/compatibilityMarker',value:true,dependsOn:[{modid:'combatoverhaul'}]}]");
   Add("contract:jsonpatches/retargeted.json","[{file:'contract:itemtypes/sentinel.json',op:'replace',path:'/marker',value:'library',dependsOn:[{modid:'combatoverhaul'}]}]");
   Add("contract:patches/retargeted.json","[{file:'contract:itemtypes/sentinel.json',op:'replace',path:'/marker',value:'native',dependsOn:[{modid:'combatoverhaul'}]}]");
   Add("game:itemtypes/tool/club.json","{allowedVariants:[]}");
   Add("game:itemtypes/combatoverhaul/club.json","{}");
   var mods=new List<Mod>{new PhaseMod("combatoverhaulfork")};
   var loader=ContractProxy.Make<IModLoader>((m,a)=>m.Name switch{"get_Mods"=>mods,"IsModEnabled"=>(string)a[0]=="combatoverhaulfork",_=>Def(m.ReturnType)});
   var logger=ContractProxy.Make<ILogger>((m,a)=>{if(m.Name=="Error"||m.Name=="Warning")log.Add(string.Join(" ",a.Select(x=>x?.ToString())));return Def(m.ReturnType);});
   var world=ContractProxy.Make<IWorldAccessor>((m,a)=>m.Name=="get_Logger"?logger:m.Name=="get_Config"?new TreeAttribute():Def(m.ReturnType));
   var phaseApi=ContractProxy.Make<ICoreAPI>((m,a)=>m.Name switch{"get_Assets"=>manager,"get_ModLoader"=>loader,"get_Logger"=>logger,"get_Side"=>side,"get_World"=>world,_=>Def(m.ReturnType)});
   JToken ReadLocal(string name)=>JToken.Parse(Encoding.UTF8.GetString(local[new AssetLocation(name)].Data));
   compatibility.StartPre(phaseApi);compatibility.AssetsLoaded(phaseApi);
   Check(local.ContainsKey(new AssetLocation("combatoverhaulfork:patches/remapped.json")),side+" real compatibility ModSystem exposes optional patch before retarget");
   Check((string)ReadLocal("contract:patches/retargeted.json")[0]["dependsOn"][0]["modid"]=="combatoverhaul",side+" before early phase dependency is original");
   early.AssetsLoaded(phaseApi);
   Check(new[]{"patches","jsonpatches"}.All(c=>(string)ReadLocal("contract:"+c+"/retargeted.json")[0]["dependsOn"][0]["modid"]=="combatoverhaulfork"),side+" production AssetsLoaded retargets both engines before execution");
   library.AssetsLoaded(phaseApi);
   Check((string)ReadLocal("contract:itemtypes/sentinel.json")["marker"]=="library",side+" real JsonPatchesLib observes repaired dependency");
   native.AssetsLoaded(phaseApi);
   Check((string)ReadLocal("contract:itemtypes/sentinel.json")["marker"]=="native",side+" real native patch loader executes after library");
   Check((bool?)ReadLocal("contract:itemtypes/sentinel.json")["compatibilityMarker"]==true,side+" compatibility-remapped patch executes with repaired dependency");
   Check(ReadLocal("game:itemtypes/tool/club.json")["enabled"]==null,side+" registry repair has not run during patches");
   late.AssetsLoaded(phaseApi);
   Check((bool?)ReadLocal("game:itemtypes/tool/club.json")["enabled"]==false,side+" production late AssetsLoaded repairs registry input");
   Check(log.Count==0,side+" phase smoke emits no warnings/errors: "+string.Join(";",log));
  }
 }
}
