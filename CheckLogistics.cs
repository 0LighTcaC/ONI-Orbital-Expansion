using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Linq;
class CheckStation{
 static object Read(object o,string k)=>o.GetType().GetProperty(k).GetValue(o);
 static void Main(string[] args){try{Run(args);}catch(Exception e){while(e!=null){Console.WriteLine(e.GetType().FullName);try{Console.WriteLine(e.Message);}catch{}e=e.InnerException;}Environment.Exit(1);}} static void Run(string[] args){
 AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>{string f=Path.Combine(args[0],new AssemblyName(e.Name).Name+".dll");return File.Exists(f)?Assembly.LoadFrom(f):null;};
 var asm=Assembly.LoadFrom(Path.GetFullPath("SpaceIndustry/SpaceIndustry.dll"));
 var flags=BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Public;
 if(asm.GetType("SpaceIndustry.RevealStarMap")!=null||asm.GetType("SpaceIndustry.RevealFallback")!=null)throw new Exception("reveal");
 var beltAllowed=asm.GetType("SpaceIndustry.BeltAvailability").GetMethod("Allowed",flags);
 var set=beltAllowed.GetParameters()[1].ParameterType;
 string prefix="HarvestableSpacePOI_";
 var belts=new[]{"DLC2CeresField","DLC2CeresOreField","DLC4PrehistoricMixingField","DLC4PrehistoricOreField","DLC4ImpactorDebrisField1","DLC4ImpactorDebrisField2","DLC4ImpactorDebrisField3","DLC5AquaticMixingField","DLC5AquaticOreField"};
 for(int mask=0;mask<8;mask++){
  var active=Activator.CreateInstance(set);
  var pool=Activator.CreateInstance(set);
  var add=set.GetMethod("Add");
  int[] packs={2,4,5};
  for(int j=0;j<3;j++)if((mask&(1<<j))!=0)add.Invoke(active,new object[]{"DLC"+packs[j]+"_ID"});
  foreach(var belt in belts){
   string id=prefix+belt;
   if((bool)beltAllowed.Invoke(null,new[]{id,active,pool}))throw new Exception("missing catalog entry");
   add.Invoke(pool,new object[]{id});
   bool expected=(mask&(1<<Array.IndexOf(packs,belt[3]-'0')))!=0;
   if((bool)beltAllowed.Invoke(null,new[]{id,active,pool})!=expected)throw new Exception(id);
  }
  foreach(string id in new[]{prefix+"OilyAsteroidField",prefix+"DLCModCustom","OtherPOI"})
   if(!(bool)beltAllowed.Invoke(null,new[]{id,active,pool}))throw new Exception(id);
 }
 Console.WriteLine("8 DLC combinations, 9 belts, missing entries, custom IDs and no reveal passed");
 var method=asm.GetType("SpaceIndustry.StationTemplate").GetMethod("Prefix",flags);
 object[] input={"SpaceIndustry/interiors/station80x60",null};
 if((bool)method.Invoke(null,input))throw new Exception("Missing station override");
 var cells=((IEnumerable)Read(input[1],"cells")).Cast<object>().ToList();
 var walls=((IEnumerable)Read(input[1],"buildings")).Cast<object>().ToList();
 if(cells.Count!=5084||walls.Count!=128)throw new Exception();
 var seen=new System.Collections.Generic.HashSet<string>();
 foreach(var c in cells){
 int x=(int)Read(c,"location_x"),y=(int)Read(c,"location_y");
 bool wall=x>=-21&&x<=20&&y>=-11&&y<=10&&(x==-21||x==20||y==-11||y==10);
 if(x< -41||x>40||y< -31||y>30||!seen.Add(x+","+y)||Read(c,"element").ToString()!=(wall?"Steel":"Vacuum"))throw new Exception("bad cell");
 }
 if(!(bool)method.Invoke(null,new object[]{"expansion1::interiors/habitat_medium",null}))throw new Exception("changed vanilla");
 var choose=asm.GetType("SpaceIndustry.StationRegion").GetMethod("Choose",flags);
 var vec=choose.GetParameters()[0].ParameterType;
 var orig=Activator.CreateInstance(vec,32,32);
 foreach(var k in new[]{"SpaceIndustry/interiors/station80x60","expansion1::interiors/habitat_medium"}){
 var allocated=choose.Invoke(null,new object[]{orig,k});
 bool station=k.StartsWith("SpaceIndustry");
 if((int)vec.GetField("x").GetValue(allocated)!=(station?88:32)||(int)vec.GetField("y").GetValue(allocated)!=(station?68:32))throw new Exception("allocation");
 }
 Console.WriteLine("Allocation: station 88x68 and vanilla 32x32");
 var paint=asm.GetType("SpaceIndustry.StationBackground").GetMethod("CopyPixel",flags);
 foreach(byte index in new byte[]{14,255}){
  byte[] rgb={1,2,3,0,0,0,7,8,9},zoneIds={index,5,index,0,0,0,6,7,8};
  paint.Invoke(null,new object[]{rgb,zoneIds,0,3});
  if(!rgb.SequenceEqual(new byte[]{1,2,3,1,2,3,7,8,9})||!zoneIds.SequenceEqual(new byte[]{index,5,index,index,5,index,6,7,8}))throw new Exception("zone texture");
 }
 Console.WriteLine("Station RGB and index copies passed");
 var desk=asm.GetType("SpaceIndustry.CommandDesk");
 var progress=(Func<float,float,bool,float>)desk.GetMethod("Advance",flags).CreateDelegate(typeof(Func<float,float,bool,float>));
 if(progress(25,11,false)!=25||progress(25,11,true)!=36||progress(59,3,true)!=60)throw new Exception("power resume");
 if(!((float[])desk.GetField("Kg",flags).GetValue(null)).SequenceEqual(new float[]{8000,2000,1000,2000,1000}))throw new Exception("cost");
 if(asm.GetType("SpaceIndustry.CommandPlacement").GetMethod("TargetMethod",flags).Invoke(null,null)==null)throw new Exception("placement");
 Console.WriteLine("Console checks: cost, pause, progress limit and placement method passed");
 var farm=asm.GetType("SpaceIndustry.OrbitalFarming");
 var farmRate=(Func<float,bool,bool,float>)farm.GetMethod("Scale",flags).CreateDelegate(typeof(Func<float,bool,bool,float>));
 var farmSite=(Func<bool,int,int,int,bool>)farm.GetMethod("Eligible",flags).CreateDelegate(typeof(Func<bool,int,int,int,bool>));
 foreach(float rate in new[]{-1f,0f,.25f,.5f,1f,1.5f,2f,4f})
 foreach(bool growing in new[]{true,false})foreach(bool paused in new[]{true,false}){
  float result=farmRate(rate,growing,paused);
  if(result!=(growing&&!paused&&rate>0?rate*1.25f:rate))throw new Exception("orbital cultivation multiplier");
 }
 if(farmSite(false,0,30,30)||farmSite(false,96,30,30)||!farmSite(true,0,30,30)||
    farmSite(true,96,19,30)||!farmSite(true,112,19,30)||farmSite(true,4095,80,30))
    throw new Exception("station farm scope");
 Console.WriteLine("Farming: 32 rate cases and station, ship, legacy and expansion bounds passed");
 // Exercise the real postfix with detached amount instances, without starting Unity.
 var rateHook=asm.GetType("SpaceIndustry.MaturityRate").GetMethod("Postfix",flags);
 var amountType=rateHook.GetParameters()[0].ParameterType;
 var modField=amountType.BaseType.GetField("modifier",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
 var markerField=farm.GetField("maturity",flags);
 Func<Type,object> blank=t=>System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
 var maturity=blank(markerField.FieldType);
 markerField.SetValue(null,maturity);
 var tracked=farm.GetField("active",flags).GetValue(null);
 var plant=blank(amountType);var normal=blank(amountType);
 modField.SetValue(plant,maturity);modField.SetValue(normal,maturity);
 Func<object,float> sample=a=>{
  object[] args2={a,2f};rateHook.Invoke(null,args2);return (float)args2[1];
 };
 tracked.GetType().GetMethod("Add").Invoke(tracked,new object[]{plant,new object()});
 if(sample(plant)!=2.5f||sample(normal)!=2f||sample(plant)!=2.5f)throw new Exception("rate isolation");
 modField.SetValue(plant,blank(markerField.FieldType));
 if(sample(plant)!=2f)throw new Exception("other amount changed");
 modField.SetValue(plant,maturity);
 tracked.GetType().GetMethod("Remove").Invoke(tracked,new object[]{plant});
 if(sample(plant)!=2f)throw new Exception("growth bonus lingered");
 if(asm.GetType("SpaceIndustry.TrialDuration")!=null||farm.GetField("testing",flags)!=null)throw new Exception("test mode in release");
 Console.WriteLine("Actual maturity hook: independent 2x -> 2.5x, no stacking, unrelated amounts and exit passed");
 var star=asm.GetType("SpaceIndustry.Starlight");
 var arrival=(Func<bool,bool,bool,bool,bool>)star.GetMethod("Arrived",flags).CreateDelegate(typeof(Func<bool,bool,bool,bool,bool>));
 var residency=(Func<bool,bool,int>)star.GetMethod("Change",flags).CreateDelegate(typeof(Func<bool,bool,int>));
 for(int bits=0;bits<16;bits++)if(arrival((bits&1)!=0,(bits&2)!=0,(bits&4)!=0,(bits&8)!=0)!=(bits==7))throw new Exception("arrival");
 if(residency(true,false)!=1||residency(false,true)!=-1||residency(true,true)!=0||residency(false,false)!=0)throw new Exception("residency");
 Func<string,float> stat=k=>(float)star.GetField(k,flags).GetRawConstantValue();
 if(stat("Duration")!=1200||stat("HomeMorale")!=2||stat("VoyageMorale")!=3||Math.Abs(stat("StressRate")*600+5)>.0001)throw new Exception("morale");
 Console.WriteLine("Starlight: 16 arrival cases, 4 residence transitions and modifiers passed");
 var solar=asm.GetType("SpaceIndustry.SolarPlan");
 var slots=(Func<int,int>)solar.GetMethod("Slots",flags).CreateDelegate(typeof(Func<int,int>));
 var validOrder=(Func<int,int,int,bool>)solar.GetMethod("Valid",flags).CreateDelegate(typeof(Func<int,int,int,bool>));
 var energy=(Func<int,float,float>)solar.GetMethod("Energy",flags).CreateDelegate(typeof(Func<int,float,float>));
 var cost=(Func<int,int,int>)solar.GetMethod("Cost",flags).CreateDelegate(typeof(Func<int,int,int>));
 if(slots(0)!=8||slots(96)!=8||slots(4095)!=48||energy(4,1)!=240||energy(8,1)!=480||energy(48,1)!=2880)throw new Exception("solar output");
 if(!Enumerable.Range(0,6).Select(i=>cost(i,1)).SequenceEqual(new[]{100,50,200,0,0,50}))throw new Exception("solar recipe");
 if(Enumerable.Range(0,6).Sum(i=>cost(i,44))>(float)desk.GetField("StoreLimit",flags).GetRawConstantValue())throw new Exception("batch capacity");
 var materials=((IEnumerable)desk.GetField("Materials",flags).GetValue(null)).Cast<object>().Select(a=>a.ToString());
 if(!materials.SequenceEqual(new[]{"Steel","Polypropylene","Glass","Iron","RefinedCarbon","Copper"}))throw new Exception("material order");
 var rx=walls.Single(o=>(string)Read(o,"id")=="SISolarReceiver");
 if((int)Read(rx,"location_x")!=-7||(int)Read(rx,"location_y")!=-10)throw new Exception("receiver location");
 for(int num=4;num<=48;num++){
  if(Math.Abs(energy(num,.2f)*5-60*num)>.01)throw new Exception("joules");
  for(int limit=8;limit<=48;limit+=4)for(int amount=-1;amount<=49;amount++)
   if(validOrder(num,limit,amount)!=(amount>0&&num+amount<=limit))throw new Exception("batch limit");
 }
 Console.WriteLine("Solar checks: costs, storage, receiver, 45 generation levels, 25245 order cases passed");
 var stationType=asm.GetType("SpaceIndustry.StationPort");
 var adjacent=(Func<int,int,bool>)stationType.GetMethod("Adjacent",flags).CreateDelegate(typeof(Func<int,int,bool>));
 var inside=(Func<int,int,int,bool>)stationType.GetMethod("Inside",flags).CreateDelegate(typeof(Func<int,int,int,bool>));
 var shell=(Func<int,int,int,bool>)stationType.GetMethod("Shell",flags).CreateDelegate(typeof(Func<int,int,int,bool>));
 int start=(int)stationType.GetField("StartMask",flags).GetRawConstantValue();
 if(start!=96)throw new Exception("initial layout");
 var masks=new System.Collections.Generic.HashSet<int>{start};
 int moves=0;
 for(int mask=start;mask<4096;mask++){
  if(!masks.Contains(mask))continue;
  var blocks=Enumerable.Range(0,12).Where(k=>(mask&(1<<k))!=0).ToArray();
  if(slots(mask)!=4*blocks.Length)throw new Exception("solar slots");
  int area=0;
  for(int x=-1;x<=80;x++)for(int y=-1;y<=60;y++){
   bool cabin=inside(mask,x,y);
   if(cabin)area++;
   bool perimeter=!cabin&&(inside(mask,x-1,y)||inside(mask,x+1,y)||inside(mask,x,y-1)||inside(mask,x,y+1));
   if(perimeter&&!shell(mask,x,y)||cabin&&shell(mask,x,y))throw new Exception("shell gap");
   if(mask==start&&shell(mask,x,y)!=(x>=19&&x<=60&&y>=19&&y<=40&&(x==19||x==60||y==19||y==40)))throw new Exception("initial boundary");
  }
  if(area!=400*blocks.Length)throw new Exception("section area");
  for(int n=0;n<12;n++){
   bool legal=!blocks.Contains(n)&&blocks.Any(k=>Math.Abs(k%4-n%4)+Math.Abs(k/4-n/4)==1);
   if(legal!=adjacent(mask,n))throw new Exception("adjacency");
   if(!legal)continue;
   int afterMask=mask|(1<<n);masks.Add(afterMask);moves++;
   int left=n%4*20,bottom=(2-n/4)*20;
   for(int x=-1;x<=80;x++)for(int y=-1;y<=60;y++){
    if(!shell(afterMask,x,y)||shell(mask,x,y))continue;
    if(x<left-1||x>left+20||y<bottom-1||y>bottom+20||inside(mask,x,y))throw new Exception("invalid shell change");
   }
  }
 }
 if(!masks.Contains(4095))throw new Exception("cannot complete expansion");
 Console.WriteLine("Layout checks: "+masks.Count+" connected layouts, "+moves+" transitions");
 var range=asm.GetType("SpaceIndustry.StationPort").GetMethod("Range",flags);
 var type=range.GetParameters()[0].ParameterType;
 Func<int,int,object> pos=(r,q)=>Activator.CreateInstance(type,r,q);
 var doors=walls.Where(o=>(string)Read(o,"id")=="SICrewBerth").ToList();
 if(doors.Count!=2 || walls.Count(o=>(string)Read(o,"id")=="RocketWallTile")!=124 || walls.Count(o=>(string)Read(o,"id")=="SIStationCommand")!=1 || walls.Count(o=>(string)Read(o,"id")=="SISolarReceiver")!=1)throw new Exception("shell");
 var used=new System.Collections.Generic.HashSet<int>();
 foreach(var d in doors){
  int dx=(int)Read(d,"location_x"),dy=(int)Read(d,"location_y");
  if(dy!=-10 || dx< -20||dx+1>19||!used.Add(dx)||!used.Add(dx+1))throw new Exception("overlap");
 }
 var berth=asm.GetType("SpaceIndustry.Berth");
 var permits=berth.GetMethod("Passage",flags);
 var next=berth.GetMethod("NextMode",flags);
 var route=berth.GetMethod("Route",flags);
 var boarding=(Func<int,bool,int,int,int,int>)route.CreateDelegate(typeof(Func<int,bool,int,int,int,int>));
 var manifest=new[]{true,false,false};
 if(!manifest.Select(member=>boarding(1,member,10,10,12)).SequenceEqual(new[]{1,0,0})||
    !manifest.Select(member=>boarding(1,member,12,10,12)).SequenceEqual(new[]{0,2,2})||
    manifest.Any(member=>boarding(1,member,13,10,12)!=0))throw new Exception("crew rotation");
 Console.WriteLine("Rotation: one boarder, two residents, noncrew exit and other cabin unaffected");
 var allows=berth.GetMethod("Allows",flags);
 foreach(int pref in new[]{0,-1,91,92})foreach(int candidate in new[]{91,92})
  if((bool)allows.Invoke(null,new object[]{pref,candidate})!=(pref==0||candidate==pref))throw new Exception("pin");
 int mode=(int)next.Invoke(null,new object[]{2,true});
 if(mode!=2)throw new Exception("release");
 mode=(int)next.Invoke(null,new object[]{mode,false});
 var entryLink=(Func<int,bool>)berth.GetMethod("EntryLink",flags).CreateDelegate(typeof(Func<int,bool>));
 if(mode!=4||entryLink(2)||entryLink(4)||!entryLink(1)||!entryLink(3))throw new Exception("return path");
 foreach(bool member in new[]{true,false})foreach(bool entering in new[]{true,false}){
  if(permits.Invoke(null,new object[]{mode,member,entering}).ToString()!="Neither"||
     boarding(mode,member,entering?10:12,10,12)!=0)throw new Exception("station hold");
  if((int)next.Invoke(null,new object[]{mode,entering})!=4)throw new Exception("unexpected return to work");
 }
 Console.WriteLine("Disembark -> hold, no return path or forced moves, manual reopening passed");
 mode=3; // explicit free passage
 foreach(bool member in new[]{true,false})foreach(bool entry in new[]{true,false}){
  if(permits.Invoke(null,new object[]{mode,member,entry}).ToString()!="Both")throw new Exception("locked while working");
  if((int)route.Invoke(null,new object[]{mode,member,entry?10:12,10,12})!=0)throw new Exception("forced chore");
  if((int)next.Invoke(null,new object[]{mode,true})!=3)throw new Exception("return with supplies");
  if((permits.Invoke(null,new object[]{1,member,entry}).ToString()=="Both")!=(member==entry))throw new Exception("boarding");
 }
 Console.WriteLine("Berth selection, both access directions, work-mode re-entry and boarding permissions passed");
 var okShip=berth.GetMethod("Eligible",flags);
 var available=berth.GetMethod("Available",flags);
 var orders=berth.GetMethod("MoveOrder",flags);
 Func<int,bool,int[],bool> berthFree=(id,busy,held)=>(bool)available.Invoke(null,new object[]{id,busy,held});
 foreach(bool parked in new[]{false,true})for(int r=-3;r<=3;r++)for(int q=-3;q<=3;q++){
  bool eligible=(bool)okShip.Invoke(null,new object[]{parked,pos(0,0),pos(r,q)});
  if(eligible!=(parked && Math.Abs(r)+Math.Abs(q)+Math.Abs(r+q)==2))throw new Exception("berth orbit");
 }
 if(berthFree(91,true,new int[0])||berthFree(92,false,new[]{92})||!berthFree(92,false,new[]{91}))throw new Exception("double assigned");
 foreach(int cabin in new[]{12,13})foreach(int w in new[]{10,12,13,19})foreach(bool board in new[]{false,true}){
  int order=(int)orders.Invoke(null,new object[]{board,w,10,cabin});
  if(order!=(board?w==10?1:0:w==cabin?2:0))throw new Exception("orders");
 }
 Console.WriteLine("Berth checks: 2 doors, 98 orbit cases, reservations and 16 crew routing cases passed");
 int count=0;
 for(int i=-4;i<=4;i++)for(int j=-4;j<=4;j++)if((int)range.Invoke(null,new[]{pos(3,-2),pos(i+3,j-2)})==1)count++;
 if(count!=6)throw new Exception();
 var anchor=asm.GetType("SpaceIndustry.DockPlacement").GetMethod("TargetMethod",flags).Invoke(null,null) as MethodInfo;
 if(anchor==null || anchor.GetParameters().Length!=6)throw new Exception("placement target");
 var oni=anchor.DeclaringType.Assembly;
 var rot=oni.GetType("Rotatable").GetMethods(flags).Single(m=>m.Name=="GetRotatedCellOffset" && m.GetParameters().Length==2);
 var cell=rot.GetParameters()[0].ParameterType;
 var origin=Activator.CreateInstance(cell,0,-1);
 var coords=new System.Collections.Generic.HashSet<string>();
 for(int i=0;i<4;i++){
 var off=rot.Invoke(null,new object[]{origin,Enum.ToObject(rot.GetParameters()[1].ParameterType,i)});
 int x=(int)cell.GetField("x").GetValue(off),y=(int)cell.GetField("y").GetValue(off);
 if(Math.Abs(x)+Math.Abs(y)!=1 || !coords.Add(x+","+y))throw new Exception("rotation");}
 Console.WriteLine("Placement target resolved. Support offsets: "+string.Join(" / ",coords));
 var ep=asm.GetType("SpaceIndustry.DockEndpoint");
 var match=ep.GetMethod("Match",flags);var link=ep.GetMethod("InRange",flags);var budget=ep.GetMethod("Budget",flags);
 var ids=(string[])asm.GetType("SpaceIndustry.DockConfig").GetField("Ids",flags).GetValue(null);
 if(ids.Distinct().Count()!=6 || ids.Any(id=>asm.GetType("SpaceIndustry."+id+"Config")==null))throw new Exception("configs");
 var ui=asm.GetType("SpaceIndustry.DockScreen");
 if(ui.BaseType.Name!="SideScreenContent")throw new Exception("screen class");
 int pairs=0;
 for(int a=0;a<12;a++)for(int b=0;b<12;b++){
  int x=a<6?a/2:(a-6)%3,y=b<6?b/2:(b-6)%3;
  bool allowed=x==y && (a<6?a%2==0:a<9) && (b>=6||b%2==1);
  bool actual=(bool)match.Invoke(null,new object[]{a<6?a:a<9?-1:-2,x,b<6?b:b<9?-1:-2,y});
  if(actual!=allowed)throw new Exception("direction or phase");
  if(actual)pairs++;
 }
 for(int i=-5;i<=5;i++)for(int j=-5;j<=5;j++)foreach(bool stopped in new[]{true,false}){
  bool ok=(bool)link.Invoke(null,new object[]{stopped,pos(-4,8),pos(-4+i,8+j)});
  if(ok!=(stopped && Math.Abs(i)+Math.Abs(j)+Math.Abs(i+j)<=2))throw new Exception("orbit");
 }
 for(int phase=0;phase<3;phase++){
  float rate=new[]{20f,10f,1f}[phase], free=rate*1.25f, supply=rate*2;
  for(int source=0;source<3;source++){
   float q=(float)budget.Invoke(null,new object[]{phase,1f,free,supply});
   if(q>rate||q>free||q>supply||q<0)throw new Exception("overflow");
   free-=q;supply-=q;
  }
  if(free!=0||supply!=rate*.75f)throw new Exception("balance");
 }
 Console.WriteLine("Port checks: 6 configs, 144 pairs, "+pairs+" directional links, 242 range cases, 3 shared capacity tests");
 Console.WriteLine("DLL checks OK: 4960 vacuum, 124 shell, 1 console, 1 receiver, 6 docking cells, default habitat unchanged");
 }}













