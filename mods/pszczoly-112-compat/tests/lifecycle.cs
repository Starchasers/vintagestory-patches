using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Pszczoly112Compat;
using System.Runtime.Loader;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Client;
using CaveSymphony.Network;
using CaveSymphony.Client;
using Commercially.Common.ModSystems;

public class Double : DispatchProxy
{
 public System.Func<MethodInfo,object[],object> Handler;
 protected override object Invoke(MethodInfo m, object[] a) => Handler(m,a);
 public static T Make<T>(System.Func<MethodInfo,object[],object> f) where T:class {var x=Create<T,Double>();((Double)(object)x).Handler=f;return x;}
 public static object Default(Type t) => t==typeof(void)?null:t.IsValueType?Activator.CreateInstance(t):null;
}
class Program
{
 static int passed;
 static int commercialCalls;
 [MethodImpl(MethodImplOptions.NoInlining)] public static int ForeignMethod()=>7;
 public static bool ForeignPrefix(ref int __result){__result=19;return false;}
 public static void CountCommercial(){commercialCalls++;}
 static void Check(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
 static void Main(string[] args)
 {
  if(args.Length != 2) throw new ArgumentException("Usage: lifecycle <exact-1.22.7-sdk> <exact-provider-dir>");
  string sdk=Path.GetFullPath(args[0]), providers=Path.GetFullPath(args[1]);
  AssemblyLoadContext.Default.Resolving += (ctx,n) => {var bundled=Directory.GetFiles(providers,"*-"+n.Name+".dll").SingleOrDefault();if(bundled!=null)return ctx.LoadFromAssemblyPath(bundled);foreach(var p in new[]{sdk,sdk+"/Lib",sdk+"/Mods"}){var f=Path.Combine(p,n.Name+".dll");if(File.Exists(f))return ctx.LoadFromAssemblyPath(f);}return null;};
  Run();Console.WriteLine($"RESULT {passed} assertions passed; headless exact-provider execution, no live world/graphics");
 }
 static void Run()
 {
  int regs=0, callbacks=0; Delegate received=null;
  var cache=new Dictionary<string,object>();
  var logger=Double.Make<ILogger>((m,a)=>Double.Default(m.ReturnType));
  IClientNetworkChannel channel=null;
  channel=Double.Make<IClientNetworkChannel>((m,a)=>{if(m.Name=="SetMessageHandler")received=(Delegate)a[0];return m.ReturnType.IsInstanceOfType(channel)?channel:Double.Default(m.ReturnType);});
  var network=Double.Make<IClientNetworkAPI>((m,a)=>{if(m.Name=="RegisterChannel"){regs++;return channel;} if(m.Name=="GetChannel")return channel;return Double.Default(m.ReturnType);});
  var events=Double.Make<IClientEventAPI>((m,a)=>{if(m.Name=="add_LevelFinalize")callbacks++;return Double.Default(m.ReturnType);});
  var api=Double.Make<ICoreClientAPI>((m,a)=>m.Name switch {"get_Side"=>EnumAppSide.Client,"get_Logger"=>logger,"get_Network"=>network,"get_Event"=>events,"get_ObjectCache"=>cache,_=>Double.Default(m.ReturnType)});
  var q=typeof(QuakeChannel);
  void Reset(){q.GetField("clientInstance",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,null);regs=0;callbacks=0;}
  Reset(); QuakeChannel.GetOrCreate(api); new CaveSymphonyClient().StartClientSide(api);
  Check(regs==2,"unpatched exact CaveSymphony registers same client channel twice");
  Check(callbacks==1,"baseline keeps LevelFinalize callback");
  var caveMethod=AccessTools.Method(typeof(CaveSymphonyClient),"StartClientSide");
  var commercialMethod=AccessTools.Method(typeof(CommerciallyModSystem),"Dispose");
  var messages=new List<string>();
  var fake=AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("CaveSymphony"),AssemblyBuilderAccess.Run);
  using(var refusedRepair=new LifecycleRepairs(messages.Add))
  {
   Check(refusedRepair.Install(new[]{fake})==0,"wrong/dynamic provider rejected without patching");
   Check(messages.Any(x=>x.Contains("REFUSED CaveSymphony")),"wrong provider refusal emits explicit diagnostic");
  }
  Check(!LifecycleRepairs.AcceptAssembly(typeof(CaveSymphonyClient).Assembly,"CaveSymphony",new string('0',64),messages.Add),"wrong exact hash rejected");
  Check(messages.Any(x=>x.Contains("expected "+new string('0',64))),"hash refusal records actual and expected hashes");
  Check(!LifecycleRepairs.AcceptAssembly(typeof(Program).Assembly,"CaveSymphony",LifecycleRepairs.CaveHash,messages.Add),"foreign assembly identity rejected");
  int beforeMissing=messages.Count;
  using(var missingRepair=new LifecycleRepairs(messages.Add)) Check(missingRepair.Install(Array.Empty<Assembly>())==0,"missing providers remain untouched");
  Check(messages.Count==beforeMissing,"optional providers absent emit no warning or error");
  using(var duplicateRepair=new LifecycleRepairs(messages.Add)) Check(duplicateRepair.Install(new[]{fake,typeof(CaveSymphonyClient).Assembly})==0,"ambiguous same-name providers rejected");
  var foreign=new Harmony("lifecycle.tests.foreign");
  var sentinel=AccessTools.Method(typeof(Program),nameof(ForeignMethod));
  foreign.Patch(sentinel,prefix:new HarmonyMethod(typeof(Program),nameof(ForeignPrefix)));
  foreign.Patch(commercialMethod,prefix:new HarmonyMethod(typeof(Program),nameof(CountCommercial)));
  Check(ForeignMethod()==19,"unrelated Harmony patch runs before lifecycle install");
  // Preserve the baseline Commercially NRE before installing its prefix below.
  var commercial=new CommerciallyModSystem();
  AccessTools.Field(typeof(CommerciallyModSystem),"_CoreClientApi").SetValue(commercial,api);
  bool threw=false;try{commercial.Dispose();}catch(NullReferenceException){threw=true;}
  Check(threw,"unpatched exact Commercially.Dispose reproduces NRE with missing mesh cache");
  var repairs=new LifecycleRepairs(messages.Add);
  Check(repairs.Install(new[]{typeof(CaveSymphonyClient).Assembly,typeof(CommerciallyModSystem).Assembly})==2,"production installer accepts two exact pack providers");
  Check(Harmony.GetPatchInfo(caveMethod).Owners.Contains(LifecycleRepairs.Owner),"dedicated pack owner installs CaveSymphony patch");
  Check(Harmony.GetPatchInfo(commercialMethod).Owners.Contains(LifecycleRepairs.Owner),"dedicated pack owner installs Commercially patch");
  Check(ForeignMethod()==19,"foreign method behavior unaffected after lifecycle install");
  using(var concurrent=new LifecycleRepairs(messages.Add))
   Check(concurrent.Install(new[]{typeof(CaveSymphonyClient).Assembly,typeof(CommerciallyModSystem).Assembly})==0,"another lifecycle instance cannot duplicate owner patches");
  Check(Harmony.GetPatchInfo(caveMethod).Owners.Contains(LifecycleRepairs.Owner),"disposing shared lease preserves active instance patches");
  Reset();QuakeChannel.GetOrCreate(api);new CaveSymphonyClient().StartClientSide(api);
  Check(regs==1,"patched exact CaveSymphony network-first startup registers once");Check(callbacks==1,"patch preserves LevelFinalize callback");
  Reset();new CaveSymphonyClient().StartClientSide(api);QuakeChannel.GetOrCreate(api);
  Check(regs==1,"patched exact CaveSymphony client-first startup registers once");
  int broadcasts=0;QuakeChannel.GetOrCreate(api).OnQuakeBroadcast += ()=>broadcasts++;
  received.DynamicInvoke(new QuakeEventPacket());Check(broadcasts==1,"patched channel preserves QuakeChannel packet-to-event callback");
  bool refused=false;try{LifecycleRepairs.RemoveDuplicateClientChannel(Array.Empty<CodeInstruction>(), caveMethod).ToArray();}catch(InvalidOperationException){refused=true;}Check(refused,"candidate refuses unsupported IL");
  // Native register API creates independent channels even for the same name.
  var native=(Vintagestory.Client.NoObf.NetworkAPI)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Vintagestory.Client.NoObf.NetworkAPI));
  AccessTools.Field(native.GetType(),"clientchannels").SetValue(native,new Dictionary<int,Vintagestory.Client.NoObf.NetworkChannel>());
  var one=native.RegisterChannel("cavesymphony-quake");var two=native.RegisterChannel("cavesymphony-quake");
  Check(!ReferenceEquals(one,two),"native engine RegisterChannel does not deduplicate names");
  // Native handshake succeeds for the repaired one-registration shape. No socket/world constructor.
  foreach(string field in new[]{"clientchannels","clientchannelsUdp","channels","channelsUdp","earlyPackets","earlyUdpPackets"}){var f=AccessTools.Field(native.GetType(),field);f.SetValue(native,Activator.CreateInstance(f.FieldType));}
  var unique=native.RegisterChannel("cavesymphony-quake");
  var packet=new Packet_NetworkChannels();packet.SetChannelNames(new[]{"cavesymphony-quake"});packet.SetChannelIds(new[]{7});packet.SetChannelUdpNames(Array.Empty<string>());packet.SetChannelUdpIds(Array.Empty<int>());
  AccessTools.Method(native.GetType(),"HandleChannelsPacket").Invoke(native,new object[]{new Packet_Server{NetworkChannels=packet}});
  Check(unique.Connected && ReferenceEquals(native.GetChannel("cavesymphony-quake"),unique),"native handshake connects repaired single registration without warning path");
  commercial.Dispose();Check(!cache.ContainsKey("textureSwappableMeshes"),"patched missing cache exits safely");
  var mesh=new MeshData();mesh.xyz=new float[]{1,2,3};
  var dict=new Dictionary<string,MeshData>{{"one",mesh},{"alias",mesh},{"null",null}};cache["textureSwappableMeshes"]=dict;
  commercial.Dispose();Check(dict.Count==0 && !cache.ContainsKey("textureSwappableMeshes"),"patched existing cache clears ownership including aliases/null entries");Check(mesh.xyz==null,"patched existing mesh actually executes native Dispose");
  commercial.Dispose();Check(!cache.ContainsKey("textureSwappableMeshes"),"patched repeated disposal safe");
  new CommerciallyModSystem().Dispose();Check(true,"patched uninitialized/server-side disposal safe");
  Check(commercialCalls>=4,"foreign Commercially prefix still runs alongside owned prefix");
  bool foreignRefused=false;
  try { LifecycleRepairs.RemoveDuplicateClientChannel(Array.Empty<CodeInstruction>(),sentinel).ToArray(); }
  catch(InvalidOperationException){foreignRefused=true;}
  Check(foreignRefused,"transpiler rejects foreign method even if invoked directly");
  bool doubleInstall=false;try{repairs.Install(Array.Empty<Assembly>());}catch(InvalidOperationException){doubleInstall=true;}
  Check(doubleInstall,"duplicate install rejected before installing extra patches");
  repairs.Dispose();repairs.Dispose();
  Check(!(Harmony.GetPatchInfo(caveMethod)?.Owners.Contains(LifecycleRepairs.Owner)??false),"cleanup removes owned CaveSymphony patch");
  Check(!(Harmony.GetPatchInfo(commercialMethod)?.Owners.Contains(LifecycleRepairs.Owner)??false),"cleanup removes owned Commercially patch");
  Check(Harmony.GetPatchInfo(commercialMethod).Owners.Contains(foreign.Id),"cleanup retains foreign patch on same target");
  Check(ForeignMethod()==19,"cleanup retains unrelated foreign method patch");
  Reset();QuakeChannel.GetOrCreate(api);new CaveSymphonyClient().StartClientSide(api);
  Check(regs==2,"unpatch restores exact provider original registration behavior");
  bool afterDispose=false;try{repairs.Install(Array.Empty<Assembly>());}catch(ObjectDisposedException){afterDispose=true;}
  Check(afterDispose,"disposed lifecycle owner cannot reinstall");
  foreign.UnpatchAll(foreign.Id);
  NativeIntegration();
  IntegrationMismatch();
  SourceAssemblyOwnership();
 }
 public sealed class DisposeProbe : ModSystem
 {
  public Action Observe;
  public override double ExecuteOrder()=>2;
  public override void Dispose()=>Observe();
 }
 sealed class TestMod : Mod {}
 static void NativeIntegration()
 {
  var cave=AccessTools.Method(typeof(CaveSymphonyClient),"StartClientSide");
  var commercial=AccessTools.Method(typeof(CommerciallyModSystem),"Dispose");
  bool Owned(MethodBase m)=>Harmony.GetPatchInfo(m)?.Owners.Contains(LifecycleRepairs.Owner)??false;
  foreach(bool clientFirst in new[]{true,false})
  {
   var errors=new List<string>();
   var logger=Double.Make<ILogger>((m,a)=>{if(m.Name=="Error" || m.Name=="Warning")errors.Add(string.Join(" ",a.Select(x=>x?.ToString())));return Double.Default(m.ReturnType);});
   Vintagestory.Common.ModLoader Make(EnumAppSide side, bool providers)
   {
    var early=new PszczolyLifecycleRepairs();var late=new PszczolyLifecycleCleanup();
    var provider=new CommerciallyModSystem();var cache=new Dictionary<string,object>();
    var mesh=new MeshData{xyz=new float[]{1,2,3}};
    if(side==EnumAppSide.Client)cache["textureSwappableMeshes"]=new Dictionary<string,MeshData>{{"one",mesh}};
    // No compile-context filesystem setup: native dispatch/disposal only.
    var loader=(Vintagestory.Common.ModLoader)RuntimeHelpers.GetUninitializedObject(typeof(Vintagestory.Common.ModLoader));
    AccessTools.Field(typeof(Vintagestory.Common.ModLoader),"logger").SetValue(loader,logger);
    var api=Double.Make<ICoreClientAPI>((m,a)=>m.Name switch {"get_Side"=>side,"get_Logger"=>logger,"get_ModLoader"=>loader,"get_ObjectCache"=>cache,_=>Double.Default(m.ReturnType)});
    if(side==EnumAppSide.Client)AccessTools.Field(typeof(CommerciallyModSystem),"_CoreClientApi").SetValue(provider,api);
    var probe=new DisposeProbe{Observe=()=>{
     Check(Owned(commercial),"native forward disposal retains Commercially repair through provider ("+side+")");
     if(side==EnumAppSide.Client)Check(mesh.xyz==null && !cache.ContainsKey("textureSwappableMeshes"),"native provider disposal runs repaired real mesh cleanup before late owner release");
    }};
    var systems=providers?new List<ModSystem>{late,provider,probe,new CaveSymphonyClient(),early}:new List<ModSystem>{late,early};
    systems=systems.OrderBy(x=>x.ExecuteOrder()).ToList();
    var mod=new TestMod();typeof(Mod).GetProperty("Logger").SetValue(mod,logger);
    foreach(var system in systems)typeof(ModSystem).GetProperty("Mod").SetValue(system,mod);
    AccessTools.Field(typeof(Vintagestory.Common.ModLoader),"api").SetValue(loader,api);
    AccessTools.Field(typeof(Vintagestory.Common.ModLoader),"enabledSystems").SetValue(loader,systems);
    // Exercise native dispatch of the shipping integration callbacks. Provider config,
    // database/world initialization is outside this headless loader-order fixture.
    var callbacks=new List<ModSystem>{early,late};
    loader.RunModPhase(ref callbacks,Vintagestory.Common.ModRunPhase.Pre);
    loader.RunModPhase(ref callbacks,Vintagestory.Common.ModRunPhase.Pre);
    loader.RunModPhase(ref callbacks,Vintagestory.Common.ModRunPhase.Normal);
    Check(callbacks.Count==2,"native Normal phase retains installer and late cleanup on "+side);
    return loader;
   }
   var server=Make(EnumAppSide.Server,true);
   Check(Owned(commercial) && !Owned(cave),"dedicated StartPre installs only applicable provider patch, despite globally loaded Cave assembly");
   var client=Make(EnumAppSide.Client,true);
   Check(Owned(cave) && Owned(commercial),"actual ModSystem StartPre installs both exact providers for client");
   (clientFirst?client:server).Dispose();
   Check(Owned(commercial),"first side teardown preserves other loader's provider lease");
   Check(Owned(cave)==!clientFirst,"Cave owner lifetime follows its client loader only");
   (clientFirst?server:client).Dispose();
   Check(!Owned(cave) && !Owned(commercial),"last native late cleanup removes both owners (clientFirst="+clientFirst+")");
   Check(errors.Count==0,"native integration startup/disposal emits no errors or warnings");
   var empty=Make(EnumAppSide.Server,false);empty.Dispose();empty.Dispose();
   Check(errors.Count==0 && !Owned(commercial),"optional absent providers and repeated native disposal remain silent and unpatched");
  }
 }
 static void IntegrationMismatch()
 {
  var assembly=System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("CaveSymphony"),System.Reflection.Emit.AssemblyBuilderAccess.Run);
  var type=assembly.DefineDynamicModule("changed").DefineType("ChangedProvider",TypeAttributes.Public,typeof(ModSystem)).CreateType();
  var errors=new List<string>();
  var logger=Double.Make<ILogger>((m,a)=>{if(m.Name=="Error")errors.Add(string.Join(" ",a));return Double.Default(m.ReturnType);});
  var loader=Double.Make<IModLoader>((m,a)=>m.Name=="get_Systems"?new[]{(ModSystem)Activator.CreateInstance(type)}:Double.Default(m.ReturnType));
  var api=Double.Make<ICoreAPI>((m,a)=>m.Name switch {"get_Side"=>EnumAppSide.Client,"get_Logger"=>logger,"get_ModLoader"=>loader,_=>Double.Default(m.ReturnType)});
  var owner=new PszczolyLifecycleRepairs();owner.StartPre(api);owner.Release();
  Check(errors.Count==1 && errors[0].Contains("REFUSED CaveSymphony") && errors[0].Contains("no on-disk assembly"),"shipping StartPre reports changed provider loudly at Error level, never suppression");
 }
 static void SourceAssemblyOwnership()
 {
  var source=typeof(CommerciallyModSystem).Assembly;
  var context=new AssemblyLoadContext("lifecycle-independent-provider",false);
  context.Resolving+=(_,name)=>AssemblyLoadContext.Default.LoadFromAssemblyName(name);
  var other=context.LoadFromAssemblyPath(source.Location);
  var one=AccessTools.Method(typeof(CommerciallyModSystem),"Dispose");
  var two=other.GetType(typeof(CommerciallyModSystem).FullName).GetMethod("Dispose");
  Check(!ReferenceEquals(source,other) && one!=two,"distinct source assembly instances expose independent target identities");
  var first=new LifecycleRepairs(Console.WriteLine);var second=new LifecycleRepairs(Console.WriteLine);var shared=new LifecycleRepairs(Console.WriteLine);
  Check(first.Install(new[]{source},false)==1 && second.Install(new[]{other},false)==1 && shared.Install(new[]{source},false)==0,"independent source assemblies install separately; shared source acquires one owner lease");
  first.Dispose();
  Check(Harmony.GetPatchInfo(one).Owners.Contains(LifecycleRepairs.Owner) && Harmony.GetPatchInfo(two).Owners.Contains(LifecycleRepairs.Owner),"disposing first owner retains shared source and independent source patches");
  shared.Dispose();shared.Dispose();
  Check(!(Harmony.GetPatchInfo(one)?.Owners.Contains(LifecycleRepairs.Owner)??false) && Harmony.GetPatchInfo(two).Owners.Contains(LifecycleRepairs.Owner),"final shared-source release unpatches only its exact source target");
  ((ModSystem)Activator.CreateInstance(other.GetType(typeof(CommerciallyModSystem).FullName))).Dispose();
  second.Dispose();second.Dispose();
  Check(!(Harmony.GetPatchInfo(two)?.Owners.Contains(LifecycleRepairs.Owner)??false),"independent source last release unpatches idempotently");
 }
}
