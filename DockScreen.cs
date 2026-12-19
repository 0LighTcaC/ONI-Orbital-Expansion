using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace SpaceIndustry {
[HarmonyPatch(typeof(DetailsScreen),"OnPrefabInit")]
static class RegisterDockScreen {
 static void Postfix(DetailsScreen __instance,List<DetailsScreen.SideScreenRef> ___sideScreens){
  if(___sideScreens.Any(s=>s.screenPrefab is DockScreen))return;
  var prefab=new GameObject("SIEndpointList",typeof(RectTransform));
  prefab.SetActive(false);
  prefab.transform.SetParent(__instance.transform,false);
  prefab.layer=__instance.gameObject.layer;
  var screen=prefab.AddComponent<DockScreen>();
  screen.fadeIn=false;
  screen.ContentContainer=prefab;
  ___sideScreens.Add(new DetailsScreen.SideScreenRef{name="SIEndpointList",tab=DetailsScreen.SidescreenTabTypes.Config,screenPrefab=screen});
 }
}
public sealed class DockScreen:SideScreenContent {
 CommandDesk desk;
 int page,pick=-1,quantity=1;
 bool ground;
 Clustercraft focus;
 DockEndpoint source;
 Berth berth;
 PassengerRocketModule editing;
 AssignmentGroupControllerSideScreen crewPanel;
 // Use the same secondary screen and assignment group as the native pilot panel.
 internal static KScreen CrewPrefab(DetailsScreen details){
  for(int i=0;i<details.SideScreensCount;i++){
   var pilot=details.GetSideScreen(i).screenPrefab as AssignPilotAndCrewSideScreen;
   if(pilot!=null&&pilot.changeCrewSideScreenPrefab!=null)return pilot.changeCrewSideScreenPrefab;
  }
  return null;
 }
 void CloseCrew(){
  var panel=crewPanel;
  crewPanel=null;editing=null;signature=null;
  if(panel!=null&&panel.gameObject.activeSelf&&DetailsScreen.Instance!=null)DetailsScreen.Instance.ClearSecondarySideScreen();
 }
 void ToggleCrew(Berth b,PassengerRocketModule cabin){
  if(b==null||b!=berth||cabin==null||b.CrewCabin!=cabin)return;
  if(crewPanel!=null){CloseCrew();Draw();return;}
  var details=DetailsScreen.Instance;
  var prefab=CrewPrefab(details);
  if(prefab==null){Debug.LogWarning("[SpaceIndustry] Native crew screen unavailable");return;}
  crewPanel=details.SetSecondarySideScreen(prefab,"分配乘员 · "+b.CrewShipName) as AssignmentGroupControllerSideScreen;
  if(crewPanel==null){details.ClearSecondarySideScreen();return;}
  editing=cabin;
  crewPanel.SetTarget(cabin.gameObject);
  signature=null;Draw();
 }
 RectTransform list;
 TextMeshProUGUI title;
 LayoutElement sizing;
 ScrollRect scroll;
 TMP_FontAsset font;
 string signature;
 float next;
 static readonly Color ink=new Color(.16f,.18f,.23f);
 static readonly Color pink=new Color(.92f,.81f,.87f);
 static readonly Color muted=new Color(.49f,.50f,.54f);
 public override string GetTitle()=>desk!=null?"空间站控制台":berth!=null?"泊位分配":"轨道物流";
 public override int GetSideScreenSortOrder()=>-15;
 public override bool IsValidForTarget(GameObject go)=>go!=null && (go.GetComponent<CommandDesk>()!=null || go.GetComponent<Berth>()!=null || go.GetComponent<DockEndpoint>()?.Valid==true);
 public override void SetTarget(GameObject go){
  var command=go==null?null:go.GetComponent<CommandDesk>();
  if(command!=desk){quantity=1;page=0;pick=-1;ground=false;focus=null;signature=null;}
  desk=command;
  var port=go==null?null:go.GetComponent<DockEndpoint>();
  var nextBerth=go==null?null:go.GetComponent<Berth>();
  if(source!=port || berth!=nextBerth)signature=null;
  if(berth!=nextBerth)CloseCrew();
  berth=nextBerth;
  source=port;
  if(desk==null && source==null && berth==null)return;
  if(list==null)Build();
  Draw();
 }
 public override void ClearTarget(){CloseCrew();desk=null;source=null;berth=null;signature=null;}
 void Update(){
  if((desk!=null || source!=null || berth!=null) && Time.unscaledTime>=next){next=Time.unscaledTime+(desk==null ? .25f : 1f);Draw();}
 }
 RectTransform Child(Transform parent,string name){
  var g=new GameObject(name,typeof(RectTransform));g.layer=gameObject.layer;
  var rt=(RectTransform)g.transform;rt.SetParent(parent,false);return rt;
 }
 static void Fill(RectTransform r,float left,float bottom,float right,float top){
  r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
  r.offsetMin=new Vector2(left,bottom);r.offsetMax=new Vector2(-right,-top);
 }
 TextMeshProUGUI Text(Transform parent,string label,int size,Color color){
  var rt=Child(parent,"Text");Fill(rt,8,0,8,0);
  var t=rt.gameObject.AddComponent<TextMeshProUGUI>();
  if(font!=null)t.font=font;
  t.color=color;t.fontSize=size;t.alignment=TextAlignmentOptions.MidlineLeft;
  t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.text=label;
  return t;
 }
 void Build(){
  var sample=DetailsScreen.Instance.GetComponentsInChildren<LocText>(true).FirstOrDefault(t=>t.font!=null);
  if(sample!=null)font=sample.font;
  sizing=gameObject.AddComponent<LayoutElement>();sizing.flexibleHeight=0;
  gameObject.AddComponent<Image>().color=new Color(.95f,.95f,.96f);
  var head=Child(transform,"Header");
  head.anchorMin=new Vector2(0,1);head.anchorMax=Vector2.one;head.offsetMin=new Vector2(0,-34);head.offsetMax=Vector2.zero;
  head.gameObject.AddComponent<Image>().color=new Color(.50f,.25f,.38f);
  title=Text(head,"",14,Color.white);
  var view=Child(transform,"Viewport");Fill(view,3,3,3,36);
  view.gameObject.AddComponent<Image>().color=Color.clear;
  view.gameObject.AddComponent<RectMask2D>();
  scroll=view.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;
  scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=28f;
  list=Child(view,"Rows");list.anchorMin=new Vector2(0,1);list.anchorMax=Vector2.one;
  list.pivot=new Vector2(.5f,1);list.anchoredPosition=Vector2.zero;
  scroll.viewport=view;scroll.content=list;
 }
 int count;
 void Row(string label,string detail,bool selected,bool active,System.Action click){
  float h=detail==null?34f:51f;
  var row=Child(list,"PortRow");row.anchorMin=new Vector2(0,1);row.anchorMax=Vector2.one;
  row.offsetMin=new Vector2(0,-count-h+2);row.offsetMax=new Vector2(0,-count);
  count+=(int)h;
  var bg=row.gameObject.AddComponent<Image>();
  bg.color=!active?new Color(.87f,.87f,.88f):selected?pink:Color.white;
  var t=Text(row,label,15,active?ink:muted);
  if(detail!=null){
   Fill(t.rectTransform,9,22,6,1);
   var sub=Text(row,detail,13,active?new Color(.34f,.36f,.41f):muted);
   Fill(sub.rectTransform,9,1,6,23);
  }
  if(click!=null){
   var btn=row.gameObject.AddComponent<Button>();btn.targetGraphic=bg;btn.interactable=active;
   var colors=btn.colors;colors.highlightedColor=new Color(.91f,.93f,1f);colors.pressedColor=pink;colors.disabledColor=Color.white;btn.colors=colors;
   btn.onClick.AddListener(()=>click());
  }
 }
 void RefreshCommand(){
  signature=null;Draw();
 }
 void Map(int mask){
  for(int i=0;i<12;i++){
   int n=i;
   bool built=StationPort.Has(mask,n),open=StationPort.Adjacent(mask,n);
   var r=Child(list,"Section"+n);
   float x=(n%4)*.25f,y=-count-n/4*35;
   r.anchorMin=new Vector2(x,1);r.anchorMax=new Vector2(x+.25f,1);
   r.offsetMin=new Vector2(1,y-34);r.offsetMax=new Vector2(-1,y-1);
   var bg=r.gameObject.AddComponent<Image>();
   bg.color=built?new Color(.20f,.41f,.46f):desk.job==n||pick==n?pink:open?Color.white:muted;
   var t=Text(r,desk.job==n?"施工":built?"已建":(open?"+ ":"")+(n+1).ToString("00"),14,built||!open?Color.white:ink);
   t.alignment=TextAlignmentOptions.Center;
   if(open&&desk.job<0){
    var btn=r.gameObject.AddComponent<Button>();btn.targetGraphic=bg;
    btn.onClick.AddListener(()=>{pick=n;RefreshCommand();});
   }
  }
  count+=106;
 }
 void QuantityBar(int remaining){
  string[] labels={"−",""+quantity+" 面","+","最多"};
  for(int k=0;k<4;k++){
   int slot=k;
   float x=k*.25f;
   var r=Child(list,"SolarAmount");
   r.anchorMin=new Vector2(x,1);r.anchorMax=new Vector2(x+.25f,1);
   r.offsetMin=new Vector2(1,-count-33);r.offsetMax=new Vector2(-1,-count-1);
   var bg=r.gameObject.AddComponent<Image>();
   bg.color=k==1?pink:Color.white;
   Text(r,labels[k],14,ink).alignment=TextAlignmentOptions.Center;
   if(k==1)continue;
   var button=r.gameObject.AddComponent<Button>();button.targetGraphic=bg;
   button.interactable=k==0?quantity>1:quantity<remaining;
   button.onClick.AddListener(()=>{
    quantity=Mathf.Clamp(slot==3?remaining:quantity+(slot==0?-1:1),1,remaining);
    RefreshCommand();
   });
  }
  count+=34;
 }
 void SolarPage(CommandDesk d,StationPort s){
  int free=s.Limit-s.Sails;
  bool pending=d.batch>0;
  string link=s.receiver==null?"请建造电力接收器":s.receiver.Feeding?"正在供电":"待机，请检查接线与负载";
  Row("太阳能帆   "+s.Sails+" / "+s.Limit+" 面    "+s.Sails*SolarPlan.Watts+" W",
   link+"   ·   上限 "+s.Limit*SolarPlan.Watts+" W",false,true,null);
  if(d.job>=0){Row("扩建中，完成后可部署帆",null,false,true,null);return;}
  if(free==0){Row(s.Limit==48?"太阳能帆已全部部署":"安装位已满",s.sections==0?"旧站最多安装 8 面":"每新增一舱可再安装 4 面",false,true,null);return;}
  quantity=Mathf.Clamp(quantity,1,free);
  int n=pending?d.batch:quantity;
  if(pending){
   Row("等待材料   ·   "+n+" 面","备齐后自动部署，无需供电",true,true,null);
   Row("取消并退回材料",null,false,true,()=>{if(desk==d&&d.batch==n){d.Cancel();RefreshCommand();}});
  }else{
   QuantityBar(free);
   Row("确认部署 "+n+" 面    +"+n*SolarPlan.Watts+" W","备齐材料后自动部署，无需供电",true,true,()=>{
    if(desk==d){d.Order(n);quantity=1;RefreshCommand();}
   });
  }
  string MaterialLine(int i)=>CommandDesk.Names[i]+"     "+d.Stock(i).ToString("0.#")+" / "+SolarPlan.Cost(i,n)+" kg";
  Row(MaterialLine(2),MaterialLine(0),false,true,null);
  Row(MaterialLine(1),MaterialLine(5),false,true,null);
 }
 void DrawCommand(){
  var d=desk;var station=d.station;
  if(station==null||d.store==null)return;
  int mask=station.sections;
  var rows=new List<System.Tuple<Clustercraft,string,string>>();
  string key=page+"|"+mask+"|"+d.job+"|"+d.Status+"|"+(int)d.seconds;
  key+="|"+d.batch+"|"+station.Sails+"|"+(station.receiver==null?"absent":station.receiver.Feeding.ToString());
  if(page==3)for(int i=0;i<CommandDesk.Materials.Length;i++)key+="|"+d.Stock(i);
  if(page==1&&pick>=0)key+="|"+station.Clear(pick);
  if(page==1)for(int i=0;i<CommandDesk.Kg.Length;i++)key+="|"+d.Stock(i);
  var home=station.GetComponent<Clustercraft>();
  if(page==2)foreach(var c in Components.Clustercrafts.Items){
   if(c==null||c.GetComponent<StationPort>()?.deployed==true||c.ModuleInterface==null)continue;
   bool landed=c.Status==Clustercraft.CraftStatus.Grounded;
   if(c.Status!=Clustercraft.CraftStatus.InFlight&&!(ground&&landed))continue;
   var m=c.ModuleInterface;
   if(m.ClusterModules.Count==0||m.ClusterModules.Any(a=>a.Get()==null))continue;
   string where=landed?"地面 · "+m.ClusterModules[0].Get().GetMyWorld()?.worldName:
    (c.IsFlightInProgress()?"航行":"在轨")+" · "+StationPort.Range(home.Location,c.Location)+" 格";
   var bays=c.GetAllCargoBays();
   float cap=bays.Sum(b=>b.MaxCapacity),mass=bays.Sum(b=>b.AmountStored);
   string detail="燃料 "+Percent(m.FuelRemaining,m.FuelCapacity)+"    货舱 "+Percent(mass,cap);
   rows.Add(System.Tuple.Create(c,c.Name+"   "+where,detail));
   key+="|"+Berth.Key(c)+c.Name+where+detail;
   if(focus==c)key+="|"+c.Location.q+","+c.Location.r+"|"+m.FuelRemaining+"|"+m.OxidizerPowerRemaining+"|"+Time.frameCount/150;
  }
  if(signature==key)return;
  float y=signature==null?0:list.anchoredPosition.y;signature=key;
  for(int i=list.childCount-1;i>=0;i--){
   var old=list.GetChild(i).gameObject;old.SetActive(false);UnityEngine.Object.Destroy(old);
  }
  count=0;
  int built=Enumerable.Range(0,12).Count(i=>StationPort.Has(mask,i));
  title.text=page==3?"能源管理   ·   太阳能帆":page==0?"空间站控制台":page==2?"火箭管理   ·   "+rows.Count+" 艘":mask==0?"空间站控制台   ·   旧站":"空间站扩建   ·   "+built+" / 12";
  if(page==0){
   Row("空间站扩建",d.batch>0?"太阳能帆部署中":mask==0?"旧站没有预留扩建区":d.job<0?"已解锁 "+built*400+" 格（含内部舱壁）":d.Status+"  "+(int)d.seconds+" / 60 秒",false,mask!=0&&d.batch==0,()=>{page=1;RefreshCommand();});
   Row("能源管理",d.batch>0?"等待材料   ·   "+d.batch+" 面太阳能帆":"太阳能帆 "+station.Sails+" / "+station.Limit+" 面   ·   "+station.Sails*SolarPlan.Watts+" W",false,true,()=>{page=3;RefreshCommand();});
   Row("火箭管理","查看在轨与地面火箭",false,true,()=>{page=2;RefreshCommand();});
  }else{
   Row("‹  返回控制台",null,false,true,()=>{page=0;focus=null;RefreshCommand();});
   if(page==3)SolarPage(d,station);
   else if(page==1){
    Map(mask);
    if(d.job<0&&pick<0)Row(built==12?"全部舱段已建成":"选择带 + 的相邻舱段",null,false,true,null);
    else{
     bool busy=d.job>=0;
     int n=busy?d.job:pick;
     bool clear=busy||station.Clear(n);
     Row("舱段 "+(n+1).ToString("00")+"   "+(busy?d.Status:clear?"20 × 20":"外墙位置被占用"),
      busy?(int)d.seconds+" / 60 秒    480 W":"480 W   ·   60 秒   ·   2 kDTU/s",false,true,null);
     Row(busy?"取消施工并退还材料":"确认扩建   ·   14 吨",null,true,clear,()=>{
      if(desk!=d)return;
      if(busy)d.Cancel();else d.Begin(n);
      pick=-1;RefreshCommand();
     });
     for(int i=0;i<5;i++)Row(CommandDesk.Names[i]+"     "+d.Stock(i).ToString("0.#")+" / "+CommandDesk.Kg[i]+" kg",null,false,true,null);
    }
   }else{
    Row((ground?"☑":"☐")+"  显示地面火箭",null,ground,true,()=>{ground=!ground;focus=null;RefreshCommand();});
    if(rows.Count==0)Row("当前没有符合条件的火箭",null,false,true,null);
    foreach(var r in rows){
     var c=r.Item1;
     Row(r.Item2,r.Item3,focus==c,true,()=>{focus=focus==c?null:c;signature="changed";Draw();});
     if(focus!=c)continue;
     var m=c.ModuleInterface;
     Row("坐标 "+c.Location.q+", "+c.Location.r,"目的地 "+c.Destination.q+", "+c.Destination.r,false,true,null);
     Row("燃料 "+m.FuelRemaining.ToString("0")+" / "+m.FuelCapacity.ToString("0")+" kg",
      "氧化能力 "+m.OxidizerPowerRemaining.ToString("0"),false,true,null);
     var w=m.GetInteriorWorld();
     if(m.GetEngine()!=null)Row("剩余航程   "+m.RangeInTiles+" 格",null,false,true,null);
     Row("在星图上定位",null,false,true,()=>{
      if(c==null||!ManagementMenu.Instance.OpenClusterMap()||ClusterMapScreen.Instance==null)return;
      ClusterMapScreen.Instance.SetTargetFocusPosition(c.Location,.3f);
     });
     if(w!=null){
      var crew=Components.LiveMinionIdentities.Items.Where(a=>a!=null&&a.GetMyWorldId()==w.id).Select(a=>a.gameObject.GetProperName()).ToArray();
      Row("进入火箭内部   ·   "+crew.Length+" 人",crew.Length==0?"舱内无人":string.Join("、",crew),false,true,()=>{
       if(w!=null)ClusterManager.Instance.SetActiveWorld(w.id);
      });
     }
     foreach(var module in m.ClusterModules){
      var go=module.Get().gameObject;
      var drill=go.GetComponent<DrillLoad>();
      if(drill!=null)Row(go.GetProperName(),"耗材 "+drill.AmountStored.ToString("0.#")+" kg",false,true,null);
      var endpoint=go.GetComponent<DockEndpoint>();
      if(endpoint!=null&&endpoint.Valid&&endpoint.Selected>0)Row(endpoint.Code,endpoint.Label(),false,true,null);
     }
     foreach(var b in c.GetAllCargoBays()){
      Row("货舱   "+b.AmountStored.ToString("0")+" / "+b.MaxCapacity.ToString("0")+" kg",
       string.Join("、",b.storage.items.Where(a=>a!=null).Select(a=>a.GetProperName()).Distinct()),false,true,null);
     }
    }
   }
  }
  Finish(y);
 }
 static string Percent(float value,float cap)=>cap>0?(100*value/cap).ToString("0")+"%":"—";
 void DrawBerth(){
  var b=berth;
  var cabin=b.CrewCabin;
  if(crewPanel!=null&&(!crewPanel.gameObject.activeSelf||editing==null||editing!=cabin))CloseCrew();
  var choices=b.Options().OrderByDescending(c=>Berth.Key(c)==b.Choice).ThenByDescending(c=>b.Selectable(c)).ToList();
  string status=b.StateText();
  string key="berth|"+(cabin==null?0:cabin.GetInstanceID())+"|"+(crewPanel!=null)+"|"+b.Choice+status+string.Join(";",choices.Select(c=>Berth.Key(c)+c.Name+b.Status(c)));
  if(signature==key)return;
  float y=signature==null?0:list.anchoredPosition.y;
  signature=key;
  for(int i=list.childCount-1;i>=0;i--){
   var old=list.GetChild(i).gameObject;old.SetActive(false);UnityEngine.Object.Destroy(old);
  }
  count=0;
  title.text="泊位分配  ·  "+status;
  if(cabin!=null&&b.Holding)Row("已下船 · 留站","分配乘员后，点击登船召回所选人员",true,true,null);
  if(cabin!=null)Row((crewPanel==null?"分配乘员":"关闭乘员名单")+" · "+b.CrewShipName,
   "勾选随船人员，取消勾选留站人员",crewPanel!=null,true,()=>ToggleCrew(b,cabin));
  Row(b.Choice==0?"●  自动分配":"○  自动分配",null,b.Choice==0,true,()=>{if(berth==b){b.Choose(0);Draw();}});
  Row(b.Choice<0?"●  保持空闲":"○  保持空闲","断开当前通道，不再自动接船",b.Choice<0,true,()=>{if(berth==b){b.Choose(-1);Draw();}});
  foreach(var c in choices){
   int id=Berth.Key(c);
   bool selected=id==b.Choice;
   Row((selected?"●  ":"○  ")+c.Name,"#"+id+"   "+b.Status(c),selected,b.Selectable(c),
    ()=>{if(berth==b && c!=null){b.Choose(id);Draw();}});
  }
  if(choices.Count==0)Row("暂无载人火箭",null,false,false,null);
  if(b.Connected)Row("开放双向搬运","先检查氧气或气压服，再放行",false,true,()=>{if(berth==b){b.Work();Draw();}});
  Finish(y);
 }
 void Draw(){
  if(desk!=null){DrawCommand();return;}
  if(berth!=null){DrawBerth();return;}
  if(source==null || !source.Valid)return;
  var src=source;
  var options=src.Candidates().OrderByDescending(p=>p.Number==src.Selected).ThenByDescending(p=>src.Linked(p)).ToList();
  var state=src.Code+"|"+src.Summary()+"|"+src.Label()+"|"+string.Join(";",options.Select(p=>p.Code+p.Label()+src.Linked(p)));
  if(signature==state)return;
  float y=signature==null?0:list.anchoredPosition.y;
  signature=state;
  for(int i=list.childCount-1;i>=0;i--){
   var old=list.GetChild(i).gameObject;old.SetActive(false);UnityEngine.Object.Destroy(old);
  }
  count=0;
  title.text=src.Send?(src.InputOnly?"入口 ":"货舱 ")+src.Code+"   →   "+src.Summary():src.Summary();
  if(!src.Send)Row("在入口列表选择此编号",src.Label(),false,true,null);
  else{
   Row(src.Selected==0?"●  不连接":"○  断开连接",null,src.Selected==0,true,()=>{if(source==src){src.Assign(null);Draw();}});
   if(options.Count==0)Row("暂无同类出口","建造对应出口，或安装兼容的火箭舱室",false,false,null);
   foreach(var p in options){
    bool chosen=src.Selected==p.Number,ok=src.Linked(p);
    Row((chosen?"●  ":"○  ")+p.Code+"    "+(!ok?"超距或航行中":chosen?"已绑定":"可连接"),p.Label(),chosen,ok,
      ()=>{if(source==src && p!=null && src.Linked(p)){src.Assign(p);Draw();}});
   }
  }
  Finish(y);
 }
 void Finish(float y){
  list.sizeDelta=new Vector2(0,count);
  float viewHeight=Mathf.Min(280,count);
  sizing.minHeight=sizing.preferredHeight=viewHeight+39;
  list.anchoredPosition=new Vector2(0,Mathf.Clamp(y,0,count-viewHeight));
  scroll.StopMovement();
  LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
 }
}
}


