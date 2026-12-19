using HarmonyLib;
using Klei.AI;
namespace SpaceIndustry {
internal static class Starlight {
 internal const string HomeId="SIAmongStars", VoyageId="SIStarVoyage";
 internal const float HomeMorale=2f,VoyageMorale=3f,StressRate=-5f/600f,Duration=1200f;
 internal const string HomeText="太阳能帆缓缓转向恒星。几秒钟后，舷窗上映出了一排暖黄色的灯。\n\n曾经，我们在黑暗中仰望星空。如今，星空中也有了我们的灯火。";
 internal const string VoyageText="引擎的余振渐渐平息，导航屏上，两组坐标重合了。航迹在星图上收成一条细细的光弧，弧线的另一端，是出发时的那盏灯。\n\n宇宙依然辽阔，而我们已经比昨天走得更远。";
 internal static void Register(Db db){
  if(!db.effects.Exists(HomeId)){
   var home=new Effect(HomeId,"身处群星之间",HomeText,0f,true,false,false);
   home.SelfModifiers.Add(new AttributeModifier(db.Attributes.QualityOfLife.Id,HomeMorale,"身处群星之间"));
   home.SelfModifiers.Add(new AttributeModifier(db.Amounts.Stress.deltaAttribute.Id,StressRate,"身处群星之间"));
   db.effects.Add(home);
  }
  if(!db.effects.Exists(VoyageId)){
   var voyage=new Effect(VoyageId,"星海远航",VoyageText,Duration,true,true,false);
   voyage.SelfModifiers.Add(new AttributeModifier(db.Attributes.QualityOfLife.Id,VoyageMorale,"星海远航"));
   db.effects.Add(voyage);
  }
 }
 internal static int Change(bool aboard,bool has)=>aboard==has?0:aboard?1:-1;
 internal static bool Arrived(bool flying,bool moved,bool destination,bool station)=>flying&&moved&&destination&&!station;
}
// Recompute residency after load or transfer, without extending the timed travel effect.
[HarmonyPatch(typeof(MinionIdentity),"Sim1000ms")]
static class StationMorale {
 static void Postfix(MinionIdentity __instance){
  if(__instance==null)return;
  var world=__instance.GetMyWorld();
  bool aboard=world!=null&&world.IsModuleInterior&&world.GetComponent<StationPort>()?.deployed==true;
  var effects=__instance.GetComponent<Effects>();
  if(effects==null)return;
  int change=Starlight.Change(aboard,effects.HasEffect(Starlight.HomeId));
  if(change>0)effects.Add(Starlight.HomeId,false);
  if(change<0)effects.Remove(Starlight.HomeId);
 }
}
// RocketClusterDestinationSelector forwards a null payload to Clustercraft.
// Read the actual movement here, before landing or automatic route reversal.
[HarmonyPatch(typeof(RocketClusterDestinationSelector),"OnClusterLocationChanged")]
static class VoyageMorale {
 static void Prefix(RocketClusterDestinationSelector __instance,object __0){
  if(!(__0 is ClusterLocationChangedEvent move)||!(move.entity is Clustercraft ship)||
     ship==null||ship.gameObject!=__instance.gameObject)return;
  if(!Starlight.Arrived(ship.Status==Clustercraft.CraftStatus.InFlight,
   !move.oldLocation.Equals(move.newLocation),move.newLocation.Equals(__instance.GetDestination()),
   ship.GetComponent<StationPort>()?.deployed==true))return;
  var cabin=ship.ModuleInterface?.GetInteriorWorld();
  if(cabin==null)return;
  int count=0;
  foreach(var dupe in Components.LiveMinionIdentities.Items){
   if(dupe==null||dupe.GetMyWorldId()!=cabin.id)continue;
   var effects=dupe.GetComponent<Effects>();
   if(effects!=null&&effects.Add(Starlight.VoyageId,true)!=null)count++;
  }
  UnityEngine.Debug.Log("[SpaceIndustry] StarVoyage cabin="+cabin.id+" crew="+count+" duration="+Starlight.Duration);
 }
}
}
