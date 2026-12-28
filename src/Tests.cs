using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
class Tests:IClient{
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine(++n+" OK "+name);}
 static JavaScriptSerializer js=new JavaScriptSerializer();
 static D Read(string s){return js.DeserializeObject(s.Replace('\'','"')) as D;}
 static D session=Read(@"{'gameId':23,'timer':{'phase':'PLANNING'},'localPlayerCellId':2,
 'myTeam':[{'cellId':1,'puuid':'friend','championPickIntent':3},{'cellId':2,'assignedPosition':'utility'}],
 'actions':[[{'id':9,'type':'ban','actorCellId':2}],[{'id':10,'type':'pick','actorCellId':1}],[{'id':11,'type':'pick','actorCellId':2}]],
 'pickOrderSwaps':[{'id':7,'cellId':1,'state':'AVAILABLE'}],
 'positionSwaps':[{'id':8,'cellId':1,'state':'AVAILABLE'}]}");
 int step,posts;bool reject,disconnect;
 Worker w;
 public object Call(string path,string method="GET",string body=null){
  if(path.Contains("champion-summary"))return new object[]{Read("{'id':1,'name':'Yuumi'}")};
  if(method=="POST"){posts++;if(reject)throw new IOException();return null;}
  if(path.Contains("gameflow")){
   step++;if(disconnect)throw new IOException();
   if(step==4)w.Stop=true;
   return "ReadyCheck";
  }
  return Read("{'state':'InProgress','playerResponse':'None'}");
 }
 void Sim(bool live,bool fail,bool lost,int expected){
  posts=step=0;reject=fail;disconnect=lost;
  w=new Worker{IdleInterval=20,Config=new Settings{Accept=true},Live=live,Connect=s=>this,Log=s=>{},Status=s=>{},Paused=()=>w.Stop=true,Roster=a=>{}};
  w.Run();Check(posts==expected&&(lost?!w.Live:w.Live==live),"Queue live="+live+" reject="+fail+" lost="+lost+" posts="+posts);
 }
class RecoveryClient:IClient{
 internal Worker w;
 internal int tick,posts,picks,pauses,accepts,flow; internal List<int> acceptedAt=new List<int>(); internal bool live;
 string mode;
 internal List<string> logs=new List<string>();
 static object Read(string s){return new JavaScriptSerializer().DeserializeObject(s.Replace('\'','"'));}
 public object Call(string path,string method="GET",string body=null){
 if(path.EndsWith("champion-summary.json"))return Read("[{'id':350,'name':'Yuumi'}]");
 if(path.EndsWith("gameflow-phase")){
  tick++;
  if(tick>8)w.Stop=true;
  if(mode.StartsWith("accept"))return tick==1||tick==3?"Matchmaking":"ReadyCheck";
  if((tick==3||tick==4)&&mode=="twoTimeouts")throw new TimeoutException();
  if(tick==3&&mode=="readTimeout")throw new TimeoutException();
  return tick==1||tick>=5?"Lobby":"ChampSelect";
 }
 if(path.EndsWith("ready-check"))return Read("{'state':'InProgress','playerResponse':'None'}");
 if(path.EndsWith("/accept")){acceptedAt.Add(tick);accepts++;if(mode=="acceptTimeout"&&accepts==1)throw new TimeoutException();return null;}
 if(path.EndsWith("/lobby")){
 if(mode=="practice"&&tick>1&&tick<5)return null;
 if(mode=="lobbyTimeout"&&tick==5)throw new TimeoutException();
 if(mode=="changed"&&tick>=5)return null;
 return Read("{'partyId':'same','localMember':{'puuid':'a','isLeader':true},'members':[{'puuid':'a'}],'gameConfig':{'queueId':420},'canStartActivity':true}");}
 if(path.EndsWith("gameflow/v1/session")){
 if(mode=="practice"&&tick<5)return ++flow==1?null:Read("{'gameMode':'PRACTICETOOL'}");
 if(mode=="dodgeTimeout"&&tick==5)throw new TimeoutException();
 return Read("{'gameDodge':{'state':'StrangerDodged','phase':'ChampSelect'}}");}
 if(path.EndsWith("pickable-champion-ids"))return new object[]{350};
 if(path==Engine.Session){
 if((mode=="empty"&&tick==3)||(mode=="exitEmpty"&&tick==4))return null;
 var snapshot=Read("{'gameId':77,'localPlayerCellId':0,'myTeam':[{'cellId':0,'assignedPosition':'utility'}],'timer':{'phase':'BAN_PICK'},'actions':[[{'id':0,'actorCellId':0,'type':'pick','isInProgress':true}]]}") as D;
 if(mode=="practice")snapshot.Rows("myTeam").First()["assignedPosition"]="";
 return snapshot;
 }
 if(method=="PATCH"){picks++;if(mode=="pickTimeout")throw new TimeoutException();return null;}
 if(path.EndsWith("/matchmaking/search")&&method=="POST"){posts++;if(mode=="writeTimeout")throw new TimeoutException();}
 return null;
 }
 internal void Run(string test){
 mode=test;
 w=new Worker{Report=new SessionReport(),Live=true,Config=new Settings{RequeueSeconds=0,Accept=true,Pick=(mode=="pickTimeout"||mode=="practice"),Picks=new[]{"Yuumi","",""}},Connect=s=>this,Log=logs.Add,Paused=()=>pauses++,Status=x=>{},Roster=x=>{}};
 w.Run();
 live=w.Live; Console.WriteLine(mode+" queueStarts="+posts+" accepts="+accepts+" picks="+picks+" live="+w.Live+" paused="+pauses+" log="+string.Join(" / ",logs));
 }
}
 static void RecoveryTests(){
  var cases=new[]{"normal","empty","exitEmpty","readTimeout","twoTimeouts","acceptNormal","acceptTimeout","pickTimeout","practice","changed","lobbyTimeout","dodgeTimeout","writeTimeout"};
  var clients=cases.ToDictionary(x=>x,x=>new RecoveryClient());
  var threads=cases.Select(name=>new System.Threading.Thread(()=>clients[name].Run(name)){IsBackground=true}).ToArray();
  foreach(var t in threads)t.Start();
  foreach(var t in threads)Check(t.Join(10000),"recovery scenario finished");
  foreach(string name in cases){
    var c=clients[name];
    if(name=="readTimeout")Check(c.w.LastInterruption!=null&&c.w.Connected,"interruption retained after reconnect");
    if(name=="twoTimeouts")Check(c.w.Report.Report().Split(new[]{"client connection restored"},StringSplitOptions.None).Length==2,"one recovery event after two failed polls");
    if(name=="normal")Check(c.w.LastInterruption==null,"no false interruption");
    Check(c.live&&c.pauses==0,"automation remains live "+name);
    if(name.StartsWith("accept"))Check(c.accepts==2&&c.acceptedAt.SequenceEqual(new[]{2,4}),"no duplicate, next check still accepted "+name);
    else if(name=="practice")Check(c.flow>=2&&c.picks==1&&c.posts==0,"late practice data recovered without requeue");
    else if(name=="changed")Check(c.posts==0&&c.logs.Any(x=>x.StartsWith("Neustart abgebrochen")),"unverified lobby visibly cancelled");
    else Check(c.posts==1,"one requeue attempt "+name);
    if(name=="writeTimeout")Check(c.logs.Contains("Neustart fehlgeschlagen"),"unconfirmed search write reported");
    if(name=="pickTimeout")Check(c.picks==1,"ambiguous pick not repeated");
  }
 }
 sealed class WakeClient:IClient {
  internal Worker Owner;
  internal int accepts, polls;
  public object Call(string path,string method="GET",string body=null){
   if(path==Client.PhasePath){polls++;return "ReadyCheck";}
   if(path==Engine.Ready)return Read("{'state':'InProgress','playerResponse':'None'}");
   if(path.EndsWith("/accept")){accepts++;Owner.Stop=true;}
   return null;
  }
 }
 static void PausedWakeTest(){
  var mock=new WakeClient();
  using(var idle=new System.Threading.ManualResetEvent(false)){
   var w=new Worker{Config=new Settings(),Connect=p=>mock,Status=s=>idle.Set(),Log=s=>{},Paused=()=>{}};
   mock.Owner=w;
   var thread=new System.Threading.Thread(w.Run){IsBackground=true};
   thread.Start();
   try{
    Check(idle.WaitOne(2000),"paused worker reports status");
    System.Threading.Thread.Sleep(450);
    Check(mock.polls==1&&mock.accepts==0,"paused ready check stays quiet");
    w.Live=true;
    Check(thread.Join(2000)&&mock.accepts==1&&mock.polls==2,"start wakes immediately and checks fresh phase");
   }finally{w.Shutdown();thread.Join(2000);}
  }
 }
 sealed class SlowStatusClient : IClient {
  internal Worker Owner;
  internal int Polls,Other,Writes;
  internal bool Isolated;
  public object Call(string path,string method="GET",string body=null){
   if(method!="GET")Writes++;
   if(path!=Client.PhasePath){Other++;return null;}
   Polls++;
   if(Isolated ? Polls%2==0 : (Polls==2||Polls==3||Polls==4))throw new System.Net.WebException("mock",System.Net.WebExceptionStatus.Timeout);
   if(Polls>=9)Owner.Stop=true;
   return Polls==1?"None":Polls==5?"Lobby":Polls==6?"ReadyCheck":Polls==7?"ChampSelect":"Matchmaking";
  }
 }
 sealed class ActiveOutage:IClient {
   internal Worker Owner;
   internal int Reads,Writes;
   public object Call(string path,string method="GET",string body=null){
     if(method!="GET")System.Threading.Interlocked.Increment(ref Writes);
     if(path.EndsWith("champion-summary.json"))return new object[]{Read("{'id':350,'name':'Yuumi'}")};
     if(path!=Client.PhasePath)return null;
     Reads++;
     if(Reads>=2&&Reads<=4)throw new System.Net.WebException("mock",System.Net.WebExceptionStatus.Timeout);
     if(Reads>=5)Owner.Stop=true;
     return "None";
   }
 }
 sealed class FastTransition:IClient {
   internal Worker Owner;
   internal int Reads,Accepted,At;
   public object Call(string path,string method="GET",string body=null){
     if(path.EndsWith("champion-summary.json"))return new object[]{Read("{'id':350,'name':'Yuumi'}")};
     if(path==Client.PhasePath){
       Reads++;
       if(Reads==1)return "None";
       if(Reads==2){System.Threading.Thread.Sleep(1250);return "None";}
       if(Reads>=6){Owner.Stop=true;return "Matchmaking";}
       return "ReadyCheck";
     }
     if(path==Engine.Ready)return Read("{'state':'InProgress','playerResponse':'None'}");
     if(method=="POST"&&path.EndsWith("/accept")){Accepted++;At=Reads;}
     return null;
   }
 }
 static void SlowStatusRecovery(){
  var jump=new FastTransition();
  var fast=new Worker{Report=new SessionReport(),Live=true,Config=new Settings{Accept=true},Connect=p=>jump,Status=s=>{},Log=s=>{},Paused=()=>{},Roster=a=>{}};
  jump.Owner=fast;fast.Run();
  Check(fast.Report.Report().Contains("slow idle phase recheck"),"slow idle response rechecked without another idle wait");
  Check(jump.Accepted==1&&jump.At==3&&fast.Live,"skipped lobby and matchmaking reach ready check exactly once at first observation");
  Check(Worker.PhaseInterval("None")==1200&&Worker.PhaseInterval("Matchmaking")==320,"idle polling reduced without slowing queue");
  Check(Worker.PhaseInterval("ReadyCheck")==130&&Worker.PhaseInterval("ChampSelect")==130,"time critical polls unchanged");
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://127.0.0.1:12345"+Client.PhasePath);
  Client.ConfigurePhase(req,false);
  Check(!req.KeepAlive&&req.ConnectionGroupName=="league-phase","idle transport isolated and closed");
  Client.ConfigurePhase(req,true);
  Check(req.KeepAlive&&req.CachePolicy.Level==System.Net.Cache.RequestCacheLevel.NoCacheNoStore,"active phase reads reuse transport without caching");
  var outage=new ActiveOutage();
  int pauses=0;
  var active=new Worker{IdleInterval=10,Live=true,Config=new Settings(),Connect=p=>outage,Status=s=>{},Log=s=>{},Paused=()=>pauses++,Roster=a=>{}};
  outage.Owner=active;active.Run();
  Check(pauses==1&&outage.Reads==5&&active.Connected&&!active.Live&&outage.Writes==0,"live idle outage reconnects paused without writes");
  Check(Client.TimeoutFor(Client.PhasePath,"GET")==4500,"regular status budget");
  Check(Client.TimeoutFor(Engine.Ready,"POST")==1800,"writes unchanged during recovery");
  var mock=new SlowStatusClient();
  var messages=new List<string>();
  int connections=0;
  var w=new Worker{IdleInterval=20,Config=new Settings(),Connect=p=>{connections++;return mock;},Status=s=>{},Log=messages.Add,Paused=()=>{},Roster=a=>{}};
  mock.Owner=w;w.Run();
  Check(connections==2&&mock.Polls==9&&w.Connected&&!w.Live,"fresh connection after three status timeouts stays paused");
  Check(mock.Other==0&&mock.Writes==0,"paused reconnect across lobby, queue, ready check and draft only reads status");
  Check(messages.Count(x=>x=="Verbindung wiederhergestellt")==1,"one visible recovery after outage");
  mock=new SlowStatusClient{Isolated=true};
  messages.Clear();connections=0;
  var states=new List<string>();
  w=new Worker{IdleInterval=10,Config=new Settings(),Connect=p=>{connections++;return mock;},Status=states.Add,Log=messages.Add,Paused=()=>{},Roster=a=>{}};
  mock.Owner=w;w.Run();
  Check(connections==1&&mock.Polls==9&&w.Connected&&mock.Writes==0,"isolated phase timeouts recover in place");
  Check(!states.Any(x=>x.Contains("geprüft"))&&!messages.Contains("Verbindung wiederhergestellt"),"isolated phase timeouts stay quiet");
  Check(states.Any(x=>x.Contains("Lobby"))&&states.Last().Contains("Matchmaking"),"successful phases still displayed");
 }
 class CatalogMock:IClient {
   internal Worker Owner;
   internal int posts,reads,fallback,attempts,icons;
   internal bool published,slow;
   internal readonly System.Threading.ManualResetEvent ready=new System.Threading.ManualResetEvent(false);
   public object Call(string path,string method="GET",string body=null){
     if(path.Contains("/champion-icons/")){icons++;return null;}
     if(path.EndsWith("champion-summary.json")){
       if(++attempts==1){
         if(!ready.WaitOne(1200))slow=true;
         throw new System.Net.WebException("mock",System.Net.WebExceptionStatus.Timeout);
       }
       return new object[]{Read("{'id':350,'name':'Yuumi'}"),Read("{'id':89,'name':'Leona'}")};
     }
     if(path.EndsWith("owned-champions-minimal")){fallback++;return new object[]{Read("{'id':350,'name':'Yuumi'}")};}
     if(path.EndsWith("gameflow-phase")){if(++reads>32||published)Owner.Stop=true;return "ReadyCheck";}
     if(path.EndsWith("/accept")){posts++;ready.Set();return null;}
     return Read("{'state':'InProgress','playerResponse':'None'}");
   }
 }
 static void CatalogRecovery(){
   var mock=new CatalogMock();
   var worker=new Worker{Live=true,Config=new Settings{Accept=true},Connect=p=>mock,Status=p=>{},Log=p=>{},Paused=()=>mock.Owner.Stop=true,EmbeddedNames=new[]{"Yuumi","Leona"},Portrait=(n,b)=>{},Roster=a=>mock.published=a.Contains("Leona")};
   mock.Owner=worker;worker.Run();
   Check(mock.icons==0,"embedded icons require no client requests");
   Check(!mock.slow&&mock.posts==1,"ready check completes once while catalog request is blocked");
   Check(mock.fallback==1&&worker.Live&&worker.Connected,"catalog timeout reaches fallback without disconnecting");
   Check(mock.published&&mock.attempts==2,"full catalog automatically replaces partial list");
   Check(Updates.Source(Updates.DownloadName).AbsolutePath.EndsWith("/Suppinis-Auto-Accept-Tool.exe"),"branded updater path");
 }
 class DraftMock:IClient {
  public bool BanTimeout;public int Attempts;
  public Worker Owner;
  public bool Chain,MidFill,Faults;public int Rejected;
  public List<string> requests=new List<string>();
  public bool Trio,ReceiveOnly;public int Outbound;
  public List<string> accepted=new List<string>();
  public int EndPosts;public int Step,Selected,Complete,Alternative;
  public bool Protected,Empty,Manual,Malphite;public int Hovered;
  public object Call(string path,string method="GET",string body=null){
   if(path.Contains("champion-summary"))return new object[]{Read("{'id':54,'name':'Malphite'}"),Read("{'id':89,'name':'Leona'}"),Read("{'id':350,'name':'Yuumi'}")};
   if(path.EndsWith("gameflow-phase")){
    Step++;
    if(Faults&&Step==3)throw new TimeoutException();
    if(Step==1)return "Lobby";
    if(Step==8)return "InProgress";
    if(Step>=9){Owner.Stop=Step>=11;return "EndOfGame";}
    return "ChampSelect";
   }
   if(Trio&&path.EndsWith("/lobby"))return Read("{'localMember':{'summonerId':11},'members':[{'summonerId':11},{'summonerId':22},{'summonerId':33,'gameName':'Second','tagLine':'TAG'}]}");
   if(method=="POST"&&path.EndsWith("/request")){Outbound++;requests.Add(Step+" "+path);}
   if(Faults&&path.EndsWith("/52/accept")){Rejected++;throw new IOException();}
   if((Trio||ReceiveOnly)&&method=="POST"&&path.EndsWith("/accept"))accepted.Add(path);
   if(path.EndsWith("/lobby"))return Read("{'localMember':{'summonerId':11},'members':[{'summonerId':11},{'summonerId':22}]}");
   if(path.EndsWith("eog-stats-block"))return Read("{'gameId':77,'multiUserChatId':'result'}");
   if(path.EndsWith("conversations"))return new object[]{Read("{'id':'result@post'}")};
   if(method=="POST"&&path.Contains("result%40post")&&body.Contains("gg wp"))EndPosts++;
   if(path.EndsWith("/summoners/22"))return Read("{'summonerId':22,'gameName':'Demo','tagLine':'EUW'}");
   if(path.EndsWith("gameflow/v1/session"))return Read("{}");
   if(path.EndsWith("pickable-champion-ids"))return new object[]{350};
   if(Malphite&&path.Contains("bannable"))return new object[]{54};
   if(path.Contains("team-builder")&&path.Contains("bannable")){Alternative++;return Empty?null:new object[]{89};}
   if(path==Engine.Session){
    var s=Read("{'gameId':77,'localPlayerCellId':2,'myTeam':[{'cellId':2,'assignedPosition':'utility'},{'cellId':3}],'timer':{'phase':'BAN_PICK'},'actions':[[{'id':11,'type':'ban','actorCellId':2,'isInProgress':true}]]}");
    if(Chain){
     s=Read(@"{'gameId':77,'localPlayerCellId':2,'timer':{'phase':'PLANNING'},
     'myTeam':[{'cellId':2,'summonerId':11,'assignedPosition':'utility'},{'cellId':3,'summonerId':22},{'cellId':4,'summonerId':44}],
     'actions':[[{'id':11,'actorCellId':4,'type':'pick'}],[{'id':12,'actorCellId':3,'type':'pick'}],[{'id':13,'actorCellId':2,'type':'pick'}]],
     'pickOrderSwaps':[{'id':51,'cellId':3,'state':'AVAILABLE'},{'id':52,'cellId':4,'state':'AVAILABLE'}]}");
     if(MidFill)s.Rows("myTeam").First()["assignedPosition"]="middle";
     if(Step>=5){var turns=Engine.Actions(s);turns[1]["actorCellId"]=2;turns[2]["actorCellId"]=3;}
    }
    if(ReceiveOnly){
     s=Read(@"{'gameId':77,'localPlayerCellId':2,'timer':{'phase':'PLANNING'},
     'myTeam':[{'cellId':2,'summonerId':11,'assignedPosition':'utility'},{'cellId':3,'summonerId':22},{'cellId':4,'summonerId':44}],
     'actions':[[{'id':11,'actorCellId':3,'type':'pick'},{'id':12,'actorCellId':2,'type':'pick'}]],
     'pickOrderSwaps':[{'id':51,'cellId':3,'state':'AVAILABLE'}],
     'positionSwaps':[{'id':52,'cellId':3,'state':'RECEIVED'},{'id':53,'cellId':4,'state':'RECEIVED'}]}");
     if(Step>=5)s.Rows("pickOrderSwaps").First()["state"]="RECEIVED";
    }
    if(Trio){
     s["myTeam"]=new[]{Read("{'cellId':2,'summonerId':11,'assignedPosition':'utility'}"),Read("{'cellId':3,'summonerId':22}"),Read("{'cellId':4,'summonerId':33}")};
     s["pickOrderSwaps"]=new[]{Read("{'id':51,'cellId':3,'state':'RECEIVED'}")};
     s["positionSwaps"]=new[]{Read("{'id':52,'cellId':4,'state':'RECEIVED'}")};
    }
    var a=Engine.Actions(s)[0];
    if(Protected)s.Rows("myTeam").Last()["championPickIntent"]=89;
    if(Manual)a["championId"]=55;
    if(Selected>0){a["championId"]=89;s.Rows("myTeam").First()["championId"]=89;}
    if(Malphite){
     s.Obj("timer")["phase"]="BAN";
     if(Selected+Hovered>0)a["championId"]=54;
    }
    if(Complete>0)a["completed"]=true;
    return s;
   }
   if(path.EndsWith("actions/11")&&method=="PATCH"&&Read(body).N("championId")==89&&Read(body).B("completed"))Selected++;
   if(path.EndsWith("actions/11")&&method=="PATCH"&&Read(body).N("championId")==54){
    if(BanTimeout){Attempts++;throw new TimeoutException();}
    if(Read(body).B("completed"))Selected++;else Hovered++;
   }
   if(path.EndsWith("actions/11/complete")&&method=="POST")Complete++;
   return null;
  }
 }
 static void BanTest(bool protect,bool empty,bool manual){
  var mock=new DraftMock{Protected=protect,Empty=empty,Manual=manual};
  var log=new List<string>();string latest="",last="";
  var w=new Worker{Config=Example(),Live=true,Connect=s=>mock,Log=s=>log.Add(s),Status=s=>{},Paused=()=>{},Roster=a=>{},Duo=(now,previous)=>{latest=now==null?"":String.Join(",",now);last=previous==null?"":String.Join(",",previous);}};
  mock.Owner=w;w.Run();
  Check(mock.Alternative==1,"alternate ban list");
  if(protect||manual)Check(mock.Selected==0&&mock.Complete==0,"protect hover or manual selection");
  else Check(mock.Selected==1&&mock.Complete==1&&log.Any(s=>s.Contains("Bestätigt · Ban · Leona")),"Leona selected, completed and verified, empty="+empty);
  Check(last=="Demo#EUW"&&latest!="Demo#EUW","duo name retained after match only for display");
 }
 static void BanModeTest(bool confirm){
  var mock=new DraftMock{Malphite=true};
  var log=new List<string>();
  var w=new Worker{Config=new Settings{EndChat=true,EndMessage="gg wp",Ban=confirm,Bans=new[]{"Malphite","",""}},Live=true,Connect=s=>mock,Log=s=>log.Add(s),Status=s=>{},Paused=()=>{},Roster=a=>{},Duo=(now,previous)=>{}};
  mock.Owner=w;w.Run();
  Check(mock.EndPosts==1,"one post-game message across repeated polls");
  Check(log.Any(x=>x.StartsWith("Ban-Phase")),"own active ban identified");
  if(confirm)Check(mock.Hovered==0&&mock.Selected==1&&mock.Complete==1&&log.Any(x=>x=="Bestätigt · Ban · Malphite"),"Malphite confirm plus verification");
  else Check(mock.Hovered==1&&mock.Selected==0&&mock.Complete==0&&log.Any(x=>x=="Bestätigt · Ban-Hover · Malphite"),"Malphite preselect only, no completion");
 }
 static void PracticeRun(){
  var mock=new SoloClient();
  var log=new List<string>();
  var w=new Worker{Config=Example(),Live=true,Connect=s=>mock,Log=s=>log.Add(s),Status=s=>{},Paused=()=>{},Roster=a=>{}};
  mock.Owner=w;w.Run();
  Check(mock.Count==1&&log.Any(s=>s.Contains("Bestätigt · Pick · Yuumi")),"practice full cycle with confirmation");
 }
 static void SoloModeTest(string mode,string role,int picks,int chats){
  var mock=new SoloClient{Mode=mode};
  var c=Example();c.Role=role;c.Chat=true;c.Message="test";c.Hover=false;
  var logs=new List<string>();
  var w=new Worker{Config=c,Live=true,Connect=s=>mock,Log=logs.Add,Status=s=>{},Paused=()=>{},Roster=a=>{}};
  mock.Owner=w;w.Run();
  Console.WriteLine("solo "+mode+" role="+role+" picks="+mock.Count+" chats="+mock.Chats);
  Check(w.Live&&mock.Count==picks&&mock.Chats==chats,"solo "+mode+" role="+role);
 }
 static void BanTimeoutTest(){
  var mock=new DraftMock{Malphite=true,BanTimeout=true};
  var logs=new List<string>();
  var w=new Worker{Config=new Settings{Ban=true,Bans=new[]{"Malphite","",""}},Live=true,Connect=s=>mock,Log=logs.Add,Status=s=>{},Paused=()=>{},Roster=a=>{},Duo=(a,b)=>{}};
  mock.Owner=w;w.Run();
  Check(mock.Attempts==1&&mock.Complete==0&&w.Live,"unconfirmed ban never resent");
  Check(logs.Any(x=>x.StartsWith("Ban unbestätigt"))&&!logs.Any(x=>x.StartsWith("Ban abgelehnt")),"timeout is not a rejection");
 }
 class SoloClient:IClient{
  public string Mode="practice";public int Chats;
  public Worker Owner;
  public int Count;
  int reads;
  public object Call(string path,string method="GET",string body=null){
   if(path.Contains("champion-summary"))return new object[]{Read("{'id':350,'name':'Yuumi'}")};
   if(path.EndsWith("gameflow-phase")){if(++reads>6)Owner.Stop=true;return "ChampSelect";}
   if(path.EndsWith("conversations"))return new object[]{Read("{'type':'championSelect','id':'draft@chat'}")};
   if(method=="POST"&&path.EndsWith("/messages")){Chats++;return null;}
   if(path.EndsWith("/lobby"))return Mode=="unknown"?null:Read("{'gameConfig':{'gameMode':'CLASSIC'}}");
   if(path.EndsWith("gameflow/v1/session")){
    if(Mode=="unknown"||Mode=="lobby")return null;
    if(Mode=="classic")return Read("{'gameData':{'queue':{'gameMode':'CLASSIC'}}}");
    return Read("{'gameData':{'queue':{'gameMode':'PRACTICETOOL'}}}");
   }
   if(path==Engine.Session){
    var s=Read("{'gameId':0,'localPlayerCellId':0,'myTeam':[{'cellId':0}],'timer':{'phase':'BAN_PICK'},'actions':[[{'id':0,'type':'pick','actorCellId':0,'isInProgress':true}]]}");
    if(Count>0){var a=Engine.Actions(s)[0];a["completed"]=true;a["championId"]=350;}return s;
   }
   if(path.EndsWith("pickable-champion-ids"))return new object[]{350};
   if(method=="PATCH"&&path.EndsWith("/actions/0")&&Read(body).B("completed")&&Read(body).N("championId")==350)Count++;
   return null;
  }
 }
 static IEnumerable<Control> All(Control c){return c.Controls.Cast<Control>().SelectMany(a=>new[]{a}.Concat(All(a)));}
 static void ReceiveOnlyTest(){
  var mock=new DraftMock{ReceiveOnly=true};
  var c=new Settings{Swap=1,AcceptFriends=true,Policy=1,Hover=false,Pick=false,Ban=false,Bans=new[]{"","",""}};
  var worker=new Worker{Config=c,Live=true,Connect=s=>mock,Log=s=>{},Paused=()=>{},Roster=a=>{},Duo=(now,last)=>{}};
  worker.Status=s=>{
   if(mock.Step==2&&worker.Config==c){
    var off=c.CopyForProfile();off.Swap=0;worker.Config=off;
   }
  };
  mock.Owner=worker;worker.Run();
  Check(mock.Outbound==0,"turn off mid-poll with premade first pick: zero requests");
  Check(mock.accepted.Count==2&&mock.accepted.Any(x=>x.EndsWith("/51/accept"))&&mock.accepted.Any(x=>x.EndsWith("/52/accept")),"accept only premade role and pick order");
 }
 static void PartyChecks(){
  var mock=new DraftMock{Trio=true};
  string[] current=null,previous=null;bool playing=false;
  var worker=new Worker{Config=new Settings{AcceptFriends=true,Policy=1,Swap=0},Live=true,Connect=s=>mock,Log=s=>{},Status=s=>{
   if(s.EndsWith("InProgress"))playing=current!=null&&current.Length==2&&previous==null;
  },Paused=()=>{},Roster=a=>{},Duo=(now,last)=>{current=now;previous=last;}};
  mock.Owner=worker;worker.Run();
  Check(playing,"live party visible without overwriting match history");
  Check(current==null&&previous!=null&&previous.SequenceEqual(new[]{"Demo#EUW","Second#TAG"}),"two premades retained at results");
  Check(mock.accepted.Count==2&&mock.accepted.Distinct().Count()==2,"both simultaneous requests sent once");
  var engine=new Engine();
  var self=Read("{'summonerId':10,'cellId':0,'puuid':'self-0000000000'}");
  var team=new List<D>{self};
  for(int n=1;n<=4;n++)team.Add(new D{{"summonerId",n+10},{"cellId",n},{"puuid","member-000000"+n},{"gameName","Player"+n},{"tagLine","EUW"}});
  var requests=Enumerable.Range(1,4).Select(n=>new D{{"id",n},{"state","RECEIVED"},{"cellId",n}}).ToArray();
  var session=new D{{"localPlayerCellId",0},{"myTeam",team.ToArray()},{"positionSwaps",requests},{"pickOrderSwaps",requests},{"trades",requests}};
  var strict=new Settings{AcceptFriends=true,Policy=2};
  for(int size=1;size<=5;size++){
   engine.Party(new D{{"localMember",self},{"members",team.Take(size).Reverse().ToArray()}});
   Check(engine.PartyNames.Length==size-1&&!engine.Trusted(self,strict),"exclude local player at size "+size);
   var jobs=engine.Incoming(session,strict).ToArray();
   Check(jobs.Count(j=>j.Path.EndsWith("/accept"))==3*(size-1),"all party request types at size "+size);
   Check(jobs.Count(j=>j.Path.EndsWith("/decline"))==(3*(5-size)),"identified outsiders at size "+size);
   var normal=engine.Incoming(session,new Settings{AcceptFriends=true,Policy=1}).ToArray();
   Check(normal.Length==2*(size-1)&&normal.All(j=>j.Path.EndsWith("/accept")&&!j.Path.Contains("/trades/")),"manual outsiders at size "+size);
   Check(!engine.Incoming(session,new Settings{AcceptFriends=true,Policy=0}).Any(),"manual setting at size "+size);
   Check(engine.Incoming(session,new Settings{AcceptFriends=true,Policy=3}).Count(j=>j.Path.EndsWith("/decline"))==12,"decline all at size "+size);
  }
  engine.Party(new D{{"localMember",self},{"members",new[]{self,team[1],team[1]}}});
  Check(!engine.HasPartner,"duplicate party identity blocked");
  engine.Party(new D{{"localMember",self},{"members",team.Skip(1).ToArray()}});
  Check(!engine.HasPartner,"missing local player blocked");
  engine.Party(new D{{"localMember",self},{"members",team.Take(3).ToArray()}});
  Check(engine.PartyNames.SequenceEqual(new[]{"Player1#EUW","Player2#EUW"}),"both Riot IDs in order");
  var anon=new D{{"cellId",3},{"summonerId",0},{"puuid",Guid.Empty.ToString()}};
  session["myTeam"]=new[]{self,team[1],team[2],anon};
  Check(engine.Incoming(session,strict).Count(j=>j.Path.EndsWith("/decline"))==3,"anonymous outsider after full trio match");
  session["myTeam"]=new[]{self,team[1],anon};
  Check(!engine.Incoming(session,strict).Any(j=>j.Path.EndsWith("/decline")),"unresolved trio member prevents decline");
  var bad=new D(team[1]);bad["summonerId"]=999;
  session["myTeam"]=new[]{self,bad,team[2],team[3]};
  Check(engine.Incoming(session,strict).All(j=>j.Path.EndsWith("/2/accept")),"conflicting ID never accepted or declined");
  var duplicate=new D(team[1]);duplicate["cellId"]=3;
  session["myTeam"]=new[]{self,team[1],team[2],duplicate};
  Check(!engine.Incoming(session,strict).Any(),"ambiguous team blocked");
  session["myTeam"]=new[]{self,team[1],team[2]};
  var pending=engine.Incoming(session,strict).ToArray();
  Check(pending.Length==6&&pending.All(j=>engine.Due(j,0,0))&&!pending.Any(j=>engine.Due(j,1,0)),"simultaneous jobs once each");
  engine.Party(null);
  Check(!engine.Incoming(session,strict).Any(),"no stale permissions");
 }
 class SearchClient:IClient {
  public string State="StrangerDodged",Phase="Lobby";
  public D Lobby=Read("{'partyId':'party','localMember':{'puuid':'a','isLeader':true},'members':[{'puuid':'a'}],'gameConfig':{'queueId':420},'canStartActivity':true}");
  public int starts,stops;
  public object Call(string path,string method="GET",string body=null){
   if(path=="/lol-gameflow/v1/gameflow-phase")return Phase;
   if(path=="/lol-gameflow/v1/session")return Read("{'gameDodge':{'state':'"+State+"','phase':'ChampSelect'}}");
   if(path=="/lol-lobby/v2/lobby")return Lobby;
   if(path!="/lol-lobby/v2/lobby/matchmaking/search")throw new Exception(path);
   if(method=="POST")starts++;else if(method=="DELETE")stops++;
   return null;
  }
 }
 static void QueueChecks(){
  Check(new Settings().QueueDelay==-1&&new Settings{RequeueMinutes=13}.QueueDelay==780,"old off and minutes migrate");
  foreach(int seconds in new[]{-1,0,10,20,61,3599}){
   var c=new SearchClient();var q=new Requeue();
   Action<string,long> tick=(phase,now)=>{c.Phase=phase;q.Tick(c,phase,c.Lobby,now,seconds,()=>true,s=>{});};
   tick("ReadyCheck",0);tick("ChampSelect",0);q.Draft();tick("Lobby",0);
   Check(c.starts==(seconds==0?1:0),"instant distinct from off "+seconds);
   if(seconds>0){tick("Lobby",seconds*1000-1);Check(c.starts==0,"no early search "+seconds);}
   tick("Lobby",3600000);tick("Lobby",3600001);
   Check(c.starts==(seconds<0?0:1),"single delayed start "+seconds);
  }
  var stale=new SearchClient();var qStale=new Requeue();
  qStale.Tick(stale,"Lobby",stale.Lobby,0,0,()=>true,x=>{});
  qStale.Tick(stale,"ChampSelect",null,10,0,()=>true,x=>{});
  qStale.Draft();qStale.Unclear(20,x=>{});
  var cancellation=qStale.Tick(stale,"Lobby",stale.Lobby,2800,0,()=>true,x=>{});
  Check(stale.starts==0&&cancellation.StartsWith("Neustart abgebrochen"),"prolonged invalid draft cannot restart");
  var excluded=new SearchClient();var qCustom=new Requeue();
  qCustom.Tick(excluded,"Lobby",excluded.Lobby,0,0,()=>true,x=>{});
  qCustom.Tick(excluded,"ChampSelect",null,10,0,()=>true,x=>{});
  qCustom.ExcludeDraft();
  qCustom.Tick(excluded,"Lobby",excluded.Lobby,100,0,()=>true,x=>{});
  Check(excluded.starts==0,"excluded solo draft cannot restart matchmaking");
  var running=new SearchClient{Phase="Matchmaking"};var instant=new Requeue();
  foreach(string p in new[]{"ReadyCheck","ChampSelect","Matchmaking","Lobby"}){
   instant.Tick(running,p,running.Lobby,1,0,()=>true,s=>{});if(p=="ChampSelect")instant.Draft();
  }
  Check(running.starts==0&&running.stops==0,"instant keeps automatic search running");
  var report=new SessionReport();report.Options(new Settings{Message="private",Folder="private",Picks=new[]{"private"}},true);
  try{new DiagnosticClient(running,report).Call("/lol-chat/v1/conversations/private/messages","POST","private");}catch{}
  var targetFile=Path.GetTempFileName();
  try{
   report.Save(targetFile);var content=File.ReadAllText(targetFile);
   Check(content.Contains("ERROR POST conversations")&&!content.Contains("private")&&content.Contains(Updates.Current),"saved diagnosis omits payloads, paths, profile values and messages");
  }finally{File.Delete(targetFile);}
  for(int n=0;n<5010;n++)report.Add("test");
  Check(report.Report().Contains("omitted=12"),"bounded report retains 5000 lines");
  foreach(string scenario in new[]{"normal","auto","party","unknown","leader","changed","queue","manual","cancel","pause","blocked","game","practice","lost","minute5","minute10","custom"}){
   var c=new SearchClient();var q=new Requeue();
   int delay=scenario=="minute5"?5:scenario=="minute10"?10:scenario=="custom"?7:1;
   Func<string,long,string> tick=(p,n)=>{c.Phase=p;return q.Tick(c,p,p=="ChampSelect"?null:c.Lobby,n,delay*60,()=>scenario!="pause"||n<delay*60000,s=>{});};
   if(scenario=="leader")c.Lobby.Obj("localMember")["isLeader"]=false;
   tick("ReadyCheck",0);tick("ChampSelect",0);if(scenario!="practice")q.Draft();
   if(scenario=="game")tick("InProgress",0);
   if(scenario=="party")c.State="PartyDodged";
   if(scenario=="unknown")c.State="Invalid";
   if(scenario=="lost")c.Lobby=null;
   bool auto=scenario=="auto";
   tick(auto?"Matchmaking":"Lobby",0);
   if(auto)tick("Matchmaking",100);
   tick("Lobby",1000);
   if(scenario=="changed")c.Lobby["partyId"]="new";
   if(scenario=="queue")c.Lobby.Obj("gameConfig")["queueId"]=440;
   if(scenario=="manual"||scenario=="cancel")tick("Matchmaking",2000);
   if(scenario=="blocked")c.Lobby["canStartActivity"]=false;
   bool ok=auto||scenario=="normal"||delay!=1;
   var msg=tick("Lobby",delay*60000-1);
   Check(c.starts==0&&(!ok||msg.EndsWith("00:01")),"wait until deadline "+scenario);
   tick("Lobby",delay*60000);tick("Lobby",delay*60000+1000);
   Check(c.starts==(ok?1:0)&&c.stops==(auto?1:0),"verified requeue "+scenario);
  }
 }
 static void OrderChecks(){
  QueueChecks();
  var mock=new DraftMock{Chain=true};
  var worker=new Worker{Config=new Settings{Swap=3,AcceptFriends=true,Policy=1,Pick=false,Hover=false},Live=true,Connect=s=>mock,Log=s=>{},Paused=()=>{},Roster=a=>{},Duo=(now,last)=>{},Status=s=>{}};
  mock.Owner=worker;worker.Run();
  Check(mock.requests.SequenceEqual(new[]{"2 "+Engine.Session+"/pick-order-swaps/51/request","5 "+Engine.Session+"/pick-order-swaps/52/request"}),"live simulation sends mate first and waits three polls for seat confirmation");

  var fill=new DraftMock{Chain=true,MidFill=true};
  var logs=new List<string>();
  var offRole=new Worker{Config=new Settings{Swap=3,AcceptFriends=true,Policy=2},Live=true,Connect=s=>fill,Log=logs.Add,Paused=()=>{},Roster=a=>{},Duo=(now,last)=>{},Status=s=>{}};
  fill.Owner=offRole;offRole.Run();
  Check(fill.Outbound==0&&logs.Count(l=>l=="Ausgehende Anfragen pausiert · Rollenfilter")==1,"support filled mid: no duo offer or first pick, one filter notice");
  Check(!logs.Any(l=>l.StartsWith("Auto-Ban")),"no misleading auto-ban on wrong lane");

  var draft=Read(@"{'localPlayerCellId':5,'timer':{'phase':'PLANNING'},
   'myTeam':[{'cellId':1,'summonerId':11},{'cellId':2,'summonerId':22},{'cellId':3,'summonerId':33},{'cellId':4,'summonerId':44},{'cellId':5,'summonerId':55}],
   'actions':[[{'type':'pick','actorCellId':1}],[{'type':'pick','actorCellId':7},{'type':'pick','actorCellId':8}],
   [{'type':'pick','actorCellId':2},{'type':'pick','actorCellId':3}],[{'type':'pick','actorCellId':4},{'type':'pick','actorCellId':5}]],
   'pickOrderSwaps':[{'id':41,'cellId':1,'state':'AVAILABLE'},{'id':42,'cellId':2,'state':'AVAILABLE'}],
   'positionSwaps':[{'id':51,'cellId':1,'state':'AVAILABLE'}]}");
  var team=draft.Rows("myTeam").ToArray();
  var e=new Engine();
  team[4]["assignedPosition"]="utility";
  var mode=new Settings{Swap=3};
  Check(!e.Plan(draft,mode).Any(),"duo mode needs an identified premade");
  var party=Read("{'localMember':{'summonerId':55},'members':[{'summonerId':55},{'summonerId':22}]}");
  e.Party(party);
  var paired=Engine.Actions(draft);
  paired[5]["actorCellId"]=5;paired[6]["actorCellId"]=4;
  Check(e.Plan(draft,mode).Single().Path.EndsWith("/42/request"),"first slot of final simultaneous round also offers last round to duo");
  paired[5]["actorCellId"]=4;paired[6]["actorCellId"]=5;
  var give=e.Plan(draft,mode).Single();
  Check(give.Path.EndsWith("/42/request")&&Worker.AllowedRequest(give,mode)&&!Worker.AllowedRequest(give,new Settings{Swap=1}),"last pick offered only to mate");
  Check(e.Due(give,0,0),"first request ready");e.SentSwap(give);
  Check(!e.Plan(draft,mode).Any(),"no follow-up on unchanged or declined request");
  foreach(int m in new[]{1,2,3}){
   var fresh=new Engine();fresh.Party(party);
   var config=new Settings{Swap=m};
   foreach(string role in new[]{"middle","top","bottom","jungle",""}){
    team[4]["assignedPosition"]=role;
    Check(!fresh.Plan(draft,config).Any(),"block off-role and unassigned requests "+m+" "+role);
   }
   team[4]["assignedPosition"]="middle";
   Check(fresh.Plan(draft,new Settings{Swap=m,Role=""}).Any(),"unrestricted profile still works "+m);
   team[4]["assignedPosition"]="utility";
   var original=fresh.Plan(draft,config).Single();fresh.Due(original,0,0);fresh.SentSwap(original,10);
   Check(!fresh.Plan(draft,config,5009).Any(),"retry waits "+m);
   var target=draft.Rows(m==2?"positionSwaps":"pickOrderSwaps").ElementAt(m==3?1:0);
   target["state"]="SENT";Check(!fresh.Plan(draft,config,5010).Any(),"no pending retry "+m);
   target["state"]="AVAILABLE";config.RetrySeconds=0;Check(!fresh.Plan(draft,config,6000).Any(),"retry disabled "+m);
   team[4]["assignedPosition"]="middle";config.RetrySeconds=5;
   Check(!fresh.Plan(draft,config,6000).Any(),"role change prevents retry "+m);
   team[4]["assignedPosition"]="utility";
   var retry=fresh.Plan(draft,config,6000).Single();
   Check(retry.Retry&&retry.Path==original.Path&&fresh.Due(retry,6000,0)&&!fresh.Plan(draft,config,20000).Any(),"only two attempts "+m);
  }
  var acts=Engine.Actions(draft);
  acts[3]["actorCellId"]=5;acts[6]["actorCellId"]=2;
  team[4]["assignedPosition"]="middle";
  Check(!e.Plan(draft,mode).Any(),"role mismatch blocks second leg of duo swap");
  team[4]["assignedPosition"]="utility";
  var first=e.Plan(draft,mode).Single();
  Check(first.Path.EndsWith("/41/request")&&e.Due(first,1,0),"confirmed mate last then request earlier pick");
  Check(!e.Plan(draft,mode).Any(),"no further duo request");
  e.Reset();acts[3]["actorCellId"]=2;acts[6]["actorCellId"]=5;
  e.Party(Read("{'localMember':{'summonerId':55},'members':[{'summonerId':55},{'summonerId':22},{'summonerId':33}]}"));
  Check(!e.Plan(draft,mode).Any(),"do not choose between multiple premades");
  e.Party(party);
  draft["actions"]=new object[]{new[]{acts[1]},new[]{acts[0],acts[3]},new[]{acts[4],acts[5]},new[]{acts[6]}};
  give=e.Plan(draft,mode).Single();e.Due(give,0,0);e.SentSwap(give);
  team[1]["assignedPosition"]="utility";team[2]["assignedPosition"]="utility";
  team[1]["summonerId"]=55;team[4]["summonerId"]=22;draft["localPlayerCellId"]=2;
  Check(!e.Plan(draft,mode).Any(),"same opening pair after seat change skips follow-up");
  e.Reset();
  Check(!e.Plan(draft,new Settings{Swap=1}).Any(),"second simultaneous pick never requests first");
  Check(e.Plan(draft,new Settings{Swap=2}).Single().Path.EndsWith("/51/request"),"role swap still independent");
  draft["localPlayerCellId"]=3;
  Check(e.Plan(draft,new Settings{Swap=1}).Single().Path.EndsWith("/41/request"),"later round still requests earlier pick");
  draft["localPlayerCellId"]=1;
  Check(!e.Plan(draft,new Settings{Swap=1}).Any(),"never request self");
  Check(!SettingsDefaultTray(), "existing tray users default to taskbar");
 }
 static bool SettingsDefaultTray(){return js.Deserialize<Settings>("{\"Tray\":true}").TrayOnly;}
 static void QualityChecks(){
  foreach(int index in new[]{-1,-2,4,99}){
   Check(Window.SwapInfo(new Settings{Policy=index}).EndsWith("Manuell"),"manual fallback for policy "+index);
  }
  Check(Window.SwapInfo(new Settings{Policy=-1,AcceptFriends=true}).EndsWith("Gruppe annehmen · Rest manuell"),"legacy group preference retained");
  var policy=new UpdatePolicy();
  var defaults=Settings.Load(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"new.json"));
  Check(defaults.Accept&&!defaults.Chat&&!defaults.EndChat&&defaults.Spell1==0&&defaults.Spell2==0&&defaults.QueueDelay==-1&&!defaults.BetaUpdates,"fresh defaults are stable and do not send chat or spells");
  Check(Updates.Source(Updates.PreviewName)!=Updates.Source(Updates.DownloadName),"separate immutable channel filenames");
  var malformed=new D(session);malformed["actions"]=new object[]{true};Check(!DraftGuard.Valid(malformed),"invalid action list blocked");
  var overlap=new D(session);overlap["myTeam"]=new[]{Read("{'cellId':2}"),Read("{'cellId':2}")};Check(!DraftGuard.Valid(overlap),"duplicate player cell blocked");
  var now=DateTime.UtcNow;
  Check(policy.Finish(false,now)==1800000&&policy.Finish(false,now)==3600000&&policy.Finish(false,now)==7200000&&policy.Finish(false,now)==7200000,"bounded failure backoff");
  Check(policy.Finish(true,now)==900000&&!policy.CanOpen(now.AddSeconds(59))&&policy.CanOpen(now.AddMinutes(1)),"15 minute reset and one minute page cache");
  var m=Read("{'version':'1.14.0','beta':{'version':'1.15.0','sha256':'test'},'preview':true}");
  Check(!UpdatePolicy.Choose(m,false).B("preview")&&UpdatePolicy.Choose(m,false).S("version")=="1.14.0","stable ignores preview");
  Check(UpdatePolicy.Choose(m,true).B("preview")&&UpdatePolicy.Choose(m,true).S("version")=="1.15.0","beta accepts newer candidate");
  m["version"]="1.15.1";Check(!UpdatePolicy.Choose(m,true).B("preview"),"stable supersedes stale beta");
  Check(DraftGuard.Valid(session),"valid planning data");
  foreach(string key in new[]{"gameId","timer","myTeam","actions","localPlayerCellId"}){
   var copy=new D(session);copy.Remove(key);Check(!DraftGuard.Valid(copy),"missing draft field "+key);
  }
  var bad=new D(session);bad["timer"]=Read("{'phase':'unexpected'}");Check(!DraftGuard.Valid(bad),"unknown draft phase");
  foreach(var sample in new[]{"C:"+Path.DirectorySeparatorChar+"Users"+(char)92+"private","Bearer secret","player#123","https://example.test","private@example.com","payload {private}","token:secret","fake\nentry","fake\tentry","fake\0entry"}){
   var log=new SessionReport();log.Add(sample);Check(log.Report().Contains("[redacted]")&&!log.Report().Contains(sample),"redact sensitive diagnostic");
  }
  foreach(var row in new[]{"Test|Missing","{0}|{0}|{0}|{0}|{0}|{0}|{0}{0}","{0}|b|c|d|e|f|g","a| |c|d|e|f|g"}){
   bool invalid=false;try{Window.TranslationRow(row);}catch(InvalidDataException){invalid=true;}
   Check(invalid,"reject malformed localization row");
  }
 }
 static Settings Example(){
   return new Settings{Accept=false,AcceptFriends=true,Hover=true,Pick=true,Ban=true,Picks=new[]{"Yuumi","",""},Bans=new[]{"Leona","",""}};
 }
 [STAThread] static void Main(){
  RecoveryTests();QualityChecks();
  var names15=new[]{"Yuumi","Leona"};
  Check(ProfileCheck.Inspect(new Settings(),new[]{""},names15)==ProfileIssue.None,"empty slots allowed");
  Check(ProfileCheck.Inspect(new Settings(),new[]{"Yuumi","Yuu-mi"},names15)==ProfileIssue.Duplicate,"duplicate editor selection");
  Check(ProfileCheck.Inspect(new Settings(),new[]{"Yumi"},names15)==ProfileIssue.Champion,"unfinished editor selection");
  Check(ProfileCheck.Inspect(new Settings{Folder=" "},names15,names15)==ProfileIssue.Folder,"empty folder");
  Check(ProfileCheck.Inspect(new Settings{Chat=true,Message=" "},names15,names15)==ProfileIssue.Chat,"missing draft message");
  Check(ProfileCheck.Inspect(new Settings{EndChat=true},names15,names15)==ProfileIssue.Chat,"missing end message");
  Check(ProfileCheck.Inspect(new Settings{Spell1=4,Spell2=4},names15,names15)==ProfileIssue.Spells,"duplicate spells");
  Check(ProfileCheck.Inspect(new Settings{Spell1=3,Spell2=7},names15,names15)==ProfileIssue.None,"support spells");
  OrderChecks();ReceiveOnlyTest();PartyChecks();
  var e=new Engine{Names=new Dictionary<string,int>{{"Yuumi",1},{"Janna",2},{"Leona",3},{"Nautilus",4}},Picks=new HashSet<int>{1,2},Bans=new HashSet<int>{3,4}};
  var c=new Settings{Hover=true,Pick=true,Ban=true,AcceptFriends=true,Swap=0,Picks=new[]{"Yuumi","Janna",""},Bans=new[]{"Leona","Nautilus",""}};
  var a=Engine.Actions(session);
  Check(e.Plan(session,c).Single().Body.Contains("false"),"hover only");
  c.Swap=1;Check(e.Plan(session,c).Last().Path.EndsWith("pick-order-swaps/7/request"),"pick order");
  c.Swap=2;Check(e.Plan(session,c).Last().Path.EndsWith("position-swaps/8/request"),"first role");
  var roleJob=e.Plan(session,c).Last();
  c.Swap=1;var pickJob=e.Plan(session,c).Last();
  Check(Worker.AllowedRequest(pickJob,c)&&!Worker.AllowedRequest(roleJob,c),"explicit order only");
  c.Swap=2;Check(Worker.AllowedRequest(roleJob,c)&&!Worker.AllowedRequest(pickJob,c),"explicit role only");
  foreach(int mode in new[]{-1,0,4}){
   c.Swap=mode;
   Check(!e.Plan(session,c).Any(j=>j.Key=="swap")&&!Worker.AllowedRequest(pickJob,c)&&!Worker.AllowedRequest(roleJob,c),"off or invalid stops both requests "+mode);
  }
  Check(new Settings().Swap==0,"outgoing disabled by default");
  c.Swap=0;
  var order=session.Rows("pickOrderSwaps").First();var pos=session.Rows("positionSwaps").First();
  order["state"]="RECEIVED";pos["state"]="RECEIVED";
  Check(!e.Incoming(session,c).Any(),"unknown skipped");
  session.Rows("myTeam").First()["puuid"]="friend-1234567";e.Party(Read("{'localMember':{'summonerId':1},'members':[{'summonerId':1},{'summonerId':2,'puuid':'friend-1234567'}]}"));
  Check(e.Incoming(session,c).First().Path.EndsWith("pick-order-swaps/7/accept"),"friend pick accept");
  Check(e.Incoming(session,c).Last().Path.EndsWith("position-swaps/8/accept"),"friend role accept");
  var inc=e.Incoming(session,c).First();Check(e.Due(inc,0,0)&&!e.Due(inc,1,0),"one acceptance per request");
  order["state"]="AVAILABLE";pos["state"]="AVAILABLE";Check(!e.Incoming(session,c).Any(),"no incoming");
  order["state"]="RECEIVED";Check(e.Due(e.Incoming(session,c).First(),2,0),"next request same friend");
  order["state"]="AVAILABLE";
  ((D)session["timer"])["phase"]="BAN_PICK";a[0]["isInProgress"]=true;
  var job=e.Plan(session,c).Single();
  Check(job.Champ==4&&job.Body.Contains("true"),"protected ban and completion");
  Check(!e.Due(job,0,50)&&e.Due(job,50,50)&&!e.Due(job,60,50),"delay and no repeat");
  a[0]["completed"]=true;a[0]["championId"]=1;
  Check(!e.Plan(session,c).Any(),"wait for turn");a[2]["isInProgress"]=true;
  Check(e.Plan(session,c).Single().Champ==2,"backup pick");
  c.Role="top";Check(!e.Plan(session,c).Any(),"role filter");
  var solo=Read(@"{'localPlayerCellId':0,'myTeam':[{'cellId':0,'assignedPosition':''}],'timer':{'phase':'BAN_PICK'},'actions':[[{'id':0,'actorCellId':0,'type':'pick','isInProgress':true}]]}");
  Check(!e.Plan(solo,Example()).Any(),"missing role outside practice");
  e.Practice=Engine.IsPractice(Read("{'gameData':{'queue':{'gameMode':'PRACTICETOOL'}}}"));
  Check(e.Plan(solo,Example()).Single().Champ==1,"practice Yuumi");
  e.Picks.Clear();Check(e.Plan(solo,Example()).Single().Body.Contains("true"),"practice empty pool");
  Check(e.Queue(Read("{'state':'InProgress','playerResponse':'Accepted'}"))==null,"skip accepted");
  Check(e.Queue(Read("{'state':'InProgress','playerResponse':'Declined'}"))==null,"skip declined");
  Check(Updates.Source("version.json").AbsoluteUri=="https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/version.json","public manifest URL");
  var fresh=Updates.RequestUri("version.json");
  Check(fresh.AbsolutePath==Updates.Source("version.json").AbsolutePath&&fresh!=Updates.RequestUri("version.json"),"unique query for every manifest check");
  Check(Updates.RequestUri("DuoLink.exe",new string('a',64)).Query=="?sha256="+new string('a',64),"executable cache key matches digest");
  string revision=new string('a',40);
  Check(Updates.RevisionUri("version.json",revision).AbsolutePath.EndsWith("/"+revision+"/dist/version.json")&&Updates.RevisionUri("DuoLink.exe",revision).AbsolutePath.EndsWith("/"+revision+"/dist/DuoLink.exe"),"same revision for manifest and app");
  bool badRef=false;try{Updates.RevisionUri("DuoLink.exe","../main");}catch(ArgumentException){badRef=true;}Check(badRef,"reject invalid revision");
  bool refused=false;try{Updates.Source("../other.exe");}catch(ArgumentException){refused=true;}Check(refused,"reject unknown update path");
  PausedWakeTest();
  SlowStatusRecovery();
  CatalogRecovery();
  var faulty=new DraftMock{ReceiveOnly=true,Faults=true};
  var retryLog=new List<string>();
  var recover=new Worker{Live=true,Config=new Settings{AcceptFriends=true,Policy=1},Log=retryLog.Add,Status=x=>{},Roster=x=>{},Connect=x=>faulty,Paused=()=>{}};
  faulty.Owner=recover;recover.Run();
  Check(recover.Live&&faulty.Rejected==1,"expired role swap does not pause or repeat after a read timeout");
  Check(faulty.accepted.Count==1&&faulty.accepted[0].EndsWith("/51/accept"),"later incoming request processed after recovery");
  var blocked=new DraftMock{Protected=true};
  int warnings=0;
  var warningWorker=new Worker{Live=true,Config=Example(),Log=x=>{},Status=x=>{},Roster=x=>{},Connect=x=>blocked,Paused=()=>{},Warn=x=>warnings++};
  blocked.Owner=warningWorker;warningWorker.Run();
  Check(warnings==1&&blocked.Selected==0,"protected ban warns once without overriding teammate");
  Check(Window.codes.Select(Updates.FailureText).Distinct().Count()==7,"localized updater fallback for all languages");
  var closed=new Worker();closed.Shutdown();Check(!closed.Live&&closed.Stop,"shutdown disables future work");
  var t=new Tests();t.Sim(true,false,false,1);t.Sim(false,false,false,0);t.Sim(true,true,false,1);t.Sim(true,false,true,0);
  var group=Read("{'localMember':{'puuid':'self-1234567'},'members':[{'puuid':'self-1234567'},{'puuid':'friend-1234567'}]}");
  var sender=Read("{'puuid':'friend-1234567'}");var duo=Example();e.Party(null);

  Check(!e.Trusted(sender,duo),"friend outside party blocked");
  e.Party(group);Check(e.Trusted(sender,duo),"selected duo");
  Check(!e.Trusted(Read("{'puuid':'another-1234567'}"),duo),"other friend blocked");
  duo.AcceptFriends=false;Check(!e.Trusted(sender,duo),"manual mode");duo.AcceptFriends=true;
  Check(e.Trusted(sender,duo),"any current duo option");
  e.Party(null);Check(!e.Trusted(sender,duo),"no party blocked");
  e.Party(Read("{'localMember':{'summonerId':11},'members':[{'summonerId':11},{'summonerId':22,'gameName':'Demo'}]}"));
  Check(e.Trusted(Read("{'summonerId':22}"),duo)&&e.PartnerName=="Demo","automatic duo via summoner id");
  Check(!e.Trusted(Read("{'summonerId':0}"),duo),"missing ID");
  e.Party(Read("{'localMember':{'summonerId':11},'members':[{'summonerId':11},{'summonerId':22},{'summonerId':33}]}"));
  Check(e.PartyNames.Length==2&&e.Trusted(Read("{'summonerId':33}"),duo),"trio detects both partners");
  e.Party(group);e.Party(Read("{'localMember':{'summonerId':11},'members':[{'summonerId':11}]}"));
  Check(!e.HasPartner,"solo clears partner");
  e.Party(group);e.Party(Read("{'localMember':{'puuid':'self-1234567'},'members':[{'puuid':'other-1234567'},{'puuid':'self-1234567'}]}"));
  Check(!e.Trusted(sender,duo)&&e.Trusted(Read("{'puuid':'other-1234567'}"),duo),"change duo without configuration");
  string sandbox=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString())).FullName;
  string app=Path.Combine(sandbox,"DuoLink (1).exe"),src=Path.Combine(sandbox,"new"),bak=Path.Combine(sandbox,"previous");
  File.WriteAllText(app,"one");File.WriteAllText(src,"two");Updates.SwapFile(app,src,bak);
  Check(File.ReadAllText(app)=="two"&&File.ReadAllText(bak)=="one","update and backup with renamed executable");
  File.WriteAllText(src,"three");Updates.SwapFile(app,src,bak);
  Check(File.ReadAllText(app)=="three"&&File.ReadAllText(bak)=="two","second update replaces backup");
  Directory.Delete(sandbox,true);
  duo.Secondary="bottom";duo.OtherPicks[0]="Vayne";
  Check(duo.Picks[0]=="Yuumi","legacy secondary data isolated");
  duo.Spell1=4;duo.Spell2=14;Check(Read(Engine.Spells(duo,Read("{}")).Body).N("spell2Id")==14,"spells");
  duo.Spell2=4;Check(Engine.Spells(duo,Read("{}"))==null,"same spells skipped");
  var rooms=new object[]{Read("{'type':'championSelect','id':'draft@chat'}"),Read("{'type':'group','id':'other@chat'}")};
  duo.Message="hi team";Check(Engine.ChatJob(duo,session,rooms)==null,"chat off");
  duo.Chat=true;var chat=Engine.ChatJob(duo,session,rooms);
  Check(chat!=null&&chat.Path.Contains("draft")&&e.Due(chat,0,0)&&!e.Due(chat,1,0),"one draft message");
  Check(Engine.ChatJob(duo,session,rooms.Concat(rooms).ToArray())==null,"ambiguous room blocked");
  Check(Engine.ChatJob(duo,Read("{'chatDetails':{'multiUserChatId':'stale'}}"),rooms)==null,"wrong room blocked");
  var stats=Read("{'gameId':77,'multiUserChatId':'match77'}");
  var endRooms=new object[]{Read("{'id':'match77@post'}"),Read("{'id':'other@group'}")};
  duo.EndMessage="gg!";
  Check(Engine.EndChatJob(duo,"77",stats,endRooms)==null,"post-game default off");
  duo.EndChat=true;
  var end=Engine.EndChatJob(duo,"77",stats,endRooms);
  Check(end!=null&&end.Body.Contains("gg!")&&end.Path.Contains("match77")&&e.Due(end,1,0)&&!e.Due(end,2,0),"one post-game message");
  Check(Engine.EndChatJob(duo,"76",stats,endRooms)==null,"previous match blocked");
  Check(Engine.EndChatJob(duo,"77",stats,rooms)==null,"unrelated chat blocked");
  Check(Engine.EndChatJob(duo,"77",stats,endRooms.Concat(endRooms).ToArray())==null,"ambiguous post-game blocked");
  Check(!Updates.Valid(new byte[]{77,90,1},"000"),"mismatched hash blocked");
  byte[] testFile=File.ReadAllBytes(Application.ExecutablePath);
  using(var sha=System.Security.Cryptography.SHA256.Create())Check(Updates.Valid(testFile,BitConverter.ToString(sha.ComputeHash(testFile)).Replace("-","")),"matching hash");
  string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"test.json");
  var saved=new Settings{Language="TR",Swap=2};
  saved.Save(temp);new Settings().Save(temp);
  File.WriteAllText(temp,"null");
  Check(Settings.Load(temp).Language=="TR"&&Settings.Load(temp).Recovery!=null,"null settings recover previous language");
  Check(File.ReadAllText(temp+".invalid")=="null","corrupt file retained separately");
  Settings.Load(temp).Save(temp);
  Check(Settings.Load(temp+".bak").Language=="TR","first save after recovery preserves valid backup");
  new Settings{Language="GB"}.Save(temp);
  Check(Settings.Load(temp+".bak").Language=="TR"&&Settings.Load(temp).Language=="GB","normal backup rotation resumes");
  File.Delete(temp+".bak");
  File.WriteAllText(temp,"{\"Picks\":null}");
  Check(Settings.Load(temp).Picks.Length==3&&Settings.Load(temp).Recovery!=null,"null array safely rejected");
  var safe=Settings.Load(temp);
  Check(!safe.Accept&&!safe.Pick&&!safe.Ban&&!safe.Hover&&safe.Recovery=="Einstellungen ungültig","corrupt settings without backup start safely");
  File.Delete(temp+".invalid");File.Delete(temp);
  var freshSettings=Settings.Load(temp);
  Check(freshSettings.Accept&&!freshSettings.Pick&&!freshSettings.Hover&&!freshSettings.Ban&&!freshSettings.AcceptFriends&&freshSettings.Swap==0&&freshSettings.Delay.All(x=>x==0)&&freshSettings.Picks.Concat(freshSettings.Bans).All(String.IsNullOrEmpty),"clean install only accepts after start");
  Example().Save(temp);
  Window.TestFile(temp);
  var map=new Dictionary<string,int>();
  Worker.Register(map,Read("{'name':'Leona','id':89}"));Worker.Register(map,Read("{'name':'Leona','id':60089,'alias':'Jade_Leona'}"));
  Check(map["Leona"]==89,"base champion wins over variant");
  Worker.Register(map,Read("{'name':'Aatrox','id':60266}"));Worker.Register(map,Read("{'name':'Aatrox','id':266}"));
  Check(map["Aatrox"]==266,"base champion regardless of order");
  var full=Environment.GetEnvironmentVariable("DUOLINK_CATALOG");
  if(!String.IsNullOrEmpty(full)){
   foreach(var row in Data.Rows(js.DeserializeObject(File.ReadAllText(full))))Worker.Register(map,row);
   Check(map.Count==173&&map.Values.All(id=>id<60000)&&map["Janna"]==40,"16.24 champion catalog");
  }
  var list=new[]{"Aatrox","Ahri","Akali","Leona","Yuumi","Kai'Sa","Cho'Gath","Janna"};
  foreach(var pair in new[]{"yummi|Yuumi","aatrx|Aatrox","leona|Leona","loena|Leona","kaisa|Kai'Sa","cho gath|Cho'Gath","janan|Janna"}){
   var parts=pair.Split(new char[]{'|'});Check(Finder.Find(map.Count==173?map.Keys.ToArray():list,parts[0],new string[0]).First()==parts[1],"search "+parts[0]);
  }
  Check(!Finder.Find(list,"",new[]{"yuumi","Leona"}).Contains("Yuumi"),"exclude existing picks");
  Check(Window.DraftBusy("ChampSelect")&&Window.DraftBusy("ReadyCheck")&&!Window.DraftBusy("InProgress"),"update installation guard");
  var strict=new Settings{AcceptFriends=true,Policy=2};
  var trades=Read(@"{'localPlayerCellId':2,'myTeam':[{'cellId':1,'puuid':'friend-1234567'},{'cellId':3,'puuid':'other-12345678'}],
    'trades':[{'id':11,'cellId':1,'state':'RECEIVED'}],'positionSwaps':[{'id':12,'cellId':3,'state':'RECEIVED'}],
    'pickOrderSwaps':[{'id':13,'cellId':3,'state':'RECEIVED'}]}");
  var testDuo=new Engine();testDuo.Party(group);
  Check(testDuo.Incoming(trades,strict).Count(x=>x.Path.EndsWith("/decline"))==2,"decline non-duo role and order");
  Check(testDuo.Incoming(trades,strict).Any(x=>x.Path.EndsWith("trades/11/accept")),"strict accepts duo champion");
  Check(!testDuo.Incoming(trades,new Settings()).Any(),"legacy policy never trades champions");
  Check(new Engine().Incoming(trades,new Settings{AcceptFriends=true,Policy=3}).Count(x=>x.Path.EndsWith("/decline"))==3,"decline all");
  Check(!new Engine().Incoming(trades,strict).Any(),"unknown duo leaves decisions manual");
  trades.Rows("myTeam").Last().Remove("puuid");
  Check(testDuo.Incoming(trades,strict).Count(j=>j.Path.EndsWith("/decline"))==2,"hidden outsiders declined after mapping duo");
  Check(!testDuo.Incoming(trades,new Settings{AcceptFriends=true,Policy=1}).Any(),"manual policy leaves hidden outsiders alone");
  trades.Rows("myTeam").First().Remove("puuid");
  Check(!testDuo.Incoming(trades,strict).Any()&&testDuo.UnresolvedRequest,"hidden duo cannot be guessed");
  var offlineLog=new List<string>();string offlineStatus="";
  var offline=new Worker{Config=new Settings(),Log=offlineLog.Add,Duo=(nowGroup,priorGroup)=>{},Connect=path=>{throw new FileNotFoundException();}};
  offline.Status=messageText=>{offlineStatus=messageText;offline.Stop=true;};offline.Run();
  Check(offlineStatus=="Warte auf League …"&&offlineLog.Count==0,"closed League waits quietly");
  BanModeTest(false);BanModeTest(true);
  var sim=Read("{'timer':{'phase':'BAN'},'localPlayerCellId':2,'myTeam':[{'cellId':2,'assignedPosition':'utility'}],'actions':[[{'id':13,'actorCellId':2,'type':'ban'}]]}");
  var mal=new Engine{Names=new Dictionary<string,int>{{"Malphite",54}},Bans=new HashSet<int>{54}};
  var cfgBan=new Settings{Ban=false,Bans=new[]{"Malphite","",""}};
  Check(mal.Plan(sim,cfgBan).Single().Body.Contains("false"),"ban phase without progress property");
  var ba=Engine.Actions(sim).Single();ba["isInProgress"]=false;
  Check(!mal.Plan(sim,cfgBan).Any(),"inactive ban stays manual");
  ba["isInProgress"]=true;sim.Obj("timer")["phase"]="PLANNING";
  Check(!mal.Plan(sim,cfgBan).Any(),"no ban in planning");
  sim.Obj("timer")["phase"]="BAN_PICK";cfgBan.Bans=new[]{"","",""};
  Check(!mal.Plan(sim,cfgBan).Any(),"empty ban list disables preselection");
  Check(Engine.ResolveMode(null,Read("{'gameMode':'UNKNOWN'}"),Read("{'gameMode':55}"))==Engine.DraftMode.Unknown,"invalid mode stays unresolved");
  Check(Engine.ResolveMode(Read("{'gameMode':'CLASSIC'}"),Read("{'gameConfig':{'gameMode':'PRACTICE_TOOL'}}"))==Engine.DraftMode.Practice,"explicit practice overrides map mode");
  Check(Engine.ResolveMode(Read("{'gameData':{'queue':{'type':'CUSTOM_GAME'}}}"))==Engine.DraftMode.Unknown,"queue type alone is not a game mode");
  PracticeRun();
  SoloModeTest("classic","",1,1);
  SoloModeTest("classic","utility",0,1);
  SoloModeTest("lobby","",1,1);
  SoloModeTest("practice","utility",1,0);
  SoloModeTest("unknown","",0,0);
  BanTimeoutTest();
  BanTest(false,false,false);BanTest(false,true,false);BanTest(true,false,false);BanTest(false,false,true);
  Application.EnableVisualStyles();
  using(var f=new Window()){
   f.Show();Application.DoEvents();var controls=All(f).ToArray();
   var chooser=controls.OfType<ComboBox>().Single(x=>x.Name=="Language");Check(chooser.SelectedIndex==1,"default English");chooser.SelectedIndex=0;
   controls.OfType<TextBox>().First(b=>b.Text.Contains("League of Legends")).Text="  "+(char)34+"C:\\Riot Games\\League of Legends"+(char)34+"  ";
   controls.OfType<Button>().Single(b=>b.Text=="Start").PerformClick();
   Check(controls.OfType<ListBox>().Single().Items[0].ToString().Contains("Verbindung warten"),"Live offline returns without crash");
   controls.OfType<Button>().Single(b=>b.Text.StartsWith("Logs")).PerformClick();Application.DoEvents();
   var logbox=controls.OfType<ListBox>().Single();Check(logbox.Visible,"log tab");
   logbox.SelectedIndex=0;
   controls.OfType<Button>().Single(b=>b.Text=="Auswahl kopieren").PerformClick();
   Check(Clipboard.GetText().Contains("Verbindung warten")&&Clipboard.GetText().Contains(Updates.Current),"copy log selection with version");
   controls.OfType<Button>().Single(b=>b.Text=="Alles kopieren").PerformClick();
   Check(Clipboard.GetText().Contains("Pausiert"),"copy full log");
   controls.OfType<Button>().Single(b=>b.Text=="Draft").PerformClick();

   var spells=controls.OfType<ComboBox>().Where(x=>x.Items.Contains("Flash")&&x.DrawMode==DrawMode.OwnerDrawFixed).OrderBy(x=>x.Left).ToArray();
   Check(spells.Length==2&&spells.All(x=>x.Visible),"both spells on draft");
   spells[0].SelectedItem="Exhaust";spells[1].SelectedItem="Heal";
   Check(Settings.Load(temp).Spell1==3&&Settings.Load(temp).Spell2==7,"D exhaust F heal autosaved");
   controls.OfType<Button>().Single(x=>x.Text=="⇄").PerformClick();
   Check(Settings.Load(temp).Spell1==7&&Settings.Load(temp).Spell2==3,"reverse D and F");
   spells[0].SelectedItem="Exhaust";spells[1].SelectedItem="Flash";
   Check(Settings.Load(temp).Spell1==3&&Settings.Load(temp).Spell2==4,"D exhaust F flash");
   var button=controls.OfType<Button>().First(b=>b.Text.StartsWith("Einstellungen"));
   button.PerformClick();Application.DoEvents();
   Check(controls.Single(x=>x.Name=="WindowsStartup").Visible&&controls.Single(x=>x.Name=="Language").Visible,"startup and language under settings");
   int checks=0;
   f.TestManifest=()=>{System.Threading.Interlocked.Increment(ref checks);return new D{{"version",Updates.Current}};};
   var clock=(Timer)typeof(Window).GetField("timer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
   Check(clock.Enabled&&clock.Interval==900000,"automatic checks every 15 minutes");
   Action waitCheck=()=>{for(int n=0;n<100;n++){Application.DoEvents();if(controls.OfType<Button>().Any(b=>b.Text=="Jetzt prüfen"))return;System.Threading.Thread.Sleep(10);}};
   controls.OfType<Button>().Single(b=>b.Text=="Updates").PerformClick();
   waitCheck();
   Check(checks==1&&controls.Single(x=>x.Name=="OnlineVersion").Text.Contains(Updates.Current)&&controls.Single(x=>x.Name=="InstalledVersion").Text.Contains(Updates.Current),"opening updates fetches and shows online and installed versions");
   controls.OfType<Button>().Single(b=>b.Text=="Jetzt prüfen").PerformClick();waitCheck();
   Check(checks==2,"manual refresh issues a new check");
   typeof(Timer).GetMethod("OnTick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(clock,new object[]{EventArgs.Empty});
   waitCheck();Check(checks==3,"timer tick performs a background check without a checkbox");
   var liveWorker=(Worker)typeof(Window).GetField("worker",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
   liveWorker.Phase="ChampSelect";
   typeof(Timer).GetMethod("OnTick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(clock,new object[]{EventArgs.Empty});
   Check(checks==3&&clock.Interval==60000,"background checks deferred during draft");
   liveWorker.Phase="Lobby";
   var channel=controls.OfType<ComboBox>().Single(b=>b.Name=="UpdateChannel");
   Check(channel.SelectedIndex==0,"stable by default");
   channel.SelectedIndex=1;waitCheck();Check(Settings.Load(temp).BetaUpdates,"beta persists");
   channel.SelectedIndex=0;waitCheck();Check(!Settings.Load(temp).BetaUpdates,"return to stable persists");
   f.TestManifest=null;
   Check(!controls.OfType<CheckBox>().Any(x=>x.Text.Contains("Automatisch nach Updates suchen"))&&controls.OfType<Button>().Single(b=>b.Text=="Versionsverlauf").Visible,"no update checkbox and release history retained");
   var notes=(Panel)controls.Single(el=>el.Name=="PatchNotes");
   var noteBody=controls.Single(el=>el.Name=="PatchText");string originalNotes=noteBody.Text;
   var history=controls.OfType<Button>().Single(b=>b.Text=="Versionsverlauf");
   var originalBounds=history.Bounds;
   noteBody.Text=String.Join("\r\n",Enumerable.Repeat(originalNotes,20));Application.DoEvents();
   Check(notes.VerticalScroll.Visible&&history.Bounds==originalBounds&&notes.Bottom<history.Top,"long notes scroll inside the panel with fixed history button");
   noteBody.Text=originalNotes;Application.DoEvents();
   controls.OfType<Button>().Single(b=>b.Text=="Queue").PerformClick();
   Check(controls.Single(x=>x.Name=="Requeue").Visible&&controls.Single(x=>x.Name=="Delay4").Visible&&!controls.Single(x=>x.Name=="WindowsStartup").Visible,"queue timings grouped away from Windows");
   controls.OfType<Button>().Single(b=>b.Text=="Chat").PerformClick();
   Check(controls.OfType<TextBox>().Count(b=>b.Visible&&b.MaxLength==200)==2,"chat page");
   controls.OfType<Button>().Single(b=>b.Text=="Gruppe && Tausch").PerformClick();
   Check(controls.OfType<ComboBox>().Any(b=>b.Visible&&b.Items.Contains("First Pick anfragen")),"duo page");
   controls.OfType<Button>().Single(b=>b.Text=="Timing").PerformClick();

   Check(!controls.Any(x=>x.Text=="Hauptrolle"||x.Text.Contains("Zweitrolle")),"no redundant role inputs");
   var ts=controls.OfType<TrackBar>().ToArray();Check(ts.Count(x=>x.Visible)==4,"timing panel");
   ts.Single(x=>x.Name=="Delay0").Value=3;controls.OfType<Button>().Single(b=>b.Text=="Draft").PerformClick();
   Check(controls.OfType<TextBox>().Where(x=>x.MaxLength==35).All(x=>x.Parent.Height>=44),"larger champion fields");
   Check(controls.OfType<Button>().Where(x=>x.Visible).All(x=>x.Height>=44),"large click targets");
   Check(!controls.OfType<ComboBox>().Any(b=>b.Visible&&b.Items.Contains("First Pick anfragen")),"draft separated from swaps");
   var sticky=controls.OfType<Button>().Single(b=>b.Text=="Start");
   var profile=controls.OfType<ComboBox>().Single(b=>b.Name=="ProfileSelector");
   foreach(string tab in new[]{"Gruppe && Tausch","Timing","Einstellungen","Chat","Design","Logs","Queue","Updates","Draft"}){
    controls.OfType<Button>().Single(x=>x.Text==tab).PerformClick();
    Check(profile.Visible&&sticky.Visible&&controls.OfType<CheckBox>().Single(x=>x.Text.Contains("Auto-Accept")).Visible,"fixed controls on "+tab);
   }
   var sections=(Dictionary<Panel,Button>)typeof(Window).GetField("navigation",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
   Check(sections.Count==9&&sections.Values.All(b=>b.Bottom<=b.Parent.ClientSize.Height&&!sections.Values.Any(other=>other!=b&&b.Bounds.IntersectsWith(other.Bounds))),"nine navigation targets fit the sidebar");
   var ac=controls.OfType<CheckBox>().Single(x=>x.Text.Contains("Auto-Accept"));Check(!ac.Checked,"existing auto accept preference preserved");ac.Checked=true;
   var s=Settings.Load(temp);
   Check(s.Folder==@"C:\Riot Games\League of Legends","trim quotes");
   Check(s.Accept&&s.Delay[0]==150,"save and reload");
   var worker=(Worker)typeof(Window).GetField("worker",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
   Check(f.HealthValues()[1].EndsWith("Mitgeliefert"),"bundled champion source");
   worker.Connected=true;
   Check(controls.OfType<PictureBox>().Count()==6,"six champion slots have portraits");
   Check(controls.OfType<TextBox>().Count(x=>x.MaxLength==35)==6,"custom search boxes");
   var icons=Environment.GetEnvironmentVariable("DUOLINK_TEST_ICONS");
   if(!string.IsNullOrEmpty(icons)){
    worker.Portrait("Yuumi",File.ReadAllBytes(Path.Combine(icons,"icon350.png")));
    worker.Portrait("Leona",File.ReadAllBytes(Path.Combine(icons,"icon89.png")));
    worker.Portrait("Janna",File.ReadAllBytes(Path.Combine(icons,"icon40.png")));
    Application.DoEvents();
    Check(controls.OfType<PictureBox>().Count(x=>x.Image!=null)==2,"selected champion portraits");
   }
   worker.Roster(new[]{"Yuumi","Leona","Janna"});Application.DoEvents();
   Check(f.HealthValues()[1]=="3","client roster replaces bundled label");
   var toggle=controls.OfType<Button>().Single(b=>b.Text=="Start");
   toggle.PerformClick();Application.DoEvents();
   Check(worker.Live&&toggle.Text=="Pause","start without dialog");
   var outgoing=controls.OfType<ComboBox>().Single(b=>b.Items.Contains("First Pick anfragen"));
   var incoming=controls.OfType<ComboBox>().Single(b=>b.Items.Contains("Gruppe annehmen · Rest manuell"));
   Check(controls.OfType<ComboBox>().All(x=>x.DrawMode==DrawMode.OwnerDrawFixed),"all dropdowns use palette rendering");
   using(var image=new System.Drawing.Bitmap(400,28))
   using(var g=System.Drawing.Graphics.FromImage(image)){
    var draw=typeof(ComboBox).GetMethod("OnDrawItem",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    foreach(var choiceBox in new[]{outgoing,incoming}){
     Action<DrawItemState> paint=state=>draw.Invoke(choiceBox,new object[]{new DrawItemEventArgs(g,choiceBox.Font,new System.Drawing.Rectangle(0,0,400,28),1,state)});
     paint(DrawItemState.ComboBoxEdit|DrawItemState.Selected|DrawItemState.Focus);
     Check(image.GetPixel(395,14).ToArgb()==f.BackColor.ToArgb()&&image.GetPixel(1,14).ToArgb()!=f.BackColor.ToArgb(),"focused closed choice keeps app background and focus marker");
     paint(DrawItemState.Selected);
     Check(image.GetPixel(395,14).ToArgb()==System.Drawing.Color.FromArgb(191,169,255).ToArgb(),"open choice uses theme highlight");
    }
   }
   var activeSession=worker.Config.SessionKey;
   outgoing.SelectedIndex=3;Check(worker.Config.Swap==3&&Settings.Load(temp).Swap==3,"duo setting live and saved");
   outgoing.SelectedIndex=1;Check(worker.Config.Swap==1,"enable outgoing pick order while live");
   outgoing.SelectedIndex=0;
   Check(worker.Config.Swap==0&&worker.Config.Policy==1&&worker.Config.AcceptFriends&&Settings.Load(temp).Swap==0,"off applies immediately and survives save");
   incoming.SelectedIndex=0;Check(!worker.Config.AcceptFriends&&worker.Config.Swap==0,"incoming manual immediately");
   outgoing.SelectedIndex=2;Check(worker.Config.Swap==2&&!worker.Config.AcceptFriends,"role independent of incoming");
   outgoing.SelectedIndex=0;incoming.SelectedIndex=1;
   Check(worker.Live&&worker.Config.Swap==0&&worker.Config.AcceptFriends&&activeSession==worker.Config.SessionKey,"receive only without draft reset");
   var confirmBan=controls.OfType<CheckBox>().Single(x=>x.Text.Contains("Ban automatisch"));
   var original=worker.Config;
   confirmBan.Checked=false;
   Check(!worker.Config.Ban&&worker.Config.SessionKey==original.SessionKey,"uncheck while active without draft reset");
   confirmBan.Checked=true;
   Check(worker.Config.Ban&&worker.Config.SessionKey==original.SessionKey,"recheck while active without draft reset");
   Check(controls.OfType<Panel>().All(x=>x.Enabled)&&controls.OfType<ComboBox>().All(x=>x.Enabled),"panels and fields enabled in live mode");
   Check(controls.OfType<Label>().Where(x=>x.Visible).All(x=>x.Enabled),"labels enabled in live mode");
   var pop=controls.OfType<SuggestionPanel>().Single();
   var box=controls.OfType<TextBox>().First(x=>x.Text=="Yuumi");
   box.Focus();Application.DoEvents();
   Check(pop.Visible&&!pop.Names.Contains("Leona"),"suggestions open on focus and exclude bans");
   box.Text="yummi";Application.DoEvents();Check(pop.Names.First()=="Yuumi","live search with typo");
   pop.Choose(pop.Names[0]);Check(box.Text=="Yuumi"&&!pop.Visible,"confirmation canonicalizes spelling");
   var second=controls.OfType<TextBox>().First(x=>x.MaxLength==35&&x.Text==""&&x.Visible);
   second.Focus();second.Text="yuumi";toggle.Focus();Application.DoEvents();
   Check(second.Text=="","typed duplicate rejected");
   var install=controls.OfType<Button>().Single(x=>x.Text=="Aktualisieren");
   f.Offer(new D{{"version",Updates.Current}});
   Check(!install.Visible,"no install button when current");
   var binding=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;

   var helpKeys=(Dictionary<Control,string>)typeof(Window).GetField("helpKeys",binding).GetValue(f);
   var words=(Dictionary<string,string[]>)typeof(Window).GetField("words",binding).GetValue(f);
   var phases=(Dictionary<string,string>)typeof(Window).GetField("phases",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
   Check(words.Values.All(row=>row.Length==7&&row.All(v=>!String.IsNullOrWhiteSpace(v))),"seven complete text columns");
   Check(phases.Values.All(words.ContainsKey)&&helpKeys.Count>=20&&helpKeys.Values.All(words.ContainsKey),"phase and tooltip coverage");
   worker.Duo(new[]{"Demo#1","Demo#2","Demo#3","Demo#4"},new[]{"Demo#1","Demo#2"});Application.DoEvents();
   Check(controls.Single(x=>x.Name=="GroupCount0").Text=="4"&&controls.Single(x=>x.Name=="GroupCount1").Text=="2","current and previous group counts");
   var languages=controls.OfType<ComboBox>().Single(x=>x.Name=="Language");
   Check(languages.Items.Count==7,"seven supported languages");
   var message=controls.OfType<TextBox>().Single(x=>x.Name=="DraftMessage");message.Text="Erste Wahl · тест 🐱";
   var endText=controls.OfType<TextBox>().Single(x=>x.Name=="EndMessage");endText.Text="gg wp";
   controls.OfType<CheckBox>().Single(x=>x.Text.Trim()=="Nach dem Spiel").Checked=true;
   Check(Settings.Load(temp).EndChat&&Settings.Load(temp).EndMessage=="gg wp","save post-game message");
   var oldPolicy=Settings.Load(temp).Policy;
   foreach(int languageIndex in new[]{1,2,3,4,5,6,0}){
    languages.SelectedIndex=languageIndex;Application.DoEvents();
    var cfg=Settings.Load(temp);
    var logText=(string)typeof(Window).GetMethod("MessageText",binding).Invoke(f,new object[]{"Profil · Yuumi · Duo · pausiert"});
    Check(logText==words["Profil"][languageIndex]+" · Yuumi · Duo · "+words["pausiert"][languageIndex],"profile delimiters "+cfg.Language);
    Check(controls.Single(el=>el.Name=="SystemHealth").Text==words["Systemdiagnose"][languageIndex],"diagnostic button "+cfg.Language);
    using(var health=f.HealthDialog()){
     health.Show(f);Application.DoEvents();
     var rows=All(health).OfType<Label>().Where(l=>l.Name.StartsWith("Health")).ToArray();
     Check(rows.Length==6&&rows[0].Text==words["Verbunden"][languageIndex]&&rows[5].Text=="—","health rows "+cfg.Language);
     Check(All(health).OfType<Button>().Any(b=>b.Text==words["Diagnosebericht exportieren"][languageIndex]),"diagnostic export "+cfg.Language);
     Check(!rows.Any(l=>l.Text.Contains("тест")||l.Text.Contains("gg wp")),"private messages absent "+cfg.Language);
     health.Close();
    }
    Check(controls.OfType<ComboBox>().Single(b=>b.Name=="UpdateChannel").Items[0].ToString()==words["Stabil"][languageIndex],"localized channel "+cfg.Language);
    Check(controls.Single(el=>el.Name=="Overview").Text==words["Übersicht"][languageIndex],"overview button "+cfg.Language);
    Check(noteBody.Text.Contains(words["Weniger Anfragen während der Pause."][languageIndex])&&controls.Single(el=>el.Name=="RemoveProfile").AccessibleName==words["Profil löschen"][languageIndex],"patch notes and removal label "+cfg.Language);
    Check(outgoing.Items[3].ToString()==words["Last Pick fürs Duo → First Pick für mich"][languageIndex],"translated duo mode "+cfg.Language);
    Check(worker.Config.Swap==0&&worker.Config.Policy==1&&outgoing.SelectedIndex==0&&incoming.SelectedIndex==1,"receive only preserved "+cfg.Language);
    Check(controls.Single(x=>x.Name=="Member0_3").Text.EndsWith("Demo#4")&&controls.Single(x=>x.Name=="Member1_1").Text.EndsWith("Demo#2"),"preserve member names "+cfg.Language);
    Check(controls.OfType<ComboBox>().Single(b=>b.Items.Contains("Black Rose")).Items[6].ToString()==words["Dark Mode"][languageIndex],"translated dark palette "+cfg.Language);
    var blue=controls.OfType<Label>().Single(l=>l.Text==words["Blau"][languageIndex]);
    Check(!blue.Parent.Controls.Cast<Control>().Any(x=>x!=blue&&x.Bounds.IntersectsWith(blue.Bounds)),"blue label unobstructed "+cfg.Language);
    Check(helpKeys.All(h=>h.Key.AccessibleDescription==words[h.Value][languageIndex]),"accessibility language "+cfg.Language);
    var connection=controls.Single(x=>x.Name=="Connection");
    foreach(var phase in phases){
     worker.Status("Verbunden  /  "+phase.Key);Application.DoEvents();
     Check(connection.Text==words["Verbunden"][languageIndex]+" · "+words[phase.Value][languageIndex],"phase "+cfg.Language+" "+phase.Key);
    }
    worker.Status("Pick/Ban pausiert · Rolle: utility");Application.DoEvents();
    Check(connection.Text.EndsWith(words["Support"][languageIndex]),"support role "+cfg.Language);
    worker.Status("Practice Tool  /  BAN_PICK");Application.DoEvents();
    Check(connection.Text==words["Übungsmodus"][languageIndex]+" · "+words["Championauswahl"][languageIndex],"practice phase "+cfg.Language);
    worker.Status("Verbunden  /  FutureUnknown");Application.DoEvents();
    Check(connection.Text==words["Verbunden"][languageIndex],"unknown phase fallback "+cfg.Language);
    Check(!controls.OfType<Label>().Any(l=>helpKeys.Values.Any(k=>l.Text==words[k][languageIndex])),"help text removed "+cfg.Language);
    Check(controls.OfType<Button>().Any(b=>b.Text==new[]{"Versionsverlauf","Changelog","Sürüm geçmişi","Historique","Historial","История версий","Historia zmian"}[languageIndex])&&controls.OfType<Label>().Any(l=>l.Text.Contains(Updates.Current)&&l.Text!="Version "+Updates.Current),"localized release panel "+cfg.Language);
    Check(cfg.Language==Window.codes[languageIndex]&&cfg.Message==message.Text&&message.Text=="Erste Wahl · тест 🐱"&&cfg.Policy==oldPolicy&&worker.Live,"live language "+cfg.Language);
    Check(controls.OfType<Button>().Any(x=>x.Text==new[]{"Einstellungen","Settings","Ayarlar","Paramètres","Ajustes","Настройки","Ustawienia"}[languageIndex]),"menu "+cfg.Language);
   }
   Check(ac is AcceptToggle&&ac.Width>=220,"large auto-accept switch");
   Check(clock.Enabled,"automatic checks remain enabled after language and page changes");
   var installed=new Version(Updates.Current);
   var future=new Version(installed.Major,installed.Minor,installed.Build+1).ToString();
   f.Offer(new D{{"version","1.14.2"}});
   Check(!install.Visible,"older version cannot trigger downgrade");
   bool bad=false;try{f.Offer(new D{{"version",future},{"sha256",new string('z',64)}});}catch(IOException){bad=true;}
   Check(bad&&!install.Visible,"bad manifest ignored");
   f.Offer(new D{{"version",future},{"sha256",new string('a',64)}});
   Check(install.Visible&&worker.Live,"manual install offered in live mode");
   worker.Phase="ChampSelect";install.PerformClick();Check(worker.Live&&install.Enabled,"no update in draft");worker.Phase="InProgress";
   if(Environment.GetEnvironmentVariable("PD_CAPTURE")=="1"){
    if(map.Count==173){worker.Roster(map.Keys.ToArray());Application.DoEvents();}
    var photos=Environment.GetEnvironmentVariable("DUOLINK_PHOTOS");
    if(!String.IsNullOrEmpty(photos))foreach(var n in new[]{"Aatrox","Ahri","Akali","Akshan","Alistar","Ambessa"})worker.Portrait(n,File.ReadAllBytes(Path.Combine(photos,n+".png")));
    Application.DoEvents();second.Focus();Application.DoEvents();System.Threading.Thread.Sleep(2400);toggle.Focus();
   }
   second.Focus();Application.DoEvents();
   second.Text="janan";Application.DoEvents();
   typeof(SuggestionPanel).GetMethod("OnMouseDown",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(pop,new object[]{new MouseEventArgs(MouseButtons.Left,1,25,11,0)});
   Check(second.Text=="Janna"&&!pop.Visible,"select suggestion by click");
   second.Text="";toggle.Focus();Application.DoEvents();
   Check(second.Text=="","clear backup");
   ac.Checked=false;Check(worker.Config.Accept,"pending edits isolated");
   toggle.PerformClick();Check(controls.Single(x=>x.Name=="Recent").Text==""&&logbox.Items[0].ToString().Contains("Pausiert"),"pause in logs only");Check(!worker.Live&&toggle.Text=="Start","pause returns to Start");
   toggle.PerformClick();Check(worker.Live&&!worker.Config.Accept,"restart uses pending changes");
   toggle.PerformClick();
   Check(f.SetName("Only",true)&&!f.SetName("only",true),"create and prevent duplicate names");
   Check(Settings.Load(temp).Accept&&Settings.Load(temp).Picks.All(x=>x=="")&&!Settings.Load(temp).AcceptFriends,"blank profile accept only");
   Check(f.SetName("Yuumi only",false),"rename profile");
   toggle.PerformClick();Check(worker.Live,"no pick or ban required");
   var selector=controls.OfType<ComboBox>().Single(x=>x.Name=="ProfileSelector");
   Check(selector.DrawMode==DrawMode.OwnerDrawFixed&&selector.ItemHeight>=31,"profile cards");
   Check(selector.Items.Count==6,"all profiles in one dropdown");
   worker.Duo(new string[0],null);Application.DoEvents();
   Check(controls.Single(x=>x.Name=="GroupCount0").Text=="0"&&controls.Single(x=>x.Name=="Member0_3").Text=="","solo clears previous rows");
   selector.SelectedItem="Top";
   Check(!worker.Live&&Settings.Load(temp).Role=="top","switch pauses and loads top");
   selector.SelectedItem="Support";
   Check(Settings.Load(temp).Picks[0]=="Yuumi"&&Settings.Load(temp).Spell2==4,"support restores selection");
   Check(f.OverviewText().Contains("Yuumi")&&f.OverviewText().Contains("Flash"),"overview shows current champion and summoner spells");
   Check(f.SetName("Copy",true,true)&&Settings.Load(temp).Picks[0]=="Yuumi"&&Settings.Load(temp).Role=="utility","duplicate keeps support role and picks");
   Check(f.RemoveSelectedProfile(),"remove copy independently");selector.SelectedItem="Support";
   var remove=controls.Single(el=>el.Name=="RemoveProfile");
   for(int lane=0;lane<5;lane++){
    selector.SelectedIndex=lane;
    Check(!remove.Visible&&!f.RemoveSelectedProfile()&&selector.Items.Count==6,"protected standard lane "+lane);
   }
   for(int idx=0;idx<22;idx++)if(!f.SetName("Example "+idx,true))throw new Exception("long profile list");
   Check(selector.Items.Count==28&&selector.MaxDropDownItems==6&&!selector.IntegralHeight&&selector.DropDownHeight<=6*selector.ItemHeight+2,"28 profiles with six-row list");
   selector.SelectedItem="Example 12";toggle.PerformClick();
   Check(remove.Visible&&worker.Live&&f.RemoveSelectedProfile()&&!worker.Live,"remove selected custom profile and pause");
   var retained=Settings.Load(temp);
   Check(!retained.Titles.Contains("Example 12")&&retained.Titles[retained.SelectedProfile]=="Example 13"&&retained.Titles.Count==retained.Profiles.Count,"save adjacent selection and remove only named profile");
   selector.SelectedIndex=selector.Items.Count-1;
   Check(f.RemoveSelectedProfile()&&selector.Text=="Example 20","delete last entry selects previous");
   selector.SelectedItem="Support";
   Check(Settings.Load(temp).Picks[0]=="Yuumi"&&Settings.Load(temp).Spell2==4,"deletion preserves support picks and spells");
   controls.OfType<Button>().Single(x=>x.Text=="Design").PerformClick();
   var scheme=controls.OfType<ComboBox>().Single(x=>x.Items.Contains("Black Rose"));
   for(int j=0;j<5;j++){scheme.SelectedIndex=j;Check(Settings.Load(temp).Theme==j,"theme "+scheme.Text);}
   Check(!controls.OfType<Button>().Any(x=>x.Text=="Dark Mode"),"dark mode only in themes");
   scheme.SelectedIndex=6;
   Check(Settings.Load(temp).Theme==6&&f.BackColor.R==9,"dark mode palette");
   var input=controls.OfType<TextBox>().Single(x=>x.Name=="RGB0");
   input.Text="1234";Check(input.Text=="255"&&Settings.Load(temp).Custom[2].StartsWith("#FF"),"RGB cap and save");
   input.Text="-12";Check(input.Text=="0"&&Settings.Load(temp).Custom[2].StartsWith("#00"),"RGB minimum");
   input.Text="191";Check(Settings.Load(temp).Custom[2].StartsWith("#BF"),"RGB manual entry");
   var hex=controls.OfType<TextBox>().Single(x=>x.MaxLength==7);
   hex.Text="#123ABC";Check(Settings.Load(temp).Custom[2]=="#123ABC","custom hex saved");
   hex.Text="#ZZ0000";Check(Settings.Load(temp).Custom[2]=="#123ABC","ignore invalid hex");
   controls.OfType<TrackBar>().First(x=>x.Maximum==255).Value=255;
   Check(Settings.Load(temp).Custom[2]=="#FF3ABC","slider sync");
   var queueChoice=controls.OfType<ComboBox>().Single(b=>b.Name=="Requeue");
   Check(queueChoice.SelectedIndex==0,"requeue opt in");
   queueChoice.SelectedIndex=7;controls.OfType<NumericUpDown>().Single(n=>n.Name=="Minutes").Value=13;
   Check(Settings.Load(temp).QueueDelay==780,"save custom queue time");
   controls.OfType<NumericUpDown>().Single(n=>n.Name=="Seconds").Value=22;Check(Settings.Load(temp).QueueDelay==802,"combined minutes and seconds");
   queueChoice.SelectedIndex=1;Check(Settings.Load(temp).QueueDelay==0,"instant saved");
   queueChoice.SelectedIndex=0;Check(Settings.Load(temp).QueueDelay==-1,"off saved");
   Check(!f.diagnostics.Report().Contains("Yuumi only")&&!f.diagnostics.Report().Contains("Demo#")&&!f.diagnostics.Report().Contains("gg wp"),"UI export excludes names and chat");
   languages.SelectedIndex=5;
   using(var restored=new Window()){
    restored.Show();Application.DoEvents();
    Check(All(restored).OfType<ComboBox>().Single(x=>x.Name=="Language").SelectedIndex==5,"restore Russian");
    var reloaded=All(restored).OfType<ComboBox>().Single(el=>el.Name=="ProfileSelector");
    Check(reloaded.Items.Count==26&&!reloaded.Items.Contains("Example 12")&&!reloaded.Items.Contains("Example 21"),"deletions survive restart");
    Check(All(restored).OfType<ComboBox>().Any(x=>x.Items.Contains("Yuumi only")),"restart retains custom profiles");
    Check(All(restored).OfType<TextBox>().Any(x=>x.Text=="#FF3ABC"),"restart retains custom theme");
    var first=All(restored).OfType<TextBox>().First(x=>x.Text=="Yuumi");first.Focus();first.Text="yu";Application.DoEvents();
    var found=All(restored).OfType<SuggestionPanel>().Single();
    Check(found.Names.Contains("Yuumi")&&found.Names.Contains("Yunara"),"offline search yu shows both champions");
    first.Text="yuu";Check(found.Names.First()=="Yuumi","offline search yuu");
    first.Text="";Check(found.Names.Length==172&&found.Names.All(n=>found.Face(n)!=null),"173 offline icons minus occupied ban");
    Check(Engine.SpellNames.Skip(1).All(n=>found.Face(n)!=null),"all nine spell images");
    Check(All(restored).OfType<SuggestionPanel>().Single().Face("Exhaust")!=null,"embedded spell icons");
    restored.Close();
   }

   var tray=(NotifyIcon)typeof(Window).GetField("tray",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(f);
   using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset)){
    f.WatchOpen(wake);f.Hide();wake.Set();
    for(int k=0;k<100&&!f.Visible;k++){System.Threading.Thread.Sleep(10);Application.DoEvents();}
    Check(f.Visible&&f.ShowInTaskbar,"relaunch signal restores original window");
   }
   f.Hide();tray.ContextMenu.MenuItems[0].PerformClick();Application.DoEvents();Check(f.Visible&&tray.Visible,"tray restore");
   var quick=tray.ContextMenu.MenuItems[1];
   Check(quick.Text=="Запустить","tray paused offers start");
   quick.PerformClick();Check(worker.Live&&quick.Text=="Пауза","tray start switches to pause");
   f.WindowState=FormWindowState.Minimized;Application.DoEvents();
   Check(!f.IsDisposed&&tray.Visible&&worker.Live,"minimizing preserves live state and tray");
   f.OpenWindow();Application.DoEvents();
   Check(f.Visible&&worker.Live&&f.WindowState==FormWindowState.Normal,"restore leaves automation active");
   quick.PerformClick();Check(!worker.Live&&quick.Text=="Запустить","tray pause switches to start");
   s.Save(temp);Check(Settings.Load(temp).Accept,"replace existing settings");File.Delete(temp+".bak");File.Delete(temp);Directory.Delete(Path.GetDirectoryName(temp));
   tray.ContextMenu.MenuItems[2].PerformClick();Check(f.IsDisposed,"tray exit");
  }
 }
}
