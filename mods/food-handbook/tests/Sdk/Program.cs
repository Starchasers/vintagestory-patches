using System.Reflection.Emit;
using HarmonyLib;
using Kuboczoch.FoodHandbook;

void Check(bool ok,string name) { if(!ok) throw new Exception(name); Console.WriteLine("PASS "+name); }
var generator=new DynamicMethod("labels",typeof(void),Type.EmptyTypes).GetILGenerator();
var label=generator.DefineLabel();
var marker=new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock);
var before=new CodeInstruction(OpCodes.Ldc_I4,12); // dev32 pie cap belongs to ACA, not the replacement.
var call=new CodeInstruction(OpCodes.Call,SectionCompositionPatch.Helper);
call.labels.Add(label); call.blocks.Add(marker);
var after=new CodeInstruction(OpCodes.Ret);
var converted=SectionCompositionPatch.Transpiler(new[]{before,call,after}).ToArray();
Check(converted.Length==5 && ReferenceEquals(converted[0],before) && ReferenceEquals(converted[4],after),"single helper replacement preserves unrelated ACA instructions and pie cap");
Check(converted[1].opcode==OpCodes.Ldarg_S && (byte)converted[1].operand==5 && converted[2].opcode==OpCodes.Ldarg_0,"exact reviewed Postfix component/ref-result argument ABI");
Check(converted[1].labels.SequenceEqual(new[]{label}) && converted[1].blocks.Single().Equals(marker),"branch labels and exception boundaries stay on first inserted instruction");
Check(converted[3].Calls(AccessTools.Method(typeof(SectionCompositionPatch),"Compose")) && !converted.Any(i=>i.Calls(SectionCompositionPatch.Helper)),"only helper call redirected to transactional composition");
foreach(var unknown in new[]{Array.Empty<CodeInstruction>(),new[]{call,call}}) {
 bool failed=false;try { SectionCompositionPatch.Transpiler(unknown).ToArray(); } catch(InvalidOperationException) { failed=true; }
 Check(failed,"unknown helper call count fails closed: "+unknown.Length);
}
Console.WriteLine("SDK-backed transpiler tests only; no live Harmony detour, renderer or recipe registry executed.");
