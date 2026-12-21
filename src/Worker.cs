using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;
public class Worker {
 public volatile Settings Config;
 public volatile bool Live,Stop,Connected;
 public Action<string> Status,Log;
 public Action<string[]> Roster;

 public Action Paused;
 Engine e=new Engine();
 IClient client;
 public Func<string,IClient> Connect=path=>new Client(path);
 System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 Dictionary<Job,long> pending=new Dictionary<Job,long>();
 public void Pause(){Live=false;Paused();}
 void Send(Job job,Settings c,int i,long now,bool live){
  if(Config!=c||live!=Live||Stop||!e.Due(job,now,i<0?0:c.Delay[i]))return;
  if(!live){Log("Vorschau · "+job.Label);return;}
  try{
   if(!Live||Stop||Config!=c)return;
   client.Call(job.Path,job.Id>=0||job.Key=="spells"?"PATCH":"POST",job.Body);
   Log("Gesendet · "+job.Label);
   if(i==1||i==2)pending[job]=now;
  }catch(Exception){if(job.Key=="chat"||job.Key=="spells"){Log(job.Label+" nicht bestätigt · manuell prüfen");return;}Log("Abgelehnt oder unterbrochen · "+job.Label+" · manuell prüfen");Pause();}
 }
 void Verify(D session,long now){
  foreach(var j in pending.Keys.ToArray()){
   var a=Engine.Actions(session).FirstOrDefault(x=>x.N("id")==j.Id);
   if(a.B("completed")&&a.N("championId")==j.Champ)Log("Bestätigt · "+j.Label);
   else if(now-pending[j]>1400)Log("Unbestätigt · "+j.Label+" · bitte prüfen");
   else continue;
   pending.Remove(j);
  }
 }
 HashSet<int> Pool(string key){
  var a=Data.Items(client.Call("/lol-champ-select/v1/"+key+"-champion-ids"));
  return new HashSet<int>(a.Select(x=>Convert.ToInt32(x)));
 }
 void RefreshFriends(){
  try{
   var rows=Data.Rows(client.Call("/lol-chat/v1/friends"));
   e.Tags.Clear();
   var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var f in rows)if(Engine.FriendId(f)!=""&&(f.S("subscription")==""||f.S("subscription")=="both")){
     ids.Add(Engine.FriendId(f));
     if(f.S("gameName")!=""&&f.S("gameTag")!="")e.Tags[Engine.FriendId(f)]=f.S("gameName")+"#"+f.S("gameTag");
    }
   e.Friends=ids;
  }catch{e.Friends.Clear();Log("Freunde nicht verfügbar · keine automatische Annahme");}
 }
 string reason="";
 static string Problem(Exception ex){
  var net=ex as System.Net.WebException;
  if(net!=null){
   var http=net.Response as System.Net.HttpWebResponse;
   return http==null?net.Status.ToString():"HTTP "+(int)http.StatusCode;
  }
  if(ex is FileNotFoundException||ex is DirectoryNotFoundException)return "League-Ordner oder lockfile fehlt";
  if(ex is UnauthorizedAccessException)return "Zugriff auf League-Ordner verweigert";
  return ex.GetType().Name;
 }
 public void Run(){
  string path=null,phase=""; long refresh=-1,partyAt=-1,chatAt=-1;string sentGame=null;Settings old=null;bool wasLive=false;
  while(!Stop){
   var c=Config;bool live=Live;
   try{
    string step="League suchen";
    if(client==null||path!=c.Folder){
     e.Partner="";e.Friends.Clear();reason=step;
     client=Connect(c.Folder);path=c.Folder;
     reason="Championliste";
     var names=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
     foreach(var t in Data.Rows(client.Call("/lol-game-data/assets/v1/champion-summary.json")))
      if(t.N("id")>0)names[t.S("name")]=t.N("id");
     if(names.Count==0){
      foreach(var t in Data.Rows(client.Call("/lol-champions/v1/owned-champions-minimal")))
       if(t.N("id")>0)names[t.S("name")]=t.N("id");
     }
     if(names.Count==0)throw new IOException();
     e.Names=names;Roster(names.Keys.OrderBy(n=>n).ToArray());refresh=-1;
    }
    var now=clock.ElapsedMilliseconds;
    reason="Client-Status";
    string p=client.Call("/lol-gameflow/v1/gameflow-phase") as string;
    if(String.IsNullOrEmpty(p))throw new IOException();
    Connected=true;
    if(p!="ChampSelect")sentGame=null;
    if(p=="Lobby"||p=="Matchmaking"||p=="ReadyCheck"){
     if(now>partyAt||phase!=p){
      partyAt=now+1200;
      try{var lobby=client.Call("/lol-lobby/v2/lobby") as D;if(lobby!=null||p!="ReadyCheck")e.Party(lobby);}catch{e.Partner="";}
     }
    }else if(p!="ChampSelect")e.Partner="";
    if(phase!=p||old!=c||wasLive!=live){
     e.Reset();pending.Clear();phase=p;old=c;wasLive=live;
    }
    Status("Verbunden  /  "+p);
    if(p=="ReadyCheck"&&c.Accept){
     var r=client.Call(Engine.Ready) as D;
     if(r.S("playerResponse")=="Accepted"&&e.Done.Add("confirmed"))Log("Queue angenommen");
     Send(e.Queue(r),c,4,now,live);
    }else if(p=="ChampSelect"){
     reason="Championauswahl";
     var s=client.Call(Engine.Session) as D;
     if(s!=null){
      if(e.Game!=s.S("gameId")){
       e.Reset();pending.Clear();e.Game=s.S("gameId");
       var flow=client.Call("/lol-gameflow/v1/session") as D;
       e.Practice=Engine.IsPractice(flow)||Engine.IsPractice(s);
       if(!e.Practice&&s.Rows("myTeam").Count()==1&&s.Rows("myTeam").First().S("assignedPosition")==""){
        var lobby=client.Call("/lol-lobby/v2/lobby") as D;
        e.Practice=Engine.IsPractice(lobby.Obj("gameConfig"));
       }
       if(e.Practice)Log("Practice Tool · Rollenfilter aus");
       if(c.AcceptFriends&&!e.Practice){RefreshFriends();Log("Freunde erkannt · "+e.Friends.Count);}
      }
      Verify(s,now);
      var timer=s.Obj("timer").S("phase");
      var own=s.Rows("myTeam").FirstOrDefault(t=>t.N("cellId")==s.N("localPlayerCellId"));
      var profile=c.Profile(own.S("assignedPosition"),e.Practice);
      bool roleOk=e.Practice||profile.Role==""||profile.Role==own.S("assignedPosition");
      if(!roleOk)Status("Pick/Ban pausiert · Rolle: "+(own.S("assignedPosition")==""?"keine":own.S("assignedPosition")));
      if(c.AcceptFriends&&!e.Practice){
       if(now>refresh){RefreshFriends();refresh=now+12000;}
       var incoming=e.Incoming(s,c).FirstOrDefault();
       if(incoming!=null){Send(incoming,c,-1,now,live);Thread.Sleep(130);continue;}
      }
      if(timer=="PLANNING"||timer=="BAN_PICK"){
       reason="Champions prüfen";
       if(roleOk&&(c.Hover||c.Pick)&&e.Picks.Count==0)e.Picks=Pool("pickable");
       if(roleOk&&c.Ban&&timer=="BAN_PICK"&&e.Bans.Count==0&&Engine.Actions(s).Any(a=>a.S("type")=="ban"&&a.B("isInProgress")))e.Bans=Pool("bannable");
       if(e.Practice)Status("Practice Tool  /  "+timer);
       foreach(var j in e.Plan(s,profile))Send(j,c,j.Key=="swap"?3:j.Key.StartsWith("Hover")?0:j.Key.StartsWith("Pick")?1:2,now,live);
      }
      if(roleOk)Send(Engine.Spells(c,own),c,-1,now,live);
      if(c.Chat&&!e.Practice&&sentGame!=e.Game&&!e.Done.Contains("chat")&&now>=chatAt){
       chatAt=now+500;
       try{
        var j=Engine.ChatJob(c,s,client.Call("/lol-chat/v1/conversations"));
        if(j!=null){Send(j,c,-1,now,live);if(live&&e.Done.Contains("chat"))sentGame=e.Game;}
       }catch{chatAt=now+3000;}
      }
     }
    }else if(now>refresh&&p!="ReadyCheck"&&p!="InProgress"&&c.AcceptFriends){
     refresh=now+20000;RefreshFriends();
    }
    Thread.Sleep(p=="ChampSelect"||p=="ReadyCheck"?130:p=="InProgress"?2000:320);
   }catch(Exception ex){
    Connected=false;client=null;
    if(Live){Pause();Log("Verbindung verloren · Live pausiert");}
    Status(reason+" · "+Problem(ex));Thread.Sleep(1800);
   }
  }
 }
}
