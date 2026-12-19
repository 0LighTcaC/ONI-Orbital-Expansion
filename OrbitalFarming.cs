using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Klei.AI;

namespace SpaceIndustry {
[HarmonyPatch(typeof(Growing.States),"InitializeStates")]
internal static class OrbitalFarming {
 internal const float Factor=1.25f;
 static Amount maturity;
 static StatusItem status;
 internal static StatusItem shelter;
 // Amounts are updated on worker threads. Only the plant state callbacks touch Unity.
 static readonly ConditionalWeakTable<AmountInstance,object> active=new ConditionalWeakTable<AmountInstance,object>();
 static readonly object marker=new object();
 internal static void Register(Db db){
  maturity=db.Amounts.Maturity;
  shelter=new StatusItem("SIOrbitalShelter","空间站环境调节",
   "这株植物在站内沿用原品种的生长条件，无需为变异额外调整辐射、光照或温度。\n\n水和养分仍按变异品种的实际需求供应。",
   "",StatusItem.IconType.Info,NotificationType.Neutral,false,default(HashedString),showWorldIcon:false);
  status=new StatusItem("SIOrbitalCultivation","轨道栽培 · 生长速度 +25%",
   "站内植物生长速度提高 25%，野生植物仍保留原有的生长惩罚。\n种子未发生变异时，还有一次 10% 的变异机会。",
   "",StatusItem.IconType.Info,NotificationType.Neutral,false,default(HashedString),showWorldIcon:false);
 }
 internal static bool Eligible(bool station,int mask,int x,int y){
  return station&&(mask==0||StationPort.Inside(mask,x,y));
 }
 internal static float Scale(float rate,bool growing,bool paused){
  return growing&&!paused&&rate>0f?rate*Factor:rate;
 }
 static void Postfix(Growing.States __instance){
  __instance.growing.Enter(smi=>Begin(smi.master));
  __instance.growing.Exit(smi=>End(smi.master));
 }
 internal static bool InStation(KMonoBehaviour plant){
  int cell=Grid.PosToCell(plant);
  if(!Grid.IsValidCell(cell))return false;
  var w=plant.GetMyWorld();
  if(w==null||!w.IsModuleInterior)return false;
  var station=w.GetComponent<StationPort>();
  if(station==null)return false;
  var pos=Grid.CellToXY(cell);
  return Eligible(station.deployed,station.sections,pos.x-w.WorldOffset.x-4,pos.y-w.WorldOffset.y-4);
 }
 static void Begin(Growing plant){
  if(!InStation(plant))return;
  var amount=plant.gameObject.GetAmounts().Get(maturity);
  if(amount==null||active.TryGetValue(amount,out _))return;
  active.Add(amount,marker);
  plant.GetComponent<KSelectable>()?.AddStatusItem(status);
 }
 static void End(Growing plant){
  if(plant==null||maturity==null)return;
  var amount=plant.gameObject.GetAmounts()?.Get(maturity);
  if(amount!=null&&active.Remove(amount))plant.GetComponent<KSelectable>()?.RemoveStatusItem(status);
 }
 internal static void Apply(AmountInstance amount,ref float rate){
  if(rate<=0f||!ReferenceEquals(amount.amount,maturity))return;
  rate=Scale(rate,active.TryGetValue(amount,out _),amount.paused);
 }
}

// Multiply the computed rate, never the shared definition or additive modifiers.
// The progress simulation and vanilla harvest countdown both read this getter.
[HarmonyPatch(typeof(AmountInstance),"GetDelta")]
internal static class MaturityRate {
 [HarmonyPriority(Priority.Last)]
 static void Postfix(AmountInstance __instance,ref float __result)=>OrbitalFarming.Apply(__instance,ref __result);
}
}

namespace SpaceIndustry {
[HarmonyPatch(typeof(SeedProducer),"RollForMutation")]
internal static class OrbitSeedRoll {
 internal static bool Retry(float sample)=>sample<.10f;
 [HarmonyPriority(Priority.Last)]
 static void Postfix(SeedProducer __instance,ref bool __result){
  if(__result||!OrbitalFarming.InStation(__instance))return;
  __result=Retry(UnityEngine.Random.value);
 }
}

// Change only the receiver of the functional call. The database object, the
// seed, and the original visual mutation stay untouched, even on exceptions.
[HarmonyPatch(typeof(PlantMutation),"ApplyTo")]
internal static class StationMutation {
 static readonly System.Reflection.MethodInfo clone=AccessTools.Method(typeof(object),"MemberwiseClone");
 static readonly System.Reflection.FieldInfo dark=AccessTools.Field(typeof(PlantMutation),"forcePrefersDarkness");
 internal static PlantMutation Filter(PlantMutation source,string radiation,string range,string light){
  var list=new List<AttributeModifier>();
  foreach(var mod in source.SelfModifiers){
   if(mod!=null&&((mod.AttributeId==radiation||mod.AttributeId==light)&&mod.Value>0f||
     mod.AttributeId==range&&mod.Value<0f))continue;
   list.Add(mod);
  }
  if(list.Count==source.SelfModifiers.Count&&!(bool)dark.GetValue(source))return source;
  var local=(PlantMutation)clone.Invoke(source,null);
  local.SelfModifiers=list;
  dark.SetValue(local,false);
  return local;
 }
 static PlantMutation ForPlant(PlantMutation source,MutantPlant plant){
  if(plant==null||!plant.HasTag(GameTags.Plant)||plant.IsOriginal||!OrbitalFarming.InStation(plant))return source;
  var a=Db.Get().PlantAttributes;
  return Filter(source,a.MinRadiationThreshold.Id,a.WiltTempRangeMod.Id,a.MinLightLux.Id);
 }
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
  var apply=AccessTools.Method(typeof(PlantMutation),"ApplyFunctionalTo");
  foreach(var op in code){
   if(op.Calls(apply)){
    // Stack: mutation, plant -> filtered mutation -> filtered mutation, plant.
    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(StationMutation),"ForPlant")).MoveLabelsFrom(op);
    yield return new CodeInstruction(OpCodes.Ldarg_1);
   }
   yield return op;
  }
 }
}
}

namespace SpaceIndustry {
[HarmonyPatch(typeof(Growing),"OnSpawn")]
static class OrbitalShelter {
 static void Postfix(Growing __instance){
  var mutant=__instance.GetComponent<MutantPlant>();
  if(mutant!=null&&!mutant.IsOriginal&&OrbitalFarming.InStation(__instance))
   __instance.GetComponent<KSelectable>()?.AddStatusItem(OrbitalFarming.shelter);
 }
}
}
