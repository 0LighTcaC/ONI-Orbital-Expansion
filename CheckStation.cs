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
 Console.WriteLine("DLL checks OK: 4960 vacuum, 124 shell, 1 console, 1 receiver, 6 docking cells, default habitat unchanged");
 }}





