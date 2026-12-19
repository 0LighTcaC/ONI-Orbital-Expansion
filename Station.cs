using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using KSerialization;
namespace SpaceIndustry {
[HarmonyPatch(typeof(ClustercraftConfig),"CreatePrefab")]
static class StationPrefab {
 static void Postfix(GameObject __result){
  __result.AddOrGet<StationPort>();
  __result.GetComponent<SaveLoadRoot>().DeclareOptionalComponent<Storage>();
 }
}
[HarmonyPatch(typeof(RocketModuleCluster),"OnSpawn")]
static class ModuleMenu {
 static void Postfix(RocketModuleCluster __instance){
  if(__instance.GetComponent<PassengerRocketModule>()==null && __instance.GetComponent<CargoBayCluster>()==null && __instance.GetComponent<Kit>()==null)return;
  __instance.Subscribe(493375141,_=>{
   var c=__instance.CraftInterface;
   if(c!=null)c.GetComponent<StationPort>()?.Menu(__instance.gameObject);
  });
 }
}
[SerializationConfig(MemberSerialization.OptIn)]
public sealed partial class StationPort:KMonoBehaviour {
 [Serialize] public bool deployed;
 static readonly List<StationPort> stations=new List<StationPort>();
 bool building;
 protected override void OnCleanUp(){stations.Remove(this);base.OnCleanUp();}
 static readonly SimHashes[] supplies={SimHashes.Petroleum,SimHashes.LiquidHydrogen,SimHashes.Steam,SimHashes.Sucrose,SimHashes.LiquidOxygen,SimHashes.OxyRock,SimHashes.Fertilizer};
 Clustercraft Ship=>GetComponent<Clustercraft>();
 Storage Depot=>GetComponent<Storage>();
 bool Parked=>Ship.Status==Clustercraft.CraftStatus.InFlight && !Ship.IsFlightInProgress() && Ship.Location.Equals(Ship.Destination);
 protected override void OnSpawn(){
  base.OnSpawn();
  Subscribe(493375141,_=>Menu(gameObject));
  if(deployed){
   Setup();
   ScheduleLayout();
   var world=GetComponent<WorldContainer>();
   Debug.Log("[SpaceIndustry] Station spawned fromSave="+SaveLoader.Instance.loadedFromSave+" at "+Ship.Location+" world="+(world==null?"pending":world.id+" size="+world.WorldSize));
  }
 }
 void Setup(){
  if(!stations.Contains(this))stations.Add(this);
  GetComponent<RocketClusterDestinationSelector>().assignable=false;
  var store=gameObject.AddOrGet<Storage>();
  store.capacityKg=80000f;
  store.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
 }
 internal static int Range(AxialI a,AxialI b){
  int r=a.r-b.r,q=a.q-b.q;
  return Math.Max(Math.Abs(r+q),Math.Max(Math.Abs(r),Math.Abs(q)));
 }
 StationPort Nearby(){
  return stations.FirstOrDefault(s=>s!=null && s!=this && Range(s.Ship.Location,Ship.Location)==1);
 }
 bool FreeSite(){
  return !stations.Any(s=>s!=null && Range(s.Ship.Location,Ship.Location)<=2)
   && ClusterGrid.Instance.GetEntitiesOnCell(Ship.Location).All(e=>e==null || e==Ship || e is StarmapHexCellInventoryVisuals);
 }
 Kit LoadedKit(){
  foreach(var item in Ship.ModuleInterface.ClusterModules){
   var module=item.Get();
   if(module==null)continue;
   var kit=module.GetComponent<Kit>();
   if(kit!=null && kit.Ready())return kit;
  }
  return null;
 }
 public void Menu(GameObject owner){
  void Button(string label,System.Action action,string tip,bool enabled=true){
   Game.Instance.userMenu.AddButton(owner,new KIconButtonMenu.ButtonInfo("action_build",label,action,(Action)292,null,null,null,tip,enabled),1f);
  }
  if(deployed){
   Button("进入空间站",Enter,Inventory());
   return;
  }
  if(!Parked)return;
  Berth.ShipMenu(Ship,owner);
  var station=Nearby();
  if(station==null){
   if(Ship.ModuleInterface.ClusterModules.Any(r=>r.Get()!=null && r.Get().GetComponent<Kit>()!=null)){
    bool ready=LoadedKit()!=null;
    bool free=FreeSite();
    Button(!ready?"部署舱未装满或已使用":!free?"请移至空旷星格":"部署空间站（40×20）",()=>{Deploy();Game.Instance.userMenu.Refresh(owner);},"需装满独立部署舱，选择空格并与其他站相距至少 3 格。",ready && free);
   }
   if(stations.Any(p=>p!=null && p.Ship.Location.Equals(Ship.Location)))Button("查看空间站",()=>stations.First(p=>p!=null && p.Ship.Location.Equals(Ship.Location)).Enter(),"请到相邻一格进行补给。");
   return;
  }
  Button("查看空间站",station.Enter,station.Inventory());
  Button("货舱存入补给",()=>{Exchange(true);Game.Instance.userMenu.Refresh(owner);},"将货舱中的燃料和氧化剂存入相邻空间站，最多共 80 吨。");
  Button("从空间站加注",()=>{Exchange(false);Game.Instance.userMenu.Refresh(owner);},station.Inventory());
 }
 string Inventory(){
  if(Depot==null)return "正在部署";
  return "补给库存 "+Depot.MassStored().ToString("0.#")+" / 80000 kg\n"+string.Join("\n",supplies.Select(x=>ElementLoader.FindElementByHash(x).name+"  "+Depot.GetMassAvailable(x.CreateTag()).ToString("0.#")+" kg"));
 }
 void Enter(){
  var world=GetComponent<WorldContainer>();
  if(world!=null)ClusterManager.Instance.SetActiveWorld(world.id);
 }
 void Deploy(){
  if(deployed || building || !Parked || !FreeSite())return;
  var kit=LoadedKit();
  if(kit==null)return;
  building=true;
  try{

  var go=Util.KInstantiate(Assets.GetPrefab(ClustercraftConfig.ID),transform.GetPosition());
  var port=go.GetComponent<StationPort>();
  port.deployed=true;

  var station=port.Ship;
  go.SetActive(true);
  station.Init(Ship.Location,null);
  port.Setup();
  station.SetCraftStatus(Clustercraft.CraftStatus.InFlight);
  station.SetRocketName("轨道补给站 "+Ship.Location.r+","+Ship.Location.q);
  var world=ClusterManager.Instance.CreateRocketInteriorWorld(go,StationTemplate.Key,null);
  if(world==null){Debug.LogWarning("[SpaceIndustry] Station allocation failed; kit retained");stations.Remove(port);Util.KDestroyGameObject(go);return;}
  port.InitLayout();
  kit.Consume();
  Debug.Log("[SpaceIndustry] Deployed station world "+world.id+" region="+world.WorldSize+" cabin=40x20");
  }finally{building=false;}
 }
 static void Move(Storage from,Storage to,Tag tag,float limit){
  float kg=Math.Min(from.GetMassAvailable(tag),Math.Min(limit-to.MassStored(),to.RemainingCapacity()));
  if(kg>0.001f)from.Transfer(to,tag,kg,false,false);
 }
 void Exchange(bool deposit){
  if(deployed || !Parked)return;
  var station=Nearby();
  if(station==null || station.Depot==null)return;
  var depot=station.Depot;
  if(deposit){
   foreach(var bay in Ship.GetAllCargoBays())foreach(var id in supplies)Move(bay.storage,depot,id.CreateTag(),depot.capacityKg);
  }else{
   var engine=Ship.ModuleInterface.GetEngine();
   if(engine==null)return;
   foreach(var part in Ship.ModuleInterface.ClusterModules){
    var module=part.Get();
    if(module==null)continue;
    var tank=module.GetComponent<FuelTank>();
    if(tank!=null && tank.Storage!=null){
     foreach(var id in supplies){
      var tag=id.CreateTag();
      var prefab=Assets.GetPrefab(tag);
      if(prefab!=null && (tag==engine.fuelTag || prefab.HasTag(engine.fuelTag)) && (!tank.FuelType.IsValid || tag==tank.FuelType || prefab.HasTag(tank.FuelType)))
       Move(depot,(Storage)tank.Storage,tag,tank.UserMaxCapacity);
     }
    }
    var ox=module.GetComponent<OxidizerTank>();
    if(ox!=null && engine.requireOxidizer){
     var filter=module.GetComponent<FlatTagFilterable>();
     foreach(var id in new[]{SimHashes.LiquidOxygen,SimHashes.OxyRock,SimHashes.Fertilizer}){
      var tag=id.CreateTag();
      var prefab=Assets.GetPrefab(tag);
      if(prefab!=null && (filter!=null ? filter.selectedTags!=null && filter.selectedTags.Contains(tag) : ox.storage.storageFilters!=null && ox.storage.storageFilters.Contains(tag)))
       Move(depot,ox.storage,tag,ox.UserMaxCapacity);
     }
    }
   }
  }
 }
}
[HarmonyPatch(typeof(Clustercraft),"CanTravel")]
static class Anchor {
 static bool Prefix(Clustercraft __instance,ref bool __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return true;
  __result=false;return false;
 }
}
[HarmonyPatch(typeof(CraftModuleInterface),"GetInteriorWorld")]
static class StationWorld {
 static bool Prefix(CraftModuleInterface __instance,ref WorldContainer __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return true;
  __result=__instance.GetComponent<WorldContainer>();return false;
 }
}
}





namespace SpaceIndustry {
// A station occupies the fixed center. Visiting craft still use the game's spacing.
[HarmonyPatch(typeof(Clustercraft),"SpaceOutInSameHex")]
static class FixedStationCenter {
 static bool Prefix(Clustercraft __instance,ref bool __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return true;
  __result=false;
  return false;
 }
}
[HarmonyPatch(typeof(RocketSimpleInfoPanel),"Refresh")]
static class StationDetails {
 static bool Prefix(CollapsibleDetailContentPanel __0,GameObject __1){
  if(__1==null)return true;
  var port=__1.GetComponent<StationPort>();
  if(port==null || !port.deployed)return true;
  var pos=port.GetComponent<Clustercraft>().Location;
  var store=port.GetComponent<Storage>();
  __0.gameObject.SetActive(true);
  __0.SetLabel("SIStationPosition","轨道补给站  ("+pos.r+", "+pos.q+")","站体固定在星格中央。");
  __0.SetLabel("SIStationDock","对接范围：相邻六格","火箭停稳后可存入补给或加注。");
  if(store!=null)__0.SetLabel("SIStationStock","补给库存："+(store.MassStored()/1000f).ToString("0.##")+" / "+(store.capacityKg/1000f).ToString("0.##")+" 吨","选择相邻火箭进行补给。");
  __0.Commit();
  return false;
 }
}
// Non-flying stations have no module stack. Preserve the stock assertion for rockets.
[HarmonyPatch(typeof(Clustercraft),"get_TotalBurden")]
static class StationBurden {
 static bool Prefix(Clustercraft __instance,ref float __result){
  if(__instance.GetComponent<StationPort>()?.deployed!=true)return true;
  __result=0f;
  return false;
 }
}
}


