using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using KSerialization;
using HarmonyLib;
using TUNING;
namespace SpaceIndustry {
public abstract class DockConfig:IBuildingConfig {
 internal static readonly string[] Ids={"SISolidIn","SISolidOut","SILiquidIn","SILiquidOut","SIGasIn","SIGasOut"};
 static readonly string[] Names={"固体","液体","气体"};
 static readonly string[] Art={"solid","liquid","gas"};
 static readonly ConduitType[] Types={ConduitType.Solid,ConduitType.Liquid,ConduitType.Gas};
 readonly int n;
 protected DockConfig(int index){n=index;}
 static bool registered;
 internal static void Register(){
  if(registered)return;
  registered=true;
  for(int i=0;i<Ids.Length;i++){
   string k="STRINGS.BUILDINGS.PREFABS."+Ids[i].ToUpperInvariant()+".";
   bool input=i%2==0;
   Strings.Add(k+"NAME","轨道"+Names[i/2]+(input?"传输入口":"传输出口"));
   Strings.Add(k+"DESC","可旋转，底座须贴靠实心墙面。同格或相邻星格内连接，航行或超距时暂停。");
   Strings.Add(k+"EFFECT",input?"从管线接收物资。在配置面板选择目标出口或舱室。":"将收到的物资排入管线。在入口或货舱的配置面板选择此编号。");
   ModUtil.AddBuildingToPlanScreen("Rocketry",Ids[i],"fittings");
  }
 }
 public override string[] GetRequiredDlcIds()=>DlcManager.EXPANSION1;
 public override BuildingDef CreateBuildingDef(){
  bool input=n%2==0;
  var anim="rocket_floor_plug_"+Art[n/2]+(input?"":"_out")+"_kanim";
  var b=BuildingTemplates.CreateBuildingDef(Ids[n],1,1,anim,30,3f,new[]{100f},MATERIALS.ALL_METALS,1600f,BuildLocationRule.OnFloor,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NONE,0.2f);
  b.PermittedRotations=PermittedRotations.R360;
  if(input){b.InputConduitType=Types[n/2];b.UtilityInputOffset=new CellOffset(0,0);}
  else{b.OutputConduitType=Types[n/2];b.UtilityOutputOffset=new CellOffset(0,0);}
  b.RequiresPowerInput=false;b.Overheatable=false;b.Entombable=false;b.Floodable=false;
  b.SceneLayer=(Grid.SceneLayer)19;b.ObjectLayer=(ObjectLayer)1;b.AudioCategory="Metal";b.AudioSize="small";
  b.LogicInputPorts=LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
  return b;
 }
 public override void DoPostConfigureComplete(GameObject go){
  go.AddOrGet<LogicOperationalController>();
  if(n%2==0)go.AddOrGetDef<ActiveController.Def>();
  else go.AddOrGetDef<PoweredActiveController.Def>();
  go.AddOrGet<UserNameable>();
  var st=go.AddOrGet<Storage>();st.showInUI=true;
  st.capacityKg=DockEndpoint.Rate(n/2);
  st.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
  if(n==0){
   var c=go.AddOrGet<SolidConduitConsumer>();c.capacityKG=20;c.alwaysConsume=false;
  }else if(n==1){
   var d=go.AddOrGet<SolidConduitDispenser>();d.elementFilter=null;d.alwaysDispense=false;
  }else if(n%2==0){
   var c=go.AddOrGet<ConduitConsumer>();c.conduitType=Types[n/2];c.alwaysConsume=false;
   c.ignoreMinMassCheck=true;c.forceAlwaysSatisfied=true;c.capacityKG=st.capacityKg;c.consumptionRate=st.capacityKg;
  }else{
   var d=go.AddOrGet<ConduitDispenser>();d.conduitType=Types[n/2];d.alwaysDispense=false;d.elementFilter=null;
  }
  go.AddOrGet<DockEndpoint>();
 }
}
public sealed class SISolidInConfig:DockConfig{public SISolidInConfig():base(0){}}
public sealed class SISolidOutConfig:DockConfig{public SISolidOutConfig():base(1){}}
public sealed class SILiquidInConfig:DockConfig{public SILiquidInConfig():base(2){}}
public sealed class SILiquidOutConfig:DockConfig{public SILiquidOutConfig():base(3){}}
public sealed class SIGasInConfig:DockConfig{public SIGasInConfig():base(4){}}
public sealed class SIGasOutConfig:DockConfig{public SIGasOutConfig():base(5){}}
[HarmonyPatch(typeof(Assets),"AddBuildingDef")]
static class DockBays {
 static void Prefix(BuildingDef __0){
  var go=__0.BuildingComplete;
  if(go==null || go.GetComponent<RocketModuleCluster>()==null)return;
  if(go.GetComponent<CargoBayCluster>()!=null || go.GetComponent<FuelTank>()!=null ||
    go.GetComponent<OxidizerTank>()!=null || go.GetComponent<DrillLoad>()!=null)go.AddOrGet<DockEndpoint>();
 }
}
[SerializationConfig(MemberSerialization.OptIn)]
public sealed class DockEndpoint:KMonoBehaviour,ISim200ms {
 [Serialize] int number;
 [Serialize] int target;
 static readonly Dictionary<int,DockEndpoint> ports=new Dictionary<int,DockEndpoint>();
 int kind=-1;
 float solidTime;
 Storage store;
 RocketModuleCluster module;
 CargoBayCluster bay;
 FuelTank fuel;
 OxidizerTank ox;
 DrillLoad drill;
 Operational op;
 bool Port=>kind>=0;
 internal bool Send=>Port?kind%2==0:bay!=null;
 internal bool Valid=>number>0 && store!=null;
 internal bool InputOnly=>Port && Send;
 internal int Number=>number;
 internal int Selected=>target;
 internal static float Rate(int phase)=>phase==0?20f:phase==1?10f:1f;
 Clustercraft Ship(){
  if(Port){var world=this.GetMyWorld();return world==null?null:world.GetComponent<Clustercraft>();}
  var c=module==null?null:module.CraftInterface;
  return c==null?null:c.GetComponent<Clustercraft>();
 }

 int Phase(){
  if(Port)return kind/2;
  if(bay!=null)return (int)bay.storageType;
  if(ox!=null)return ox.supportsMultipleOxidizers?0:1;
  if(drill!=null)return 0;
  if(fuel!=null){
   var engine=GetComponent<RocketEngineCluster>();
   if(engine==null)return 1;
   if(engine.fuelTag==SimHashes.Sucrose.CreateTag())return 0;
   if(engine.fuelTag==SimHashes.Steam.CreateTag()||engine.fuelTag==SimHashes.CarbonDioxide.CreateTag())return 2;
   return 1;
  }
  return -1;
 }
 protected override void OnSpawn(){
  base.OnSpawn();
  kind=Array.FindIndex(DockConfig.Ids,x=>gameObject.PrefabID()==x);
  module=GetComponent<RocketModuleCluster>();bay=GetComponent<CargoBayCluster>();
  fuel=GetComponent<FuelTank>();ox=GetComponent<OxidizerTank>();drill=GetComponent<DrillLoad>();
  op=GetComponent<Operational>();
  store=bay!=null?bay.storage:ox!=null?ox.storage:fuel!=null?fuel.Storage as Storage:GetComponent<Storage>();
  if(store==null || Phase()<0 || Phase()>2)return;
  if(number<=0)number=KPrefabID.GetUniqueID();
  ports[number]=this;
  if(!Send)target=0;
 }
 protected override void OnCleanUp(){
  if(ports.TryGetValue(number,out var p)&&p==this)ports.Remove(number);
  base.OnCleanUp();
 }
 DockEndpoint Target()=>ports.TryGetValue(target,out var p)?p:null;
 // -1 = bidirectional cargo hold; -2 = receiving tank or drill.
 int Role=>Port?kind:bay!=null?-1:-2;
 internal static bool Match(int sourceKind,int sourcePhase,int destKind,int destPhase){
  return (sourceKind==-1 || (sourceKind>=0 && sourceKind%2==0)) &&
    (destKind<0 || destKind%2==1) && sourcePhase==destPhase && sourcePhase>=0 && sourcePhase<=2;
 }
 internal static bool InRange(bool parked,AxialI a,AxialI b)=>parked && StationPort.Range(a,b)<=1;
 internal static float Budget(int phase,float dt,float free,float stock)=>Math.Max(0f,Math.Min(Math.Min(free,stock),Rate(phase)*dt));
 bool Candidate(DockEndpoint p)=>p!=null && p!=this && p.Valid && Match(Role,Phase(),p.Role,p.Phase());
 internal IEnumerable<DockEndpoint> Candidates()=>ports.Values.Where(Candidate).OrderBy(p=>p.number);
 bool Locate(out AxialI pos){
  pos=AxialI.ZERO;
  var ship=Ship();
  if(ship!=null){
   pos=ship.Location;
   if(ship.GetComponent<StationPort>()?.deployed==true)return true;
   return ship.Status==Clustercraft.CraftStatus.Grounded ||
     (ship.Status==Clustercraft.CraftStatus.InFlight && !ship.IsFlightInProgress() && pos.Equals(ship.Destination));
  }
  if(!Port)return false;
  var world=this.GetMyWorld();
  var entity=world==null?null:world.GetComponent<ClusterGridEntity>();
  if(entity==null)return false;
  pos=entity.Location;
  return true;
 }
 internal bool Linked(DockEndpoint p){
  return Candidate(p) && Locate(out var a) && p.Locate(out var b) && InRange(true,a,b);
 }
 internal void Assign(DockEndpoint p){
  if(p==null){target=0;return;}
  if(Linked(p))target=p.number;
 }
 internal string Code=>"SLG"[Phase()]+"-"+number.ToString("D3");
 internal string Label(){
  var ship=Ship();var sel=GetComponent<KSelectable>();
  var world=ship==null?this.GetMyWorld():null;
  var body=world==null?null:world.GetComponent<ClusterGridEntity>();
  string place=ship!=null?ship.Name:body!=null?body.Name:"未连接";
  return place+" · "+(sel==null?gameObject.name:sel.GetName());
 }
 internal string Summary(){
  if(!Send)return "接收端 · "+Code;
  if(target==0)return "未绑定";
  var p=Target();
  return p==null?"出口已移除":p.Code+(Linked(p)?" 已连接":" 已断开");
 }
 bool Enabled()=>!Port || op==null || op.IsOperational;
 float Free(){
  float cap=bay!=null?bay.UserMaxCapacity:fuel!=null?fuel.UserMaxCapacity:ox!=null?ox.UserMaxCapacity:drill!=null?drill.UserMaxCapacity:store.capacityKg;
  return Math.Min(store.RemainingCapacity(),cap-store.MassStored());
 }
 bool Accept(GameObject item){
  var tag=item.PrefabID();
  if(Port)return true;
  if(bay!=null){
   var filter=GetComponent<TreeFilterable>();
   return filter!=null && filter.GetTags().Any(x=>item.HasTag(x));
  }
  if(drill!=null)return gameObject.PrefabID()==MetalCone.ID?item.HasTag(GameTags.RefinedMetal):tag==SimHashes.Diamond.CreateTag();
  if(ox!=null){
   var filter=GetComponent<FlatTagFilterable>();
   return filter!=null?filter.selectedTags!=null && filter.selectedTags.Contains(tag):store.storageFilters!=null && store.storageFilters.Contains(tag);
  }
  if(fuel!=null){
   var engine=module.CraftInterface.GetEngine();
   return engine!=null && (engine.fuelTag==tag || item.HasTag(engine.fuelTag)) &&
    (!fuel.FuelType.IsValid || fuel.FuelType==tag || item.HasTag(fuel.FuelType));
  }
  return false;
 }
 float workTime;
 void Pulse(){
  if(!Port || op==null)return;
  workTime=Phase()==0?1.2f:0.4f;
  op.SetActive(true,false);
 }
 public void Sim200ms(float dt){
  if(Port && op!=null && workTime>0f){
   workTime=Math.Max(0f,workTime-dt);
   if(!op.IsOperational || workTime<=0f){workTime=0;op.SetActive(false,false);}
  }
  if(store==null || number<=0 || !Send)return;
  var dest=Target();
  if(target==0 || !Linked(dest) || !Enabled() || !dest.Enabled())return;
  int phase=Phase();
  if(phase==0){
   solidTime=Math.Min(1f,solidTime+dt);
   if(solidTime<0.9999f)return;
   dt=1f;
  }
  float amount=Budget(phase,dt,dest.Free(),store.MassStored());
  if(amount<0.0001f)return;
  for(int i=0;i<store.items.Count;i++){
   var item=store.items[i];if(item==null)continue;
   var pe=item.GetComponent<PrimaryElement>();
   if(pe==null || pe.Mass<=0 || pe.Element==null || item.GetComponent<Pickupable>()==null)continue;
   if(!(phase==0?pe.Element.IsSolid:phase==1?pe.Element.IsLiquid:pe.Element.IsGas) || !dest.Accept(item))continue;
   float kg=Math.Min(pe.Mass,amount);
   if(pe.MassPerUnit<=0)continue;
   float units=kg/pe.MassPerUnit;
   if(pe.MassPerUnit!=1f)units=Mathf.Floor(units);
   if(units<=0)continue;
   float moved=store.Transfer(dest.store,item.PrefabID(),units,false,true);
   if(moved>0){solidTime=0;Pulse();dest.Pulse();break;}
  }
 }
}
}



namespace SpaceIndustry {
// Reject unsupported blueprints too, before a build errand can be scheduled.
[HarmonyPatch]
static class DockPlacement {
 static System.Reflection.MethodBase TargetMethod()=>AccessTools.Method(typeof(BuildingDef),"IsValidPlaceLocation",
  new[]{typeof(GameObject),typeof(int),typeof(Orientation),typeof(bool),typeof(string).MakeByRefType(),typeof(bool)});
 static void Postfix(BuildingDef __instance,int __1,Orientation __2,ref string __4,ref bool __result){
  if(!__result || !DockConfig.Ids.Contains(__instance.PrefabID))return;
  if(BuildingDef.CheckFoundation(__1,__2,BuildLocationRule.OnFloor,1,1,default(Tag)))return;
  __result=false;
  __4="请旋转配件，使底座贴靠墙壁、地板或天花板。";
 }
}
}
