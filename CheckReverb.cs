using System;
using System.Reflection;
using System.Linq;
using System.Reflection.Emit;
using System.Collections.Generic;
using HarmonyLib;
class Test {
 static void Main(){
 var modAsm=Assembly.LoadFrom("SpaceIndustry/SpaceIndustry.dll");
 var mutationPatch=modAsm.GetType("SpaceIndustry.StationMutation");
 var functional=AccessTools.Method(typeof(Klei.AI.PlantMutation),"ApplyFunctionalTo");
 var mutationIL=PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(Klei.AI.PlantMutation),"ApplyTo"));
 var patched=((IEnumerable<CodeInstruction>)AccessTools.Method(mutationPatch,"Transpiler").Invoke(null,new object[]{mutationIL})).ToList();
 int hook=patched.FindIndex(i=>i.Calls(AccessTools.Method(mutationPatch,"ForPlant")));
 if(hook<0||patched.Count!=mutationIL.Count+2||patched[hook+1].opcode!=OpCodes.Ldarg_1||!patched[hook+2].Calls(functional))throw new Exception("mutation stack");
 var roll=AccessTools.Method(typeof(SeedProducer),"RollForMutation");
 if(roll.ReturnType!=typeof(bool)||!PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(SeedProducer),"ProduceSeed")).Any(i=>i.Calls(roll)))throw new Exception("seed hook");
 var retry=(Func<float,bool>)AccessTools.Method(modAsm.GetType("SpaceIndustry.OrbitSeedRoll"),"Retry").CreateDelegate(typeof(Func<float,bool>));
 if(Enumerable.Range(0,10000).Count(i=>retry(i/10000f))!=1000||retry(.1f))throw new Exception("second chance");
 var source=(Klei.AI.PlantMutation)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Klei.AI.PlantMutation));
 var darkness=AccessTools.Field(typeof(Klei.AI.PlantMutation),"forcePrefersDarkness");
 darkness.SetValue(source,true);
 source.SelfModifiers=new List<Klei.AI.AttributeModifier>();
 void Put(string name,float v)=>source.SelfModifiers.Add(new Klei.AI.AttributeModifier(name,v,"test"));
 Put("rad",250);Put("temp",-.8f);Put("light",1000);Put("temp",.5f);Put("yield",1);Put("fert",.5f);Put("growth",-.5f);Put("rad",-1);Put("light",-10);Put("other",3);
 var filtered=(Klei.AI.PlantMutation)AccessTools.Method(mutationPatch,"Filter").Invoke(null,new object[]{source,"rad","temp","light"});
 if(source.SelfModifiers.Count!=10||!filtered.SelfModifiers.SequenceEqual(source.SelfModifiers.Skip(3))||
  !(bool)darkness.GetValue(source)||(bool)darkness.GetValue(filtered))throw new Exception("mutation isolation");
 Console.WriteLine("Mutation hook, isolated trait filtering and 10% retry boundary verified");
 var deltaMethod=AccessTools.Method(typeof(Klei.AI.AmountInstance),"GetDelta");
 var dispatcher=AccessTools.Inner(typeof(Klei.AI.AmountInstance),"AmmountInstanceBatchUpdateDispatcher");
 foreach(var f in new[]{AccessTools.Method(dispatcher,"RunItem"),AccessTools.Method(typeof(Growing),"TimeUntilNextHarvest"),AccessTools.Method(typeof(MaturityDisplayer),"GetTooltipDescription")})
  if(!PatchProcessor.GetOriginalInstructions(f).Any(i=>i.Calls(deltaMethod)))throw new Exception("Maturity consumer changed: "+f);
 var init=PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(Growing.States),"InitializeStates"));
 foreach(string state in new[]{"wild","planted"})
  if(!init.Any(i=>i.operand is FieldInfo field&&field.Name==state))throw new Exception("plant state missing");
 Console.WriteLine("Growing state, wild and domestic paths, worker delta and time display verified");
 var nativeCrew=PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(AssignPilotAndCrewSideScreen),"OnChangeCrewButtonPressed"));
 if(!nativeCrew.Any(i=>i.Calls(AccessTools.Method(typeof(AssignmentGroupControllerSideScreen),"SetTarget")))||
    !nativeCrew.Any(i=>i.LoadsField(AccessTools.Field(typeof(AssignPilotAndCrewSideScreen),"changeCrewSideScreenPrefab")))||
    !nativeCrew.Any(i=>i.Calls(AccessTools.Method(typeof(CraftModuleInterface),"GetPassengerModule"))))throw new Exception("native crew editor");
 Console.WriteLine("Native crew prefab, passenger target and assignment panel verified");
 var arrival=AccessTools.DeclaredMethod(typeof(RocketClusterDestinationSelector),"OnClusterLocationChanged",new[]{typeof(object)});
 var path=PatchProcessor.GetOriginalInstructions(arrival);
 int forward=path.FindIndex(i=>i.operand is MethodInfo method&&method.Name=="TriggerEventOnCraftAndRocket");
 int moveRead=path.FindIndex(i=>i.LoadsField(AccessTools.Field(typeof(ClusterLocationChangedEvent),"newLocation")));
 var patchType=Assembly.LoadFrom("SpaceIndustry/SpaceIndustry.dll").GetType("SpaceIndustry.VoyageMorale");
 var info=patchType.GetCustomAttributes(typeof(HarmonyPatch),false).Cast<HarmonyPatch>().Single().info;
 if(info.declaringType!=arrival.DeclaringType||info.methodName!=arrival.Name||moveRead<0||forward<=moveRead||
    path[forward-1].opcode!=OpCodes.Ldnull||AccessTools.Method(typeof(MinionIdentity),"Sim1000ms")==null)
    throw new Exception("voyage must read movement before null destination notification");
 Console.WriteLine("Rocket selector: movement available before null forwarding, patch target verified");
 var timer=AccessTools.Field(typeof(Klei.AI.EffectInstance),"timeRemaining");
 var add=typeof(Klei.AI.Effects).GetMethods().Single(m=>m.Name=="Add"&&m.GetParameters().Length==3);
 if(!PatchProcessor.GetOriginalInstructions(add).Any(i=>i.StoresField(timer))||
  !PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(Klei.AI.Effects),"OnSerializing")).Any(i=>i.LoadsField(timer)))throw new Exception("duration");
 Console.WriteLine("Arrival, residence and native timer save hooks verified");
 var receiver=Assembly.LoadFrom("SpaceIndustry/SpaceIndustry.dll").GetType("SpaceIndustry.SolarReceiver");
 var tick=AccessTools.Method(receiver,"EnergySim200ms");
 var watts=AccessTools.PropertyGetter(typeof(Generator),"WattageRating");
 if(watts==null||tick.GetBaseDefinition().DeclaringType!=typeof(Generator)||
  PatchProcessor.GetOriginalInstructions(tick).Count(x=>x.Calls(AccessTools.Method(typeof(Generator),"GenerateJoules")))!=1)
  throw new Exception("solar generator integration");
 Console.WriteLine("Solar generator tick, energy call and wattage hook verified");
 var draw=AccessTools.Method(typeof(SubworldZoneRenderData),"OnActiveWorldChanged");
 var locals=draw.GetMethodBody().LocalVariables;
 if(locals[0].LocalType!=typeof(byte[])||locals[1].LocalType!=typeof(byte[]))throw new Exception("Unexpected texture buffers");
 var original=PatchProcessor.GetOriginalInstructions(draw);
 var background=Assembly.LoadFrom("SpaceIndustry/SpaceIndustry.dll").GetType("SpaceIndustry.StationBackground");
 var changes=((IEnumerable<CodeInstruction>)AccessTools.Method(background,"Transpiler").Invoke(null,new object[]{original})).ToList();
 int pos=changes.FindIndex(x=>x.Calls(AccessTools.Method(background,"Paint")));
 if(pos<3||changes.Count!=original.Count+4||!(changes[pos+1].operand is MethodInfo upload)||upload.Name!="LoadRawTextureData")throw new Exception("background hook");
 if(AccessTools.Field(typeof(OrbitalObject),"world").FieldType!=typeof(WorldContainer)||AccessTools.Method(typeof(OrbitalObject),"RenderEveryTick")==null)throw new Exception("orbital hook");
 Console.WriteLine("Background upload and orbital hook verified");
 var game=AccessTools.Method(typeof(ClusterManager),"UpdateWorldReverbSnapshot");
 var patch=Assembly.LoadFrom("SpaceIndustry/SpaceIndustry.dll").GetType("SpaceIndustry.StationReverb");
 var il=PatchProcessor.GetOriginalInstructions(game);
 var old=AccessTools.Field(typeof(PassengerRocketModule),"interiorReverbSnapshot");
 var read=AccessTools.Method(patch,"Snapshot");
 if(il.Count(x=>x.LoadsField(old))!=1 || read.ReturnType!=old.FieldType)throw new Exception("unexpected game build");
 var updated=((IEnumerable<CodeInstruction>)AccessTools.Method(patch,"Transpiler").Invoke(null,new object[]{il})).ToList();
 if(updated.Count(x=>x.Calls(read))!=1 || updated.Any(x=>x.LoadsField(old)) || updated.Count!=il.Count)throw new Exception("patch failed");
 Console.WriteLine("Runtime IL check passed: one reverb read replaced, stack type preserved");
 }}

