using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;
using TUNING;
namespace SpaceIndustry {
public sealed class CommandConfig:IBuildingConfig {
 public const string ID="SIStationCommand";
 internal static void Register(){
  const string k="STRINGS.BUILDINGS.PREFABS.SISTATIONCOMMAND.";
  Strings.Add(k+"NAME","空间站控制台");
  Strings.Add(k+"DESC","把整个舰队放进一块小小的屏幕里。");
  Strings.Add(k+"EFFECT","管理火箭、太阳能帆和相邻舱段。太阳能帆备齐材料后无需电力即可部署。每站限一台。备齐 14 吨材料后自动施工 60 秒。断电暂停，取消或拆除会退回材料。");
  ModUtil.AddBuildingToPlanScreen("Rocketry",ID,"fittings");
 }
 public override string[] GetRequiredDlcIds()=>DlcManager.EXPANSION1;
 public override BuildingDef CreateBuildingDef(){
  var b=BuildingTemplates.CreateBuildingDef(ID,2,2,"rocket_control_station_kanim",100,60f,new[]{400f,100f},new[]{"Steel","Polypropylene"},1600f,BuildLocationRule.OnFloor,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NONE,.2f);
  b.DefaultAnimState="off";b.RequiresPowerInput=true;b.EnergyConsumptionWhenActive=480;
  b.SelfHeatKilowattsWhenActive=2;b.Overheatable=false;b.AudioCategory="Metal";b.AudioSize="large";
  return b;
 }
 public override void ConfigureBuildingTemplate(GameObject go,Tag tag){
  base.ConfigureBuildingTemplate(go,tag);
  go.GetComponent<KPrefabID>().AddTag(GameTags.RocketInteriorBuilding);
 }
 public override void DoPostConfigureComplete(GameObject go){
  go.AddOrGet<Operational>();
  var store=go.AddOrGet<Storage>();
  store.capacityKg=CommandDesk.StoreLimit;store.showInUI=true;
  store.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
  store.storageFilters=CommandDesk.Materials.Select(x=>x.CreateTag()).ToList();
  foreach(var tag in store.storageFilters){
   var d=go.AddComponent<ManualDeliveryKG>();
   d.SetStorage(store);d.RequestedItemTag=tag;d.capacity=d.refillMass=0;d.MinimumMass=1;
   d.operationalRequirement=Operational.State.None;
   d.choreTypeIDHash=Db.Get().ChoreTypes.MachineFetch.IdHash;
  }
  go.AddOrGet<CommandDesk>();
 }
}
[HarmonyPatch]
static class CommandPlacement {
 static System.Reflection.MethodBase TargetMethod()=>AccessTools.Method(typeof(BuildingDef),"IsValidPlaceLocation",
  new[]{typeof(GameObject),typeof(int),typeof(Orientation),typeof(bool),typeof(string).MakeByRefType(),typeof(bool)});
 static void Postfix(BuildingDef __instance,int __1,ref string __4,ref bool __result){
  string id=__instance.PrefabID;
  if(!__result||(id!=CommandConfig.ID&&id!=ReceiverConfig.ID))return;
  var w=ClusterManager.Instance.GetWorld(Grid.WorldIdx[__1]);
  var s=w?.GetComponent<StationPort>();
  if(s==null||!s.deployed){__result=false;__4="仅可在空间站内建造";return;}
  if(s.sections!=0){
   var pos=Grid.CellToXY(__1);
   int px=pos.x-w.WorldOffset.x-4,py=pos.y-w.WorldOffset.y-4;
   for(int i=0;i<2;i++)for(int j=0;j<2;j++)if(!StationPort.Inside(s.sections,px+i,py+j)){
    __result=false;__4="请放在已建成的舱室内";return;
   }
  }
  var o=w.WorldOffset;
  for(int y=0;y<w.WorldSize.y;y++)for(int x=0;x<w.WorldSize.x;x++){
   var go=Grid.Objects[Grid.XYToCell(o.x+x,o.y+y),(int)ObjectLayer.Building];
   if(go!=null&&go.GetComponent<Building>()?.Def.PrefabID==id){
    __4="每座空间站只能有一台"+(id==CommandConfig.ID?"控制台":"电力接收器")+"（含蓝图）";__result=false;return;
   }
  }
 }
}
public sealed partial class StationPort {
 internal const int StartMask=96;
 [Serialize] internal int sections;
 internal static bool Has(int mask,int n)=>n>=0&&n<12&&(mask&(1<<n))!=0;
 internal static bool Adjacent(int mask,int n)=>n>=0&&n<12&&!Has(mask,n)&&
  (n%4!=0&&Has(mask,n-1)||n%4!=3&&Has(mask,n+1)||Has(mask,n-4)||Has(mask,n+4));
 // Coordinates run left to right, bottom to top. A shell lies outside the union.
 internal static bool Inside(int mask,int x,int y)=>x>=0&&x<80&&y>=0&&y<60&&Has(mask,(2-y/20)*4+x/20);
 internal static bool Shell(int mask,int x,int y){
  if(Inside(mask,x,y))return false;
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(Inside(mask,x+i,y+j))return true;
  return false;
 }
 int Cell(int x,int y){
  var o=GetComponent<WorldContainer>().WorldOffset;
  return Grid.XYToCell(o.x+4+x,o.y+4+y);
 }
 internal void InitLayout(){sections=StartMask;RestoreLayout();ScheduleLayout();}
 void ScheduleLayout(){
  if(sections!=0)GameScheduler.Instance.Schedule("SI.RestoreZones",1f,_=>{if(this!=null)RestoreLayout();});
 }
 static GameObject Wall(int cell)=>Grid.Objects[cell,(int)ObjectLayer.FoundationTile];
 static bool Hull(GameObject g)=>g!=null&&g.GetComponent<Building>()?.Def.PrefabID=="RocketWallTile";
 void RestoreLayout(int added=-1){
  var w=GetComponent<WorldContainer>();
  if(w==null||w.WorldSize.x!=88||w.WorldSize.y!=68||sections==0)return;
  var o=w.WorldOffset;
  var zones=World.Instance.zoneRenderData.worldZoneTypes;
  int left=added<0?0:added%4*20,bottom=added<0?0:(2-added/4)*20;
  int right=added<0?80:left+20,top=added<0?60:bottom+20;
  for(int y=bottom-1;y<=top;y++)for(int x=left-1;x<=right;x++){
   int cell=Grid.XYToCell(o.x+4+x,o.y+4+y);
   bool inside=Inside(sections,x,y);
   var zone=inside||Shell(sections,x,y)?ProcGen.SubWorld.ZoneType.RocketInterior:ProcGen.SubWorld.ZoneType.Space;
   zones[cell]=zone;
   SimMessages.ModifyCellWorldZone(cell,(byte)zone);
   if(inside){
    var g=Wall(cell);
    if(Hull(g))g.GetComponent<Deconstructable>().SetAllowDeconstruction(true);
   }
  }
  if(ClusterManager.Instance.activeWorldId==w.id)World.Instance.zoneRenderData.OnActiveWorldChanged();
  if(added<0)for(int j=0;j<3;j++)for(int i=0;i<4;i++)GridVisibility.Reveal(o.x+14+20*i,o.y+14+20*j,18,17f);
 }
 IEnumerable<int> NewShell(int n){
  int mask=sections|(1<<n),left=n%4*20,bottom=(2-n/4)*20;
  for(int j=-1;j<=20;j++)for(int i=-1;i<=20;i++){
   if(i!=-1&&i!=20&&j!=-1&&j!=20)continue;
   int x=left+i,y=bottom+j;
   if(Shell(mask,x,y)&&!Shell(sections,x,y))yield return Cell(x,y);
  }
 }
 internal bool Clear(int n){
  if(!Adjacent(sections,n))return false;
  foreach(int c in NewShell(n)){
   if(Hull(Wall(c)))continue;
   if(Wall(c)!=null||Grid.Solid[c]||Grid.Objects[c,(int)ObjectLayer.Building]!=null||Grid.Objects[c,(int)ObjectLayer.Minion]!=null)return false;
  }
  return true;
 }
 internal bool Expand(int n){
  if(!Clear(n))return false;
  var def=Assets.GetBuildingDef("RocketWallTile");
  var steel=new List<Tag>{SimHashes.Steel.CreateTag()};
  foreach(int c in NewShell(n)){
   if(Hull(Wall(c)))continue;
   if(def.Build(c,Orientation.Neutral,null,steel,293.15f,false)==null)return false;
   Pathfinding.Instance.AddDirtyNavGridCell(c);
  }
  sections|=1<<n;
  RestoreLayout(n);
  Debug.Log("[SpaceIndustry] Expanded section "+(n+1)+" mask="+sections);
  return true;
 }
}
[SerializationConfig(MemberSerialization.OptIn)]
public sealed class CommandDesk:KMonoBehaviour,ISim1000ms {
 internal const float StoreLimit=17600;
 internal static readonly SimHashes[] Materials=Kit.Materials.Concat(new[]{SimHashes.Copper}).ToArray();
 internal static readonly float[] Kg={8000,2000,1000,2000,1000};
 [Serialize] internal int batch;
 internal float Need(int i)=>batch>0?SolarPlan.Cost(i,batch):i<Kg.Length?Kg[i]:0;
 internal void Order(int count){
  if(job>=0||batch>0||station==null||!SolarPlan.Valid(station.Sails,station.Limit,count))return;
  batch=count;Delivery(true);
 }
 void DeploySails(){
  if(!SolarPlan.Valid(station.Sails,station.Limit,batch)){Cancel();return;}
  if(!Ready())return;
  Delivery(false);
  for(int i=0;i<Materials.Length;i++)if(Need(i)>0)store.ConsumeIgnoringDisease(Materials[i].CreateTag(),Need(i));
  station.AddSails(batch);
  Cancel();
 }
 internal static readonly string[] Names={"钢","塑料","玻璃","铁","精炼碳","精炼铜"};
 [Serialize] internal int job=-1;
 [Serialize] internal float seconds;
 internal StationPort station;
 internal Storage store;
 Operational op;
 bool blocked;
 protected override void OnSpawn(){
  base.OnSpawn();
  station=this.GetMyWorld()?.GetComponent<StationPort>();
  op=GetComponent<Operational>();store=GetComponent<Storage>();
  Subscribe((int)GameHashes.DeconstructComplete,_=>Cancel());
  store.capacityKg=StoreLimit;
  Delivery(job>=0||batch>0);
 }
 void Delivery(bool on){
  foreach(var d in GetComponents<ManualDeliveryKG>()){
   int i=Array.FindIndex(Materials,m=>m.CreateTag()==d.RequestedItemTag);
   if(i<0)continue;
   d.capacity=d.refillMass=on?Need(i):0;
   d.Pause(!on||d.capacity<=0,"SI station order");
   if(on&&d.capacity>0)d.UpdateDeliveryState();
  }
 }
 internal float Stock(int i)=>store.GetMassAvailable(Materials[i].CreateTag());
 bool Ready(){
  for(int i=0;i<Materials.Length;i++)if(Need(i)>0&&Stock(i)<Need(i))return false;
  return true;
 }
 internal void Begin(int n){
  if(batch>0||job>=0||station==null||!station.Clear(n))return;
  job=n;seconds=0;blocked=false;Delivery(true);
 }
 internal void Cancel(){
  batch=0;job=-1;seconds=0;blocked=false;op.SetActive(false);Delivery(false);
  store.DropAll();
 }
 internal string Status=>job<0?"待命":blocked?"外墙位置被占用":!Ready()?"等待材料":!op.IsOperational?"暂停，请检查供电与运行状态":"自动施工";
 internal static float Advance(float elapsed,float dt,bool active)=>active?Math.Min(60,elapsed+dt):elapsed;
 public void Sim1000ms(float dt){
  if(station==null)return;
  if(batch>0){DeploySails();return;}
  if(job<0)return;
  bool run=Ready()&&op.IsOperational;
  if(run&&seconds>=59){blocked=!station.Clear(job);run=!blocked;}
  seconds=Advance(seconds,dt,run&&op.IsActive);
  op.SetActive(run);
  if(!run||seconds<60)return;
  if(!station.Expand(job)){op.SetActive(false);blocked=true;return;}
  Delivery(false);
  for(int i=0;i<5;i++)store.ConsumeIgnoringDisease(Materials[i].CreateTag(),Kg[i]);
  Cancel();
 }
}
}

namespace SpaceIndustry {
// Rocket worlds start with an independent landed-surface animation, even in deep space.
[HarmonyPatch(typeof(OrbitalObject),"RenderEveryTick")]
static class StationSurface {
 static bool Prefix(OrbitalObject __instance,WorldContainer ___world){
  if(__instance.orbitalDBId!="landed"||___world==null||___world.GetComponent<StationPort>()?.deployed!=true)return true;
  if(__instance.gameObject.activeSelf)__instance.gameObject.SetActive(false);
  return false;
 }
}
[HarmonyPatch(typeof(SubworldZoneRenderData),"OnActiveWorldChanged")]
static class StationBackground {
 // The stock polygon covers only the original cabin. Edit the two RGB24 buffers
 // immediately before the stock upload, leaving saved polygons and sim zones alone.
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
  bool inserted=false;
  foreach(var code in instructions){
   if(!inserted && code.operand is System.Reflection.MethodInfo m && m.DeclaringType==typeof(Texture2D)&&m.Name=="LoadRawTextureData"){
    inserted=true;
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldloc_0);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldloc_1);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(StationBackground),"Paint"));
   }
   yield return code;
  }
  if(!inserted)Debug.LogWarning("[SpaceIndustry] Missing zone texture upload");
 }
 internal static void CopyPixel(byte[] rgb,byte[] ids,int src,int dst){
  for(int i=0;i<3;i++){rgb[dst+i]=rgb[src+i];ids[dst+i]=ids[src+i];}
 }
 static void Paint(SubworldZoneRenderData data,byte[] rgb,byte[] ids){
  var manager=ClusterManager.Instance;
  if(manager==null)return;
  foreach(var w in manager.WorldContainers){
   if(w==null||w.WorldSize.x!=88||w.WorldSize.y!=68)continue;
   var station=w.GetComponent<StationPort>();
   if(station==null||!station.deployed||station.sections==0)continue;
   var o=w.WorldOffset;
   // The center always belongs to the initial pair. Vanilla also clears this
   // pixel to its inactive space value when another world is selected.
   int src=3*Grid.XYToCell(o.x+44,o.y+34);
   if(src<0||src+2>=ids.Length||src+2>=rgb.Length)continue;
   for(int y=0;y<60;y++)for(int x=0;x<80;x++){
    if(!StationPort.Inside(station.sections,x,y))continue;
    int dst=3*Grid.XYToCell(o.x+4+x,o.y+4+y);
    if(dst>=0&&dst+2<ids.Length&&dst+2<rgb.Length)CopyPixel(rgb,ids,src,dst);
   }
  }
 }
}
}
