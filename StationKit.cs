using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using KSerialization;
using TUNING;
namespace SpaceIndustry {
[HarmonyPatch(typeof(TemplateCache),"GetTemplate")]
static class StationTemplate {
 public const string Key="SpaceIndustry/interiors/station80x60";
 public const int Width=80, Height=60;
 static bool Prefix(string __0,ref TemplateContainer __result){
  if(__0!=Key)return true;
  var t=new TemplateContainer{name=Key,info=new Info{size=new Vector2f(Width+2,Height+2),area=(Width+2)*(Height+2)},
   cells=new List<TemplateClasses.Cell>(),buildings=new List<TemplateClasses.Prefab>(),
   otherEntities=new List<TemplateClasses.Prefab>(),pickupables=new List<TemplateClasses.Prefab>(),
   elementalOres=new List<TemplateClasses.Prefab>(),backwallEntities=new List<TemplateClasses.Prefab>()};
  const int left=-21,right=20,lo=-11,hi=10;
  for(int y=-31;y<=30;y++)for(int x=-41;x<=40;x++){
   bool wall=x>=left&&x<=right&&y>=lo&&y<=hi&&(x==left||x==right||y==lo||y==hi);
   t.cells.Add(new TemplateClasses.Cell{location_x=x,location_y=y,element=wall?SimHashes.Steel:SimHashes.Vacuum,
    mass=wall?100f:0f,temperature=wall?293.15f:0f});
   if(wall)t.buildings.Add(new TemplateClasses.Prefab{id="RocketWallTile",location_x=x,location_y=y,
    element=SimHashes.Steel,temperature=293.15f,type=TemplateClasses.Prefab.Type.Building});
  }
  foreach(int x in new[]{-4,3})t.buildings.Add(new TemplateClasses.Prefab{id=BerthConfig.ID,location_x=x,location_y=lo+1,
    element=SimHashes.Steel,temperature=293.15f,type=TemplateClasses.Prefab.Type.Building});
  t.buildings.Add(new TemplateClasses.Prefab{id=CommandConfig.ID,location_x=-1,location_y=lo+1,
    element=SimHashes.Steel,temperature=293.15f,type=TemplateClasses.Prefab.Type.Building});
  t.buildings.Add(new TemplateClasses.Prefab{id=ReceiverConfig.ID,location_x=-7,location_y=lo+1,
    element=SimHashes.Steel,temperature=293.15f,type=TemplateClasses.Prefab.Type.Building});
  __result=t;return false;
 }
}
[HarmonyPatch(typeof(ClusterManager),"CreateRocketInteriorWorld")]
static class StationRegion {
 static Vector2I Choose(Vector2I vanilla,string key)=>key==StationTemplate.Key?new Vector2I(StationTemplate.Width+8,StationTemplate.Height+8):vanilla;
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
  var size=AccessTools.Field(typeof(ROCKETRY),"ROCKET_INTERIOR_SIZE");
  foreach(var op in codes){
   yield return op;
   if(op.LoadsField(size)){
    yield return new CodeInstruction(OpCodes.Ldarg_2);
    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(StationRegion),"Choose"));
   }
  }
 }
}
[HarmonyPatch(typeof(Clustercraft),"get_AnimConfigs")]
static class OrbitRing {
 static void Postfix(Clustercraft __instance,List<ClusterGridEntity.AnimConfig> __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return;
  if(Assets.TryGetAnim("si_orbital_kanim",out var art) && art!=null && __result.Count>0){
   var body=__result[0];
   body.animFile=art;body.initialAnim="idle_loop";
   __result[0]=body;
  }
   __result.Add(new ClusterGridEntity.AnimConfig{animFile=Assets.GetAnim("orbit_kanim"),initialAnim="orbit"});
 }
}
public class StationKitConfig:IBuildingConfig {
 public const string ID="SIStationKit";
 readonly SolidCargoBaySmallConfig shell=new SolidCargoBaySmallConfig();
 public override string[] GetRequiredDlcIds()=>shell.GetRequiredDlcIds();
 public override BuildingDef CreateBuildingDef(){
  var b=BuildingTemplates.CreateBuildingDef(ID,3,3,"rocket_storage_solid_small_kanim",1000,60f,new[]{800f},new[]{"Steel"},9999f,BuildLocationRule.Anywhere,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NOISY.TIER2,0.2f);
  BuildingTemplates.CreateRocketBuildingDef(b);
  b.SceneLayer=(Grid.SceneLayer)19;b.Invincible=true;b.OverheatTemperature=2273.15f;
  b.AttachmentSlotTag=GameTags.Rocket;b.Floodable=false;b.ObjectLayer=(ObjectLayer)1;
  b.RequiresPowerInput=false;b.attachablePosition=new CellOffset(0,0);b.CanMove=true;b.Cancellable=false;b.ShowInBuildMenu=false;
  return b;
 }
 public override void ConfigureBuildingTemplate(GameObject go,Tag tag){
  shell.ConfigureBuildingTemplate(go,tag);
  var store=go.AddOrGet<Storage>();
  store.capacityKg=35000f;store.showInUI=true;
  store.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
  store.storageFilters=Kit.Materials.Select(x=>x.CreateTag()).ToList();
  for(int i=0;i<Kit.Materials.Length;i++){
   var d=go.AddComponent<ManualDeliveryKG>();
   d.SetStorage(store);d.RequestedItemTag=Kit.Materials[i].CreateTag();
   d.capacity=d.refillMass=Kit.Kg[i];d.MinimumMass=1f;
   d.choreTypeIDHash=Db.Get().ChoreTypes.MachineFetch.IdHash;
  }
  go.AddOrGet<Kit>();
 }
 public override void DoPostConfigureComplete(GameObject go){
  BuildingTemplates.ExtendBuildingToRocketModuleCluster(go,null,6,0f,0f);
 }
}
[SerializationConfig(MemberSerialization.OptIn)]
public sealed class Kit:KMonoBehaviour {
 internal static readonly SimHashes[] Materials={SimHashes.Steel,SimHashes.Polypropylene,SimHashes.Glass,SimHashes.Iron,SimHashes.RefinedCarbon};
 internal static readonly float[] Kg={20000f,5000f,3000f,5000f,2000f};
 [Serialize] public bool spent;
 public bool Ready(){
  if(spent)return false;
  var store=GetComponent<Storage>();
  for(int i=0;i<Kg.Length;i++)if(store.GetMassAvailable(Materials[i].CreateTag())<Kg[i])return false;
  return true;
 }
 void StopDelivery(){
  foreach(var d in GetComponents<ManualDeliveryKG>()){
   d.capacity=d.refillMass=0;d.Pause(true,"Station deployed");d.AbortDelivery("Station deployed");
  }
 }
 protected override void OnSpawn(){
  base.OnSpawn();if(spent)StopDelivery();
  Debug.Log("[SpaceIndustry] Station kit: spent="+spent+" mass="+GetComponent<Storage>().MassStored());
 }
 public void Consume(){
  spent=true;StopDelivery();
  for(int i=0;i<Kg.Length;i++)GetComponent<Storage>().ConsumeIgnoringDisease(Materials[i].CreateTag(),Kg[i]);
 }
}
}

namespace SpaceIndustry {
// Station interiors have no PassengerRocketModule. Keep the game's mixer transitions.
[HarmonyPatch(typeof(ClusterManager),"UpdateWorldReverbSnapshot")]
static class StationReverb {
 static FMODUnity.EventReference Snapshot(PassengerRocketModule cabin){
  return cabin!=null ? cabin.interiorReverbSnapshot : AudioMixerSnapshots.Get().MediumRocketInteriorReverbSnapshot;
 }
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
  var field=AccessTools.Field(typeof(PassengerRocketModule),"interiorReverbSnapshot");
  var read=AccessTools.Method(typeof(StationReverb),"Snapshot");
  foreach(var op in codes){
   if(op.LoadsField(field)){
    op.opcode=OpCodes.Call;
    op.operand=read;
   }
   yield return op;
  }
 }
}
}


namespace SpaceIndustry {
[HarmonyPatch(typeof(Clustercraft),"GetUISprite")]
static class StationIcon {
 static void Postfix(Clustercraft __instance,ref Sprite __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return;
  if(!Assets.TryGetAnim("si_orbital_kanim",out var file) || file==null)return;
  var icon=Def.GetUISpriteFromMultiObjectAnim(file,"ui",true,"ui");
  if(icon!=null)__result=icon;
 }
}
}
