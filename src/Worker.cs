using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;
public class Worker {
 public volatile Settings Config;
 public volatile bool Live,Stop,Connected;
 public volatile string Phase="";
 public static void Register(Dictionary<string,int> names,D row){
  int id=row.N("id");string name=row.S("name");
  if(id<=0||id>=60000||row.S("alias").StartsWith("Jade_",StringComparison.OrdinalIgnoreCase)||String.IsNullOrWhiteSpace(name))return;
  int old;
  if(!names.TryGetValue(name,out old)||id<old)names[name]=id;
 }
 public Action<string> Status,Log;
 public Action<string[]> Roster;
 public Action<string,byte[]> Portrait;
 volatile int generation;
 void LoadPortraits(IClient local,Dictionary<string,int> names){
  int token=++generation;
  if(Portrait==null)return;
  var first=Config.Picks.Concat(Config.Bans).Concat(Config.OtherPicks).ToArray();
  new Thread(()=>{
   foreach(var x in names.OrderByDescending(n=>first.Contains(n.Key)).ThenBy(n=>n.Key)){
    if(Stop||generation!=token)return;
    try{
     var bytes=local.Call("/lol-game-data/assets/v1/champion-icons/"+x.Value+".png") as byte[];
     if(bytes!=null&&bytes.Length>0&&!Stop&&generation==token)Portrait(x.Key,bytes);
    }catch{}
    Thread.Sleep(20);
   }
  }){IsBackground=true}.Start();
 }

 public Action Paused;
 Engine e=new Engine();
 IClient client;
 public Func<string,IClient> Connect=path=>new Client(path);
 System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 Dictionary<Job,long> pending=new Dictionary<Job,long>();
 public void Pause(){Live=false;Paused();}
 void Send(Job job,Settings c,int i,long now,bool live){
  if(Config!=c||live!=Live||Stop||!e.Due(job,now,i<0?0:c.Delay[i]))return;
  if(!live)return;
  try{
   if(!Live||Stop||Config!=c)return;
   client.Call(job.Path,job.Id>=0||job.Key=="spells"?"PATCH":"POST",job.Body);
   Log("Gesendet · "+job.Label);
   if(i==1||i==2)pending[job]=now;
  }catch(Exception ex){if(i==2){Log("Ban abgelehnt · "+job.Label+" · "+Problem(ex)+" · manuell prüfen");return;}if(job.Key=="chat"||job.Key=="spells"){Log(job.Label+" nicht bestätigt · manuell prüfen");return;}Log("Abgelehnt oder unterbrochen · "+job.Label+" · manuell prüfen");Pause();}
 }
 void Verify(D session,long now){
  foreach(var j in pending.Keys.ToArray()){
   var a=Engine.Actions(session).FirstOrDefault(x=>x.N("id")==j.Id);
   if(a.B("completed")&&a.N("championId")==j.Champ)Log("Bestätigt · "+j.Label);
   else if(j.Key.StartsWith("Ban")&&a.B("isInProgress")&&!a.B("completed")&&a.N("championId")==j.Champ&&now-pending[j]>=220&&Live&&
     e.Plan(session,Config.Profile(session.Rows("myTeam").FirstOrDefault(t=>t.N("cellId")==session.N("localPlayerCellId")).S("assignedPosition"),e.Practice)).Any(x=>x.Key==j.Key&&x.Champ==j.Champ)&&e.Done.Add("complete"+j.Id)){
    try{if(Live&&!Stop){client.Call(j.Path+"/complete","POST");Log("Ban nachbestätigt · "+j.Label);pending[j]=now;continue;}}
    catch{Log("Ban nicht bestätigt · bitte manuell prüfen");}
   }
   else if(now-pending[j]>1400)Log("Unbestätigt · "+j.Label+" · bitte prüfen");
   else continue;
   pending.Remove(j);
  }
 }
 HashSet<int> Pool(string key){
  var a=Data.Items(client.Call("/lol-champ-select/v1/"+key+"-champion-ids"));
  return new HashSet<int>(a.Select(x=>Convert.ToInt32(x)));
 }
 public Action<string,string> Duo;
 bool recordedDraft;
 string lastDuo="",lastDisplay=null,lastMatch="",draftDuo="",resolvedId="",resolvedName="";
 void ShowDuo(string phase=""){
  string current=e.HasPartner?e.PartnerName:"";
  if(phase=="ChampSelect"){draftDuo=current;recordedDraft=true;}
  if(phase=="InProgress"||phase=="GameStart"||phase=="Reconnect"){
   if(recordedDraft){lastMatch=draftDuo;recordedDraft=false;}
   current=lastMatch;
  }
  string value=current==""?"Kein eindeutiges Duo":current;
  string previous=lastMatch==""?"Noch kein Duo in dieser Sitzung":lastMatch;
  if((value!=lastDisplay||previous!=lastDuo)&&Duo!=null){lastDisplay=value;lastDuo=previous;Duo(value,previous);}
 }
 void LoadBans(){
  foreach(string url in new[]{"/lol-champ-select/v1/bannable-champion-ids","/lol-lobby-team-builder/champ-select/v1/bannable-champion-ids"}){
   try{
    var list=new HashSet<int>(Data.Items(client.Call(url)).Select(x=>Convert.ToInt32(x)).Where(x=>x>0));
    if(list.Count>0){e.Bans=list;return;}
   }catch{}
  }
  e.MissingBanList=true;
  Log("Banliste leer · prüfe Auswahl anhand des Drafts");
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
  string path=null,phase=""; long partyAt=-1,chatAt=-1;string sentGame=null;Settings old=null;bool wasLive=false;
  while(!Stop){
   var c=Config;bool live=Live;
   try{
    string step="League suchen";
    if(client==null||path!=c.Folder){
     recordedDraft=false;draftDuo=lastMatch=resolvedId=resolvedName="";e.Party(null);ShowDuo();reason=step;
     client=Connect(c.Folder);path=c.Folder;
     reason="Championliste";
     var names=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
     foreach(var t in Data.Rows(client.Call("/lol-game-data/assets/v1/champion-summary.json")))
      Register(names,t);
     if(names.Count==0){
      foreach(var t in Data.Rows(client.Call("/lol-champions/v1/owned-champions-minimal")))
       Register(names,t);
     }
     if(names.Count==0)throw new IOException();
     e.Names=names;Roster(names.Keys.OrderBy(n=>n).ToArray());LoadPortraits(client,names);
    }
    var now=clock.ElapsedMilliseconds;
    reason="Client-Status";
    string p=client.Call("/lol-gameflow/v1/gameflow-phase") as string;
    if(String.IsNullOrEmpty(p))throw new IOException();
    Phase=p;Connected=true;
    if(p!="ChampSelect")sentGame=null;
    if(p=="Lobby"||p=="Matchmaking"||p=="ReadyCheck"){
     draftDuo="";recordedDraft=false;
     if(now>partyAt||phase!=p){
      partyAt=now+1200;
      try{var lobby=client.Call("/lol-lobby/v2/lobby") as D;if(lobby!=null||p!="ReadyCheck")e.Party(lobby);}catch{e.Party(null);}
      if(e.HasPartner){
       if(resolvedId!=e.PartnerKey){resolvedId=e.PartnerKey;resolvedName="";}
       if(resolvedName==""&&p!="ReadyCheck"){e.ResolveName(client);if(e.PartnerName!="Zweiergruppe erkannt")resolvedName=e.PartnerName;}
       if(resolvedName!="")e.PartnerName=resolvedName;
      }
     }
    }else if(p!="ChampSelect")e.Party(null);
    ShowDuo(p);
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
       if(c.AcceptFriends&&c.Policy!=3&&!e.Practice)Log(e.HasPartner?"Duo · "+e.PartnerName:"Kein Duo erkannt · Swaps manuell");
      }
      Verify(s,now);
      var timer=s.Obj("timer").S("phase");
      var own=s.Rows("myTeam").FirstOrDefault(t=>t.N("cellId")==s.N("localPlayerCellId"));
      var profile=c.Profile(own.S("assignedPosition"),e.Practice);
      bool roleOk=e.Practice||profile.Role==""||profile.Role==own.S("assignedPosition");
      if(!roleOk)Status("Pick/Ban pausiert · Rolle: "+(own.S("assignedPosition")==""?"keine":own.S("assignedPosition")));
      if((c.AcceptFriends||c.Policy==3)&&!e.Practice){

       var incoming=e.Incoming(s,c).FirstOrDefault();
       if(incoming!=null){Send(incoming,c,-1,now,live);}
      }
      if(timer=="PLANNING"||timer=="BAN_PICK"||timer=="BAN"){
       reason="Champions prüfen";
       if(roleOk&&(c.Hover||c.Pick)&&e.Picks.Count==0)e.Picks=Pool("pickable");
       bool myBan=c.Ban&&timer!="PLANNING"&&Engine.Actions(s).Any(a=>a.N("actorCellId")==s.N("localPlayerCellId")&&a.S("type")=="ban"&&a.B("isInProgress")&&!a.B("completed"));
       if(myBan&&roleOk&&e.Bans.Count==0&&!e.MissingBanList)LoadBans();
       if(myBan&&!roleOk&&e.Done.Add("banrole"))Log("Ban pausiert · Rollenfilter");
       if(myBan&&roleOk&&!e.Plan(s,profile).Any(x=>x.Key.StartsWith("Ban"))&&e.Done.Add("banblocked"))Log("Ban übersprungen · Hover, eigene Auswahl oder nicht verfügbar");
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

    }
    Thread.Sleep(p=="ChampSelect"||p=="ReadyCheck"?130:p=="InProgress"?2000:320);
   }catch(Exception ex){
    Phase="";Connected=false;client=null;e.Party(null);ShowDuo();
    if(Live){Pause();Log("Verbindung verloren · Live pausiert");}
    Status(ex is FileNotFoundException||ex is DirectoryNotFoundException?"League offline · Ordner prüfen":reason+" · "+Problem(ex));Thread.Sleep(1800);
   }
  }
 }
}
