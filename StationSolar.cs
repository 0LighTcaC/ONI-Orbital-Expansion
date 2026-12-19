using System;
using HarmonyLib;
using KSerialization;
using UnityEngine;
using TUNING;
namespace SpaceIndustry {
internal static class SolarPlan {
 internal const int Initial=4,Watts=60,Maximum=48;
 // Same order as CommandDesk.Materials. The two recipes share a single delivery queue.
 static readonly int[] unit={100,50,200,0,0,50};
 internal static int Cost(int index,int count)=>unit[index]*count;
 internal static int Slots(int sections){
  if(sections==0)return 8; // fixed-size legacy station
  int total=0;
  for(int i=0;i<12;i++)if((sections&(1<<i))!=0)total+=4;
  return total;
 }
 internal static bool Valid(int sails,int limit,int count)=>count>0&&sails>=Initial&&limit<=Maximum&&count<=limit-sails;
 internal static float Energy(int sails,float dt)=>sails*Watts*dt;
}
public sealed partial class StationPort {
 [Serialize] int installedSails;
 internal int Limit=>SolarPlan.Slots(sections);
 internal int Sails=>Math.Max(SolarPlan.Initial,installedSails);
 internal SolarReceiver receiver;
 internal void AddSails(int count){
  if(SolarPlan.Valid(Sails,Limit,count))installedSails=Sails+count;
 }
}
public sealed class ReceiverConfig:IBuildingConfig {
 public const string ID="SISolarReceiver";
 internal static void Register(){
  const string k="STRINGS.BUILDINGS.PREFABS.SISOLARRECEIVER.";
  Strings.Add(k+"NAME","空间站电力接收器");
  Strings.Add(k+"DESC","只要接上电线，远方的阳光就能点亮舱室。");
  Strings.Add(k+"EFFECT","将站外太阳能帆接入电网。每面持续发电 60 W，初始 4 面。每站限一台，拆除后保留太阳能帆。用空间站控制台部署更多帆。");
  ModUtil.AddBuildingToPlanScreen("Rocketry",ID,"fittings");
 }
 public override string[] GetRequiredDlcIds()=>DlcManager.EXPANSION1;
 public override BuildingDef CreateBuildingDef(){
  var b=BuildingTemplates.CreateBuildingDef(ID,2,2,"transformer_small_kanim",100,30f,new[]{200f,100f},new[]{"Steel","Copper"},1600f,BuildLocationRule.OnFloor,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NONE,.2f);
  b.RequiresPowerInput=false;b.RequiresPowerOutput=true;b.PowerOutputOffset=new CellOffset(1,0);
  b.GeneratorWattageRating=b.GeneratorBaseCapacity=SolarPlan.Maximum*SolarPlan.Watts;
  b.SelfHeatKilowattsWhenActive=b.ExhaustKilowattsWhenActive=0;
  b.Overheatable=false;b.ViewMode=OverlayModes.Power.ID;b.AudioCategory="Metal";b.AudioSize="small";
  return b;
 }
 public override void ConfigureBuildingTemplate(GameObject go,Tag tag){
  base.ConfigureBuildingTemplate(go,tag);
  go.GetComponent<KPrefabID>().AddTag(GameTags.RocketInteriorBuilding);
 }
 public override void DoPostConfigureComplete(GameObject go){
  go.AddOrGet<Operational>();
  go.AddOrGet<SolarReceiver>().powerDistributionOrder=9;
 }
}
public sealed class SolarReceiver:Generator {
 StationPort owner;
 internal int Output=>owner!=null&&owner.receiver==this?owner.Sails*SolarPlan.Watts:0;
 internal bool Feeding=>operational!=null&&operational.IsActive;
 protected override void OnSpawn(){
  owner=this.GetMyWorld()?.GetComponent<StationPort>();
  if(owner!=null&&owner.deployed&&owner.receiver==null)owner.receiver=this;
  base.OnSpawn();
 }
 protected override void OnCleanUp(){
  if(owner!=null&&owner.receiver==this)owner.receiver=null;
  base.OnCleanUp();
 }
 public override void EnergySim200ms(float dt){
  base.EnergySim200ms(dt);
  operational.SetFlag(wireConnectedFlag,CircuitID!=ushort.MaxValue);
  bool run=Output>0&&operational.IsOperational;
  operational.SetActive(run);
  if(run)GenerateJoules(SolarPlan.Energy(owner.Sails,dt),false);
 }
}
// The building definition is shared across all stations. Report the local rating only.
[HarmonyPatch(typeof(Generator),"get_WattageRating")]
static class SolarWattage {
 static void Postfix(Generator __instance,ref float __result){
  if(__instance is SolarReceiver r)__result=r.Output;
 }
}
}
