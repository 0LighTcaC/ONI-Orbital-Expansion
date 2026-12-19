using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;
using TUNING;
namespace SpaceIndustry {
public class BerthConfig:IBuildingConfig {
 public const string ID="SICrewBerth";
 static bool registered;
 internal static void Register(){
  if(registered)return;registered=true;
  const string k="STRINGS.BUILDINGS.PREFABS.SICREWBERTH.";
  Strings.Add(k+"NAME","空间站对接舱门");
  Strings.Add(k+"DESC","航班可以同格停靠，乘客请认准自己的登船口。");
  Strings.Add(k+"EFFECT","在配置列表选择自动分配、停用或指定一艘相邻的载人火箭。停靠后可在泊位分配乘员，再选择登船、下船。首次对接保持关闭，真空中请先穿气压服。");
  ModUtil.AddBuildingToPlanScreen("Rocketry",ID,"fittings");
 }
 public override string[] GetRequiredDlcIds()=>DlcManager.EXPANSION1;
 public override BuildingDef CreateBuildingDef(){
  var b=BuildingTemplates.CreateBuildingDef(ID,2,3,"rocket_hatch_door_kanim",100,60f,new[]{400f,200f},new[]{"Steel","Polypropylene"},1600f,BuildLocationRule.OnFloor,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NONE,0.2f);
  b.DefaultAnimState="closed";b.RequiresPowerInput=false;b.Overheatable=false;b.Floodable=false;
  b.AudioCategory="Metal";b.AudioSize="large";
  return b;
 }
 public override void ConfigureBuildingTemplate(GameObject go,Tag tag){
  base.ConfigureBuildingTemplate(go,tag);
  go.GetComponent<KPrefabID>().AddTag(GameTags.RocketInteriorBuilding);
 }
 public override void DoPostConfigureComplete(GameObject go){
  go.AddOrGet<Operational>();
  go.AddOrGet<NavTeleporter>().offset=new CellOffset(0,0);
  go.AddOrGet<AccessControl>();go.AddOrGet<Berth>();
 }
}
[SerializationConfig(MemberSerialization.OptIn)]
public sealed class Berth:KMonoBehaviour,ISim200ms {
 static readonly List<Berth> all=new List<Berth>();
 static readonly System.Reflection.FieldInfo target=AccessTools.Field(typeof(NavTeleporter),"target");
 // 0 follows automatic allocation, -1 holds empty, positive pins a persistent craft ID.
 [Serialize] int preference;
 internal int Choice=>preference;
 internal static bool Allows(int pref,int candidate)=>pref==0 || pref==candidate;
 internal const int Hold=4;
 internal static int NextMode(int command,bool occupied)=>command==2 && !occupied?Hold:command;
 internal static bool EntryLink(int command)=>command==1||command==3;
 internal static AccessControl.Permission Passage(int command,bool board,bool entering){
  bool open=command==3 || (command==1 && entering==board) || (command==2 && !entering);
  return open?AccessControl.Permission.Both:AccessControl.Permission.Neither;
 }
 internal static int Route(int command,bool member,int world,int baseWorld,int shipWorld){
  if(command!=1 && command!=2)return 0;
  return MoveOrder(command==1 && member,world,baseWorld,shipWorld);
 }
 internal static int Key(Clustercraft c)=>Id(c);
 internal IEnumerable<Clustercraft> Options()=>Components.Clustercrafts.Items.Where(c=>c!=null && c!=station &&
   c.ModuleInterface!=null && c.ModuleInterface.GetPassengerModule()!=null).OrderBy(Id);
 bool Held(Clustercraft c)=>all.Any(b=>b!=null && b!=this && b.station==station && b.Enabled() &&
    (b.preference==Id(c) || b.bound && b.ship==c || !b.bound && b.reserved==Id(c)));
 internal string Status(Clustercraft c){
  if(!Enabled())return "泊位不可用";
  if(!CanDock(c))return "超距或航行中";
  if(Held(c))return "其他泊位已占用";
  return bound && ship==c?"已停靠":"可停靠";
 }
 internal bool Selectable(Clustercraft c)=>Enabled() && CanDock(c) && !Held(c);
 internal string StateText(){
  if(!Enabled())return "请在空间站内建造";
  if(!bound || ship==null)return preference<0?"停用":preference==0?"自动 · 等待火箭":"等待指定火箭";
  return ship.Name+" · "+(mode==Hold?"已下船 · 留站":mode==3?"自由搬运":mode==2?"下船中":mode==1?"登船中":"舱门关闭");
 }
 internal void Choose(int value){
  if(value>0 && !Options().Any(c=>Id(c)==value && Selectable(c)))return;
  if(bound && value!=0 && value!=reserved)Release();
  preference=value;
  if(!bound){reserved=-1;mode=0;}
  timer=0;Game.Instance.userMenu.Refresh(gameObject);
 }
 internal bool Holding=>mode==Hold;
 internal bool Connected=>bound && ship!=null && CanDock(ship);
 internal PassengerRocketModule CrewCabin=>Connected&&Enabled()&&cabin!=null&&inside!=null&&
  inside.ParentWorldId==home.id&&cabin.GetComponent<AssignmentGroupController>()!=null?cabin:null;
 internal string CrewShipName=>ship==null?"":ship.Name;
 internal void Work(){
  if(!Connected)return;
  if(cabin.PassengersRequested==PassengerRocketModule.RequestCrewState.Request)
   cabin.RequestCrewBoard(PassengerRocketModule.RequestCrewState.Release);
  mode=3;Orders();Game.Instance.userMenu.Refresh(gameObject);
 }
 [Serialize] int reserved=-1;
 [Serialize] int mode; // 0 closed, 1 board, 2 disembark once, 3 free passage, 4 hold at station
 Clustercraft ship,station;
 PassengerRocketModule cabin;
 WorldContainer home,inside;
 NavTeleporter gate,hatch,outside;
 bool bound,linked;
 float timer;
 readonly HashSet<int> ordered=new HashSet<int>();
 static int Id(Clustercraft c)=>c.GetComponent<KPrefabID>().InstanceID;
 static Berth Find(Clustercraft c)=>all.FirstOrDefault(b=>b!=null && b.bound && b.ship==c);
 protected override void OnSpawn(){
  base.OnSpawn();
  home=this.GetMyWorld();gate=GetComponent<NavTeleporter>();
  station=home==null?null:home.GetComponent<Clustercraft>();
  all.Add(this);
  Subscribe(493375141,_=>Menu(gameObject));
  timer=1f;
 }
 protected override void OnCleanUp(){
  if(!Game.IsQuitting() && Pathfinding.Instance!=null)Release();
  all.Remove(this);base.OnCleanUp();
 }
 bool Enabled()=>station!=null && station.GetComponent<StationPort>()?.deployed==true &&
  GetComponent<Operational>().IsOperational;
 internal static bool Eligible(bool parked,AxialI a,AxialI b)=>parked && StationPort.Range(a,b)==1;
 internal static bool Available(int id,bool occupied,IEnumerable<int> competingReservations)=>!occupied && !competingReservations.Contains(id);
 internal static int MoveOrder(bool board,int world,int baseWorld,int shipWorld){
  if(board && world==baseWorld)return 1;
  if(!board && world==shipWorld)return 2;
  return 0;
 }
 bool CanDock(Clustercraft c){
  if(c==null || c==station || c.GetComponent<StationPort>()?.deployed==true || c.ModuleInterface==null)return false;
  return Eligible(c.Status==Clustercraft.CraftStatus.InFlight && !c.IsFlightInProgress() && c.Location.Equals(c.Destination),
    station.Location,c.Location);
 }
 public void Sim200ms(float dt){
  if(bound && (!Enabled() || !CanDock(ship) || cabin==null || hatch==null || inside==null))Release();
  timer-=dt;if(timer>0)return;timer=1f;
  if(!Enabled())return;
  if(!bound){
   if(preference<0)return;
   foreach(var c in Components.Clustercrafts.Items.Where(c=>CanDock(c) && Allows(preference,Id(c))).OrderBy(c=>Id(c)==reserved?0:1).ThenBy(Id)){
    if(!Available(Id(c),Find(c)!=null,all.Where(b=>b!=null && b!=this && b.station==station && b.Enabled()).Select(b=>b.preference>0?b.preference:b.reserved)))continue;
    var module=c.ModuleInterface.GetPassengerModule();
    if(module==null)continue;
    var door=module.GetComponent<ClustercraftExteriorDoor>();
    var inner=door==null?null:door.GetInteriorDoor();
    if(inner==null)continue;
    var w=inner.GetMyWorld();
    var nav=inner.GetComponent<NavTeleporter>();
    if(w==null || nav==null || !Grid.IsValidCell(nav.GetCell()) || !Grid.IsValidCell(gate.GetCell()))continue;
    if(Id(c)!=reserved)mode=0;
    reserved=Id(c);ship=c;cabin=module;inside=w;hatch=nav;outside=module.GetComponent<NavTeleporter>();bound=true;
    if(inside.ParentWorldId!=home.id)inside.SetParentIdx(home.id);
    Debug.Log("[SpaceIndustry] Berth "+gate.GetCell()+" reserved for "+reserved);
    Game.Instance.userMenu.Refresh(gameObject);
    break;
   }
  }
  if(bound && mode!=0)Orders();
 }
 void Connect(){
  if(inside.ParentWorldId!=home.id)inside.SetParentIdx(home.id);
  // Each teleporter owns one directed edge. Keep the berth and crew editor
  // bound while removing the return path, even for ordinary errands.
  var entry=EntryLink(mode)?hatch:null;
  if(!ReferenceEquals(target.GetValue(gate),entry))gate.SetTarget(entry);
  if(!linked||!ReferenceEquals(target.GetValue(hatch),gate))hatch.SetTarget(gate);
  linked=true;
 }
 void Orders(){
  if(!bound || mode==0 || !Enabled() || !CanDock(ship) || hatch==null || inside==null)return;
  var group=cabin.GetComponent<AssignmentGroupController>();
  if(group==null || !Game.Instance.assignmentManager.assignment_groups.TryGetValue(group.AssignmentGroupID,out var roster))return;
  if(mode==2)mode=NextMode(mode,Components.LiveMinionIdentities.Items.Any(m=>m!=null && m.GetMyWorldId()==inside.id));
  Connect();
  var stationAccess=GetComponent<AccessControl>();
  var shipAccess=hatch.GetComponent<AccessControl>();
  foreach(var m in Components.LiveMinionIdentities.Items){
   if(m==null || m.assignableProxy==null)continue;
   var proxy=m.assignableProxy.Get();if(proxy==null)continue;
   bool board=mode==1 && roster.HasMember(proxy);
   var entry=Passage(mode,board,true);
   var exit=Passage(mode,board,false);
   if(stationAccess.GetSetPermission(proxy)!=entry)stationAccess.SetPermission(proxy,entry);
   if(shipAccess.GetSetPermission(proxy)!=exit)shipAccess.SetPermission(proxy,exit);
   int world=m.GetMyWorldId();
   var monitor=m.GetSMI<RocketPassengerMonitor.Instance>();if(monitor==null)continue;
   int id=m.GetComponent<KPrefabID>().InstanceID;
   int order=Route(mode,board,world,home.id,inside.id);
   if(order==1){
    monitor.SetMoveTarget(hatch.GetCell());ordered.Add(id);
   }else if(order==2){
    monitor.SetMoveTarget(gate.GetCell());ordered.Add(id);
   }else if(ordered.Remove(id)){
    monitor.ClearMoveTarget(hatch.GetCell());
    if(world==inside.id||mode==Hold)monitor.ClearMoveTarget(gate.GetCell());
   }
  }
 }
 void Release(){
  if(!bound)return;
  bound=false;
  if(linked){
   if(gate!=null)gate.SetTarget(null);
   if(hatch!=null && ReferenceEquals(target.GetValue(hatch),gate)){
    hatch.SetTarget(null);
    // Keep the vanilla exterior reference without making an in-flight link.
    if(outside!=null)target.SetValue(hatch,outside);
   }

   foreach(var m in Components.LiveMinionIdentities.Items){
    if(m==null || m.assignableProxy==null)continue;
    var proxy=m.assignableProxy.Get();
    if(proxy!=null && hatch!=null)hatch.GetComponent<AccessControl>().SetPermission(proxy,AccessControl.Permission.Both);
    if(!ordered.Contains(m.GetComponent<KPrefabID>().InstanceID))continue;
    var monitor=m.GetSMI<RocketPassengerMonitor.Instance>();if(monitor==null)continue;
    if(hatch!=null)monitor.ClearMoveTarget(hatch.GetCell());
    if(gate!=null && m.GetMyWorldId()==inside?.id)monitor.ClearMoveTarget(gate.GetCell());
   }
  }
  if(inside!=null && home!=null && inside.ParentWorldId==home.id)inside.SetParentIdx(inside.id);
  ordered.Clear();linked=false;mode=0;reserved=-1;ship=null;cabin=null;hatch=null;outside=null;inside=null;
 }
 static void Row(GameObject owner,string label,System.Action fn,string tip,bool enabled){
  Game.Instance.userMenu.AddButton(owner,new KIconButtonMenu.ButtonInfo("action_build",label,fn,(Action)292,null,null,null,tip,enabled),2f);
 }
 internal static void ShipMenu(Clustercraft c,GameObject owner){
  var b=Find(c);if(b!=null)b.Menu(owner);
  else if(c.ModuleInterface.GetPassengerModule()!=null && all.Any(x=>x!=null && x.Enabled() && x.CanDock(c)))
   Row(owner,"等待人员泊位",()=>{},"一个泊位可停靠一艘载人火箭。",false);
 }
 void Menu(GameObject owner){
  if(!bound || ship==null){
   Row(owner,Enabled()?"空闲泊位":"泊位不可用",()=>{},"请在空间站内建造，载人火箭需在相邻格停稳。",false);return;
  }
  var c=ship;
  void Set(int command){
   if(!bound || c!=ship || !CanDock(c))return;
   mode=command;
   cabin.RequestCrewBoard(command==1?PassengerRocketModule.RequestCrewState.Request:PassengerRocketModule.RequestCrewState.Release);
   Orders();Game.Instance.userMenu.Refresh(owner);
  }
  Row(owner,"自由搬运 · "+c.Name,()=>{if(ship==c)Work();Game.Instance.userMenu.Refresh(owner);},"开放双向寻路，允许复制人按建造和搬运任务往返。请先确认供氧。",true);
  Row(owner,"登船 · "+c.Name,()=>Set(1),"按火箭乘员名单登船，未分配人员下船。",true);
  Row(owner,"下船 · "+c.Name,()=>Set(2),"全员下船后留站。分配乘员后点击登船，或手动开启自由搬运。真空环境请先穿气压服！",true);
 }
 internal static void BeforeLand(Clustercraft c){Find(c)?.Release();}
 internal static void Depart(Clustercraft c){
  var b=Find(c);if(b!=null && !b.CanDock(c))b.Release();
 }
 internal static void Command(PassengerRocketModule m){
  var b=all.FirstOrDefault(x=>x!=null && x.bound && x.cabin==m);
  if(b==null)return;
  bool board=m.PassengersRequested==PassengerRocketModule.RequestCrewState.Request;
  if(!board&&b.mode==Hold)return;
  b.mode=board?1:2;
  b.Orders();
 }
}
[HarmonyPatch(typeof(PassengerRocketModule),"RequestCrewBoard")]
static class BerthCommand {
 static void Postfix(PassengerRocketModule __instance)=>Berth.Command(__instance);
}
[HarmonyPatch(typeof(Clustercraft),"SetCraftStatus")]
static class BerthLanding {
 static void Prefix(Clustercraft __instance,Clustercraft.CraftStatus __0){
  if(__0!=Clustercraft.CraftStatus.InFlight)Berth.BeforeLand(__instance);
 }
}
[HarmonyPatch(typeof(Clustercraft),"OnClusterDestinationChanged")]
static class BerthDeparture {
 static void Postfix(Clustercraft __instance)=>Berth.Depart(__instance);
}
}




