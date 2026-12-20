using System;
using Config=HarvestablePOIConfigurator.HarvestablePOIInstanceConfiguration;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using ProcGenGame;
using TUNING;

namespace SpaceIndustry {
[HarmonyPatch(typeof(HarvestablePOIConfig),"GenerateConfigs")]
static class BeltMix {
 public const string Oil="HarvestableSpacePOI_OilyAsteroidField";
 static void Shift(Dictionary<SimHashes,float> weights,SimHashes from,SimHashes to,float fraction){
  if(!weights.TryGetValue(from,out float amount) || amount<=0)return;
  weights.TryGetValue(to,out float existing);
  float moved=amount*fraction;
  weights[from]=amount-moved;
  weights[to]=existing+moved;
 }
 static void Postfix(List<HarvestablePOIConfig.HarvestablePOIParams> __result){
  BeltAvailability.Capture(__result.Select(p=>p.id));
  foreach(var entry in __result){
   var w=entry.poiType.harvestableElements;
   if(entry.id==Oil){
    w.Clear();
    w[SimHashes.SolidCarbonDioxide]=1.1f;
    w[SimHashes.CrudeOil]=6.6f;
    w[SimHashes.SolidMethane]=2.3f;
   }
   if(entry.id=="HarvestableSpacePOI_OrganicMassField")
    Shift(w,SimHashes.Algae,SimHashes.SlimeMold,0.4f);
   Shift(w,SimHashes.Ice,SimHashes.Snow,0.3f);
  }
 }
}
static class MapDebug {
 public static string folder;
 static bool Enabled(string name)=>System.IO.File.Exists(System.IO.Path.Combine(folder,name+".enabled"));
 public static bool Zoom=>Enabled("ExtendedZoom");
}
[HarmonyPatch(typeof(ClusterMapScreen),"OnKeyDown")]
static class ZoomInput {
 static bool Prepare()=>MapDebug.Zoom;
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
  foreach(var op in codes){
   if(op.opcode==System.Reflection.Emit.OpCodes.Ldc_R4){
    float x=(float)op.operand;
    if(x==50f)op.operand=10f;
    if(x==150f)op.operand=250f;
    if(x==25f)op.operand=10f;
   }
   yield return op;
  }
 }
}
[HarmonyPatch(typeof(ClusterMapScreen),"CurrentZoomPercentage")]
static class ZoomRatio {
 static bool Prepare()=>MapDebug.Zoom;
 static void Postfix(ref float __result){
  __result=Mathf.Clamp01((__result*100f+40f)/240f);
 }
}
public class Mod : KMod.UserMod2 {
 public override void OnLoad(Harmony h) {
  if (!DlcManager.IsExpansion1Active()) return;
  MapDebug.folder=System.IO.Directory.Exists(path)?path:System.IO.Path.GetDirectoryName(path);
  BeltAvailability.Load();
  base.OnLoad(h);
  var order=(List<string>)AccessTools.Field(typeof(SelectModuleSideScreen),"moduleButtonSortOrder").GetValue(null);
  if(!order.Contains(StationKitConfig.ID))order.Insert(Math.Max(0,order.IndexOf("PioneerModule")),StationKitConfig.ID);
  if(!order.Contains(MetalCone.ID)) order.Insert(Math.Max(0,order.IndexOf("NoseconeHarvest")),MetalCone.ID);
  Debug.Log("[SpaceIndustry] 2.0.3 loaded zoom="+MapDebug.Zoom);
 }
}
// GenerateConfigs has already applied the game's DLC restrictions. Worldgen runs
// on a worker, so publish a fresh read-only snapshot instead of querying Steam there.
static class BeltAvailability {
 const string Prefix="HarvestableSpacePOI_";
 static volatile HashSet<string> catalog;
 static volatile HashSet<string> enabled;
 internal static void Load()=>enabled=new HashSet<string>(DlcManager.GetActiveDLCIds(),StringComparer.Ordinal);
 internal static void Capture(IEnumerable<string> ids)=>catalog=new HashSet<string>(ids,StringComparer.Ordinal);
 internal static bool Allowed(string id,HashSet<string> active,HashSet<string> available){
  if(id==null||!id.StartsWith(Prefix+"DLC",StringComparison.Ordinal))return true;
  string dlc;
  switch(id.Substring(Prefix.Length)){
   case "DLC2CeresField":case "DLC2CeresOreField":dlc=DlcManager.DLC2_ID;break;
   case "DLC4PrehistoricMixingField":case "DLC4PrehistoricOreField":
   case "DLC4ImpactorDebrisField1":case "DLC4ImpactorDebrisField2":case "DLC4ImpactorDebrisField3":dlc=DlcManager.DLC4_ID;break;
   case "DLC5AquaticMixingField":case "DLC5AquaticOreField":dlc=DlcManager.DLC5_ID;break;
   default:return true; // leave other mods' identifiers alone
  }
  return active!=null&&active.Contains(dlc)&&(available==null||available.Contains(id));
 }
 internal static bool Keep(string id)=>Allowed(id,enabled,catalog);
}
[HarmonyPatch(typeof(Cluster),"AssignClusterLocations")]
static class Map {
 static AxialI Twice(AxialI a)=>new AxialI(a.r*2,a.q*2);
 static int Radius(AxialI a)=>Math.Max(Math.Abs(a.r+a.q),Math.Max(Math.Abs(a.r),Math.Abs(a.q)));
 static void Postfix(Cluster __instance,bool __result) {
  var c=__instance;
  if(!__result || c.numRings<2 || c.poiPlacements==null) return;
  int rings=2*c.numRings-1;
  var points=c.poiPlacements.Where(p=>BeltAvailability.Keep(p.Value)).ToDictionary(x=>Twice(x.Key),x=>x.Value);
  var used=new HashSet<AxialI>(points.Keys);
  foreach(var w in c.worlds) used.Add(Twice(w.data.clusterLocation));
  int before=points.Count;
  var sources=points.Where(p=>p.Value!=null && p.Value.StartsWith("HarvestableSpacePOI_",StringComparison.Ordinal))
    .OrderBy(p=>p.Key.r).ThenBy(p=>p.Key.q).ToArray();
  int seed=rings;
  foreach(var p in sources)seed=unchecked(seed*397+p.Key.r*101+p.Key.q);
  var rng=new System.Random(seed);
  var cells=new List<AxialI>();
  for(int r=1-rings;r<rings;r++)for(int q=1-rings;q<rings;q++){
   var a=new AxialI(r,q);
   if(Radius(a)<rings && Radius(a)>=2 && !used.Contains(a))cells.Add(a);
  }
  var nearest=Enumerable.Repeat(int.MaxValue,cells.Count).ToArray();
  Action<AxialI> mark=p=>{
   for(int i=0;i<cells.Count;i++){
    var a=cells[i];
    nearest[i]=Math.Min(nearest[i],Radius(new AxialI(a.r-p.r,a.q-p.q)));
   }
  };
  foreach(var p in used)mark(p);
  var home=Twice(c.worlds[c.clusterLayout.startWorldIndex].data.clusterLocation);
  Func<AxialI,int> distance=a=>Radius(new AxialI(a.r-home.r,a.q-home.q));
  int nearOil=points.Count(p=>p.Value==BeltMix.Oil && distance(p.Key)<=5);
  const string gasGiant="HarvestableSpacePOI_GasGiantCloud";
  int nearGas=points.Count(p=>p.Value==gasGiant && distance(p.Key)<=5);
  // Reserve nearby oil and gas before general placement.
  while(nearOil<2 || nearGas<1){
   bool oil=nearOil<2;
   int pick=-1;
   double score=0;
   for(int i=0;i<cells.Count;i++){
    int d=distance(cells[i]);
    if(d<2 || d>5 || nearest[i]<1)continue;
    double value=Math.Min(4,nearest[i])+rng.NextDouble();
    if(value>score){score=value;pick=i;}
   }
   if(pick<0){Debug.LogWarning("[SpaceIndustry] No free nearby oil/gas slot");break;}
   points.Add(cells[pick],oil?BeltMix.Oil:gasGiant);
   mark(cells[pick]);
   if(oil)nearOil++;else nearGas++;
  }
  int target=points.Count+5*sources.Length;
  // Reserve the Spaced Out pool first. Each row gets one pass before repeats.
  string[][] tiers={
   new[]{"GildedAsteroidField","GlimmeringAsteroidField"},
   new[]{"OilyAsteroidField","GasGiantCloud","HeliumCloud","ChlorineCloud","RadioactiveGasCloud","RadioactiveAsteroidField"},
   new[]{"CarbonAsteroidField","MetallicAsteroidField","SatelliteField","RockyAsteroidField","OxidizedAsteroidField",
    "ForestyOreField","SwampyOreField","SandyOreField","OrganicMassField","InterstellarIceField","IceAsteroidField",
    "SaltyAsteroidField","FrozenOreField","OxygenRichAsteroidField","InterstellarOcean"}
  };
  int missing=0;
  for(int round=1;round<=tiers.Length;round++)
   for(int tier=round;tier<=tiers.Length;tier++)
    foreach(string name in tiers[tier-1]){
     string id="HarvestableSpacePOI_"+name;
     if(points.Values.Count(v=>v==id)>=round)continue;
     int pick=-1;
     double score=double.MinValue;
     for(int i=0;i<cells.Count;i++){
      int d=distance(cells[i]);
      if(nearest[i]<1 || d<2)continue;
      // Prefer distant rare belts and leave at least one empty hex where possible.
      double value=(nearest[i]>=2?10:0)+Math.Min(nearest[i],4)+rng.NextDouble()*1.5;
      if(tier<3 && d<(rings-1)*(tier==1?0.65:0.4))value-=5;
      if(value>score){score=value;pick=i;}
     }
     if(pick<0){missing++;Debug.LogWarning("[SpaceIndustry] No slot for "+id);continue;}
     points.Add(cells[pick],id);
     mark(cells[pick]);
    }
  Debug.Log("[SpaceIndustry] guarantee shortfall="+missing+" nearby oil="+nearOil+" nearby gas="+nearGas);

  // Five extra passes, spreading each type within its original radial neighborhood.
  for(int pass=0;pass<5;pass++)foreach(var p in sources.OrderBy(x=>rng.Next())){
   if(points.Count>=target)break;
   int best=-1;
   double score=0;
   for(int i=0;i<cells.Count;i++){
    if(nearest[i]<2 || Math.Abs(Radius(cells[i])-Radius(p.Key))>4)continue;
    double value=nearest[i]+rng.NextDouble()*1.4;
    if(value>score){score=value;best=i;}
   }
   if(best<0)continue;
   points.Add(cells[best],p.Value);
   mark(cells[best]);
  }
  foreach(var w in c.worlds)w.SetClusterLocation(Twice(w.data.clusterLocation));
  c.numRings=rings;c.poiPlacements=points;
  Debug.Log("[SpaceIndustry] rings="+rings+" extra belts="+(points.Count-before));
 }
}
[HarmonyPatch(typeof(Clustercraft),"get_Speed")]
static class Speed {static void Postfix(ref float __result)=>__result*=2f;}
[HarmonyPatch(typeof(RocketModulePerformance),"get_FuelKilogramPerDistance")]
static class Fuel {static void Postfix(ref float __result)=>__result*=0.5f;}
static class DistanceYield {
 public static float Factor(int d){
  if(d<=5)return 5f;
  if(d<=8)return 10f;
  if(d<=12)return 15f;
  if(d<=16)return 20f;
  if(d<=20)return 25f;
  return 30f;
 }
 public static int Distance(ClusterGridEntity poi){
  AxialI home=AxialI.ZERO;
  var cm=ClusterManager.Instance;
  if(cm!=null && cm.WorldContainers.Count>0 && cm.WorldContainers.Any(w=>w!=null && w.IsStartWorld))
   home=cm.GetStartWorld().GetComponent<AsteroidGridEntity>().Location;
  else if(SaveLoader.Instance!=null && SaveLoader.Instance.Cluster!=null){
   var c=SaveLoader.Instance.Cluster;
   home=c.worlds[c.clusterLayout.startWorldIndex].data.clusterLocation;
  }
  return Hex(poi.Location,home);
 }
 public static int Hex(AxialI a,AxialI home){
  int r=a.r-home.r,q=a.q-home.q;
  return Math.Max(Math.Abs(r+q),Math.Max(Math.Abs(r),Math.Abs(q)));
 }
}
[HarmonyPatch]
static class Capacity {
 sealed class Scale { public float value; }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Config,Scale> factors=new System.Runtime.CompilerServices.ConditionalWeakTable<Config,Scale>();
 static void Bind(Config config,ClusterGridEntity entity){
  if(config==null || entity==null)return;
  factors.GetValue(config,_=>new Scale()).value=DistanceYield.Factor(DistanceYield.Distance(entity));
 }
 [HarmonyPatch(typeof(HarvestablePOIConfigurator),"MakeConfiguration"),HarmonyPostfix]
 static void Created(HarvestablePOIConfigurator __instance,Config __result){
  Bind(__result,__instance.GetComponent<ClusterGridEntity>());
 }
 [HarmonyPatch(typeof(Config),"GetMaxCapacity"),HarmonyPostfix]
 static void Maximum(Config __instance,ref float __result){
  if(factors.TryGetValue(__instance,out var scale))__result*=scale.value;
 }
 [HarmonyPatch]
 static class Restore {
  static System.Reflection.MethodBase TargetMethod(){
   return AccessTools.Inner(typeof(HarvestablePOIStates),"<>c").GetMethods(AccessTools.all)
    .Single(m=>m.Name.StartsWith("<InitializeStates>") && m.ReturnType==typeof(void) &&
      m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType==typeof(HarvestablePOIStates.Instance) &&
      PatchProcessor.GetOriginalInstructions(m).Any(i=>i.operand is System.Reflection.MethodInfo f && f.Name=="MakeConfiguration"));
  }
  // Only replace the draw on the new-configuration branch. Existing saves skip it.
  static float InitialFill(float unused,float maximum){
   return UnityEngine.Random.Range(0.6f*maximum,maximum);
  }
  static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
   var range=AccessTools.Method(typeof(UnityEngine.Random),"Range",new[]{typeof(float),typeof(float)});
   foreach(var op in codes){
    if(op.Calls(range))op.operand=AccessTools.Method(typeof(Restore),"InitialFill");
    yield return op;
   }
  }
  static void Prefix(HarvestablePOIStates.Instance __0){
   Bind(__0.configuration,__0.GetComponent<ClusterGridEntity>());
  }
 }
}
[HarmonyPatch(typeof(ClusterGridOneTimeResourceSpawner.Instance),"SpawnResources")]
static class InitialStock {
 static float Adjust(float mass,Tag item,ClusterGridOneTimeResourceSpawner.Instance source){
  if(item==new Tag(DatabankHelper.ID) || ElementLoader.GetElement(item)==null)return mass;
  var entity=source.GetComponent<HarvestablePOIClusterGridEntity>();
  if(entity==null)return mass;
  int d=DistanceYield.Distance(entity);
  return mass*DistanceYield.Factor(d);
 }
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
  var data=typeof(ClusterGridOneTimeResourceSpawner.Data);
  var field=AccessTools.Field(data,"mass");
  var list=codes.ToList();
  for(int i=0;i<list.Count;i++){
   yield return list[i];
   if(list[i].LoadsField(field)){
    yield return new CodeInstruction(list[i-1].opcode,list[i-1].operand);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld,AccessTools.Field(data,"itemID"));
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(InitialStock),"Adjust"));
   }
  }
 }
}
[HarmonyPatch]
static class Scope {
 static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
  foreach(var type in new[]{typeof(ClusterTelescopeConfig),typeof(ClusterTelescopeEnclosedConfig)})
   yield return AccessTools.Method(type,"ConfigureBuildingTemplate");
 }
 static void Postfix(GameObject __0,System.Reflection.MethodBase __originalMethod){
  
  __0.AddOrGetDef<ClusterTelescope.Def>().analyzeClusterRadius*=2;
 }
}
[HarmonyPatch(typeof(Db),"Initialize")]
static class Research {
 static void Postfix(Db __instance){
  Starlight.Register(__instance);
  OrbitalFarming.Register(__instance);
  var ids=__instance.Techs.Get("SpaceProgram").unlockedItemIDs;
  if(!ids.Contains(ReceiverConfig.ID))ids.Add(ReceiverConfig.ID);
  if(!ids.Contains(CommandConfig.ID))ids.Add(CommandConfig.ID);
  if(!ids.Contains(BerthConfig.ID))ids.Add(BerthConfig.ID);
  foreach(var id in DockConfig.Ids)if(!ids.Contains(id))ids.Add(id);
  if(!ids.Contains(StationKitConfig.ID))ids.Add(StationKitConfig.ID);
  if(!ids.Contains(MetalCone.ID))ids.Add(MetalCone.ID);
 }
}
[HarmonyPatch(typeof(GeneratedBuildings),"LoadGeneratedBuildings")]
static class Text {
 static void Prefix(){
  DockConfig.Register();
  BerthConfig.Register();
  CommandConfig.Register();
  ReceiverConfig.Register();
  const string kit="STRINGS.BUILDINGS.PREFABS.SISTATIONKIT.";
  Strings.Add(kit+"NAME","空间站部署舱");
  Strings.Add(kit+"DESC","有些行星是自己造出来的。");
  Strings.Add(kit+"EFFECT","装填钢 20 吨、塑料 5 吨、玻璃 3 吨、铁 5 吨、精炼碳 2 吨。抵达空旷星格后部署一座 40×20 空间站。每舱仅可部署一次，空舱随船返回。");
  const string key="STRINGS.BUILDINGS.PREFABS.SIMETALCONE.";
  Strings.Add(key+"NAME","基础钻头前锥");
  Strings.Add(key+"DESC","钻头磨平了？再换一根就好。");
  Strings.Add(key+"EFFECT","消耗精炼金属开采太空矿带，产物存入对应货舱。采速30千克/秒。每千克普通精炼金属可采集20千克资源，钢可采集40千克。混装时优先消耗钢。");
 }
}
public class MetalCone : IBuildingConfig {
 public const string ID="SIMetalCone";
 readonly NoseconeHarvestConfig original=new NoseconeHarvestConfig();
 public override string[] GetRequiredDlcIds()=>original.GetRequiredDlcIds();
 public override BuildingDef CreateBuildingDef(){
  string art=Assets.TryGetAnim("si_auger_kanim",out var file) && file!=null?"si_auger_kanim":"rocket_nosecone_gathering_kanim";
  Debug.Log("[SpaceIndustry] Basic drill art: "+art);
  var b=BuildingTemplates.CreateBuildingDef(ID,5,4,art,1000,60f,new[]{400f},new[]{"RefinedMetal"},9999f,BuildLocationRule.Anywhere,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NOISY.TIER2,0.2f);
  BuildingTemplates.CreateRocketBuildingDef(b);
  b.AttachmentSlotTag=GameTags.Rocket;b.SceneLayer=(Grid.SceneLayer)19;b.ForegroundLayer=(Grid.SceneLayer)26;
  b.OverheatTemperature=2273.15f;b.Floodable=false;b.ObjectLayer=(ObjectLayer)1;
  b.RequiresPowerInput=false;b.attachablePosition=new CellOffset(0,0);
  b.CanMove=true;b.Cancellable=false;b.ShowInBuildMenu=false;
  return b;
 }
 public override void ConfigureBuildingTemplate(GameObject go,Tag tag){
  original.ConfigureBuildingTemplate(go,tag);
  go.AddOrGetDef<ResourceHarvestModule.Def>().harvestSpeed=30f;
  go.GetComponent<Storage>().capacityKg=DrillLoad.Maximum;
  var delivery=go.GetComponent<ManualDeliveryKG>();
  delivery.RequestedItemTag=GameTags.RefinedMetal;
  delivery.MinimumMass=1f;delivery.capacity=500f;delivery.refillMass=500f;
 }
 public override void DoPostConfigureComplete(GameObject go)=>original.DoPostConfigureComplete(go);
}
[HarmonyPatch(typeof(HarvestModuleSideScreen),"SimEveryTick")]
static class Label {
 static string MaterialName(string vanilla,Storage s)=>s!=null && s.gameObject.PrefabID()==MetalCone.ID ? "精炼金属":vanilla;
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes,System.Reflection.MethodBase __originalMethod){
  var storage=__originalMethod.GetMethodBody().LocalVariables.FirstOrDefault(v=>v.LocalType==typeof(Storage));
  foreach(var op in codes){
   yield return op;
   if(storage!=null && op.operand is System.Reflection.MethodInfo info && info.DeclaringType==typeof(Element) && info.Name=="get_name" && info.ReturnType==typeof(string)){
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldloc,storage.LocalIndex);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(Label),"MaterialName"));
   }
  }
 }
}
[HarmonyPatch]
static class CargoSizes {
 static readonly Dictionary<Type,float> sizes=new Dictionary<Type,float>{
  {typeof(SolidCargoBaySmallConfig),60000f},{typeof(SolidCargoBayClusterConfig),270000f},
  {typeof(LiquidCargoBaySmallConfig),45000f},{typeof(LiquidCargoBayClusterConfig),270000f},
  {typeof(GasCargoBaySmallConfig),18000f},{typeof(GasCargoBayClusterConfig),110000f}
 };
 static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
  foreach(var type in sizes.Keys)yield return AccessTools.Method(type,"DoPostConfigureComplete");
 }
 static void Prefix(object __instance,ref float ___CAPACITY){___CAPACITY=sizes[__instance.GetType()];}
}
// PrimaryElement clamps a single object's mass at 100 t. Keep separate piles.
// AddElement normally pours every delivery into the first matching element.
// Select another stack or request creation of a fresh one before the mass clamp.
[HarmonyPatch]
static class CargoElementPiles {
 static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
  foreach(var name in new[]{"AddOre","AddLiquid","AddGasChunk"})
   yield return AccessTools.Method(typeof(Storage),name);
 }
 static PrimaryElement Pick(PrimaryElement first,Storage store,float incoming){
  if(first==null || first.Mass+incoming<=90000f || store.capacityKg<=100000f || store.GetComponent<CargoBayCluster>()==null)return first;
  foreach(var item in store.items){
   if(item==null)continue;
   var e=item.GetComponent<PrimaryElement>();
   if(e!=null && e.ElementID==first.ElementID && e.Mass+incoming<=90000f)return e;
  }
  return null;
 }
 static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
  var find=AccessTools.Method(typeof(Storage),"FindPrimaryElement");
  foreach(var op in codes){
   yield return op;
   if(op.Calls(find)){
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_2);
    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(CargoElementPiles),"Pick"));
   }
  }
 }
}
[HarmonyPatch(typeof(Storage),"TryTransferPartialChunkByMerge")]
static class CargoTransfer {
 static bool Prefix(Storage __0,ref bool __result){
  if(__0==null || __0.capacityKg<=100000f || __0.GetComponent<CargoBayCluster>()==null)return true;
  __result=false;
  return false; // Storage.Transfer falls back to splitting and storing the piece.
 }
}
[HarmonyPatch(typeof(Pickupable),"TryAbsorb")]
static class CargoPiles {
 static bool Prefix(Pickupable __instance,Pickupable __0,ref bool __result){
  var storage=__instance.storage;
  if(storage==null || storage.capacityKg<=100000f || storage.GetComponent<CargoBayCluster>()==null || __0==null)return true;
  var a=__instance.GetComponent<PrimaryElement>();
  var b=__0.GetComponent<PrimaryElement>();
  if(a==null || b==null || a.Mass+b.Mass<=90000f)return true;
  __result=false;return false;
 }
}
[HarmonyPatch(typeof(StarmapHexCellInventory),"ExtractAndStoreItemMass")]
static class CargoBatch {
 static void Prefix(ref float __1,Storage __2){
  if(__1>90000f && __2!=null && __2.GetComponent<CargoBayCluster>()!=null)__1=90000f;
 }
}
[HarmonyPatch(typeof(NoseconeHarvestConfig),"ConfigureBuildingTemplate")]
static class DrillSetup {
 static void Postfix(GameObject __0){
  __0.AddOrGetDef<ResourceHarvestModule.Def>().harvestSpeed=75f;
  __0.GetComponent<Storage>().capacityKg=DrillLoad.Maximum;
  __0.AddOrGet<DrillLoad>();
 }
}
[KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
public sealed class DrillLoad:KMonoBehaviour,IUserControlledCapacity {
 public const float Maximum=1500f;
 [KSerialization.Serialize] float target=-1f;
 public float UserMaxCapacity {
  get=>target<0?(gameObject.PrefabID()==MetalCone.ID?500f:1000f):target;
  set{target=Mathf.Clamp(Mathf.Round(value),0f,Maximum);Apply();}
 }
 public float MinCapacity=>0f;
 public float MaxCapacity=>Maximum;
 public bool WholeValues=>true;
 public float AmountStored=>GetComponent<Storage>().MassStored();
 public LocString CapacityUnits=>GameUtil.GetCurrentMassUnit(false);
 public bool ControlEnabled()=>true;
 protected override void OnSpawn(){base.OnSpawn();Apply();}
 void Apply(){
  var d=GetComponent<ManualDeliveryKG>();
  if(d==null)return;
  d.AbortDelivery("Drill load changed");
  d.capacity=d.refillMass=UserMaxCapacity;
  d.MinimumMass=1f;
  d.UpdateDeliveryState();
 }
}
static class Drill {
 static Storage Get(ResourceHarvestModule.StatesInstance inst){
  var s=inst.GetComponent<Storage>();
  return s!=null && s.GetComponent<DrillLoad>()!=null?s:null;
 }
 static Tag Steel=>SimHashes.Steel.CreateTag();
 static Tag Diamond=>SimHashes.Diamond.CreateTag();
 static float Available(Storage s){
  if(s.gameObject.PrefabID()!=MetalCone.ID)return s.GetAmountAvailable(Diamond)*60f;
  // Steel already belongs to RefinedMetal, so only add its bonus here.
  return (s.GetAmountAvailable(GameTags.RefinedMetal)+s.GetAmountAvailable(Steel))*20f;
 }
 [HarmonyPatch(typeof(ResourceHarvestModule.StatesInstance),"HasAnyAmountOfDiamond")]
 static class Has {
  static bool Prefix(ResourceHarvestModule.StatesInstance __instance,ref bool __result){
   var s=Get(__instance);if(s==null)return true;
   __result=Available(s)>0;return false;
  }
 }
 [HarmonyPatch(typeof(ResourceHarvestModule.StatesInstance),"GetMaxExtractKGFromDiamondAvailable")]
 static class Limit {
  static bool Prefix(ResourceHarvestModule.StatesInstance __instance,ref float __result){
   var s=Get(__instance);if(s==null)return true;
   __result=Available(s);return false;
  }
 }
 [HarmonyPatch(typeof(ResourceHarvestModule.StatesInstance),"ConsumeDiamond")]
 static class Consume {
  static bool Prefix(ResourceHarvestModule.StatesInstance __instance,float __0){
   var s=Get(__instance);if(s==null)return true;
   float mined=__0/0.05f; // vanilla passes 5% of actual output
   if(s.gameObject.PrefabID()!=MetalCone.ID)s.ConsumeIgnoringDisease(Diamond,mined/60f);
   else{
    float steel=Math.Min(s.GetAmountAvailable(Steel),mined/40f);
    if(steel>0)s.ConsumeIgnoringDisease(Steel,steel);
    float rest=mined-steel*40f;
    if(rest>0)s.ConsumeIgnoringDisease(GameTags.RefinedMetal,rest/20f);
   }
   return false;
  }
 }
 // Scale every element by the fuel-limited tick budget, including the last partial tick.
 [HarmonyPatch(typeof(ResourceHarvestModule.StatesInstance),"HarvestFromPOI")]
 static class LastTick {
  static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes){
   var list=codes.ToList();
   int bound=list.FindIndex(i=>i.Calls(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance),"GetMaxExtractKGFromDiamondAvailable")));
   int speed=list.FindLastIndex(i=>i.LoadsField(AccessTools.Field(typeof(ResourceHarvestModule.Def),"harvestSpeed")));
   if(bound>=0 && speed>bound && list[speed+2].opcode==System.Reflection.Emit.OpCodes.Mul){
    int st=list.FindIndex(bound,i=>i.opcode==System.Reflection.Emit.OpCodes.Stloc_S || i.opcode==System.Reflection.Emit.OpCodes.Stloc);
    if(st>bound && st<speed){
     list.InsertRange(speed+3,new[]{
      new CodeInstruction(System.Reflection.Emit.OpCodes.Ldloc,list[st].operand),
      new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(Mathf),"Min",new[]{typeof(float),typeof(float)}))});
    }
   }
   return list;
  }
 }
}
}













