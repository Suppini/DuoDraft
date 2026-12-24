using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using Microsoft.Win32;
using D=System.Collections.Generic.Dictionary<string,object>;

public partial class Settings {
 public int RetrySeconds=5,RequeueMinutes;
 public int? RequeueSeconds;
 internal int QueueDelay {
  get{
   int delay=RequeueSeconds??(RequeueMinutes>0&&RequeueMinutes<=59?RequeueMinutes*60:-1);
   return delay>=0&&delay<3600?delay:-1;
  }
 }
}

// Only arm for the party we observed entering a non-practice draft.
class Requeue {
 const string Lobby="/lol-lobby/v2/lobby",Search=Lobby+"/matchmaking/search";
 string group,previous="";
 bool armed,stopping;
 long due=-1,stopUntil;
 public void Draft(){armed=group!=null;}
 static string Fingerprint(D lobby){
  var me=lobby.Obj("localMember");
  var cfg=lobby.Obj("gameConfig");
  if(!me.B("isLeader")||cfg.N("queueId")<=0||cfg.B("isCustomGame")||lobby.S("partyId")==""||me.S("puuid")=="")return null;
  var ids=lobby.Rows("members").Select(m=>m.S("puuid")).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
  if(!ids.Contains(me.S("puuid"))||ids.Contains("")||ids.Distinct().Count()!=ids.Length)return null;
  return lobby.S("partyId")+"|"+cfg.N("queueId")+"|"+me.S("puuid")+"|"+String.Join(",",ids);
 }
 public string Tick(IClient client,string phase,D lobby,long now,int seconds,Func<bool> active,Action<string> log,Action<string> trace=null){
  if(seconds<0||seconds>=3600)return null;
  string last=previous;previous=phase;
  bool returned=armed&&last=="ChampSelect"&&(phase=="Lobby"||phase=="Matchmaking");
  if(phase!="ChampSelect")armed=false;
  try{
   if(trace!=null&&last=="ChampSelect"&&last!=phase)trace("draft exit armed="+armed+" eligibleTransition="+returned);
   if(returned){
    var dodge=(client.Call("/lol-gameflow/v1/session") as D).Obj("gameDodge");
    if(trace!=null)trace("dodge external="+(dodge.S("state")=="StrangerDodged")+" inDraft="+(dodge.S("phase")=="ChampSelect")+" sameLobby="+(Fingerprint(lobby)==group));
    if(dodge.S("state")!="StrangerDodged"||dodge.S("phase")!="ChampSelect"||Fingerprint(lobby)!=group)return null;
    log("Dodge erkannt · "+seconds+" s");
    if(phase=="Matchmaking"){
     if(seconds==0){log("Spielsuche läuft bereits");return null;}
     if(!active()||client.Call("/lol-gameflow/v1/gameflow-phase") as string!="Matchmaking"||!active())return null;
     client.Call(Search,"DELETE");stopping=true;stopUntil=now+5000;
    }
    due=now+seconds*1000L;
   }
   if(due<0){
    if(phase!="ChampSelect"&&(lobby!=null||last!=phase))group=Fingerprint(lobby);
    return null;
   }
   if(stopping&&phase=="Matchmaking"&&now<stopUntil)return "Spielsuche";
   stopping=false;
   if(phase!="Lobby"||(lobby!=null&&Fingerprint(lobby)!=group)){
    due=-1;log("Neustart abgebrochen");return null;
   }
   if(now<due)return "Neue Suche in · "+TimeSpan.FromMilliseconds(due-now+999).ToString(@"mm\:ss");
   due=-1;
   var current=client.Call(Lobby) as D;
   if(trace!=null)trace("requeue deadline sameLobby="+(Fingerprint(current)==group)+" canStart="+current.B("canStartActivity"));
   if(Fingerprint(current)!=group||!current.B("canStartActivity")||
      client.Call("/lol-gameflow/v1/gameflow-phase") as string!="Lobby"||!active()){
    log("Neustart abgebrochen");return null;
   }
   client.Call(Search,"POST");log("Spielsuche gestartet");
  }catch{due=-1;stopping=false;log("Neustart fehlgeschlagen");}
  return null;
 }
}

public partial class Window {
 NumericUpDown retrySeconds,minutes,seconds;
 CheckBox retryEnabled;
 ComboBox requeue;
 int Retry {get{return retryEnabled.Checked?(int)retrySeconds.Value:0;}}
 static readonly int[] presets={-1,0,10,20,60,300,600};
 int WaitSeconds {get{return requeue.SelectedIndex==presets.Length?(int)(minutes.Value*60+seconds.Value):presets[Math.Max(0,requeue.SelectedIndex)];}}
 NumericUpDown Number(Control parent,int x,int y,int min,int max,int value){
  var n=Add(parent,new NumericUpDown(),x,y,107,34);
  n.Font=new Font("Segoe UI",13);n.BackColor=Bg;n.Minimum=min;n.Maximum=max;n.Value=Math.Max(min,Math.Min(max,value));return n;
 }
 void QueuePage(Panel page,Panel row,Settings initial){
  retryEnabled=Add(row,new CheckBox(),22,128,463,46,"  Zweite Anfrage nach");
  retryEnabled.Checked=initial.RetrySeconds>0;
  retrySeconds=Number(row,500,136,2,60,initial.RetrySeconds>0?initial.RetrySeconds:5);
  retrySeconds.Enabled=retryEnabled.Checked;
  LabelAt(row,"s",620,127,70,44,Muted,12);
  retryEnabled.CheckedChanged+=(o,e)=>{retrySeconds.Enabled=retryEnabled.Checked;ApplySwapControls();};
  retrySeconds.ValueChanged+=(o,e)=>ApplySwapControls();
  var box=CardAt(page,0,0,720,235);
  LabelAt(box,"Nach einem Dodge erneut suchen",24,15,670,45,Mint,14,true);
  int wait=initial.QueueDelay;
  int i=Array.IndexOf(presets,wait);
  requeue=List(box,24,80,330,new[]{"Aus","Sofort","10 s","20 s","1 min","5 min","10 min","Eigene Wartezeit"},i>=0?i:presets.Length);
  requeue.Name="Requeue";
  int custom=wait>0?wait:60;
  minutes=Number(box,372,79,0,59,custom/60);minutes.Name="Minutes";
  seconds=Number(box,545,79,0,59,custom%60);seconds.Name="Seconds";
  var minUnit=LabelAt(box,"min",486,70,53,44,Muted,12);
  var secUnit=LabelAt(box,"s",661,70,38,44,Muted,12);
  Action display=()=>minutes.Visible=seconds.Visible=minUnit.Visible=secUnit.Visible=requeue.SelectedIndex==presets.Length;
  Action change=()=>{
   if(loading||requeue.SelectedIndex<0)return;
   display();
   if(worker.Live){var next=worker.Config.CopyForProfile();next.RequeueSeconds=WaitSeconds;worker.Config=next;}
   if(AutoSave())ShowSave("Automatisch gespeichert");
  };
  display();
  seconds.ValueChanged+=(o,e)=>change();minutes.ValueChanged+=(o,e)=>change();requeue.SelectedIndexChanged+=(o,e)=>change();
  LabelAt(box,"Nur als Gruppenleiter bei einem Dodge außerhalb der Gruppe. Pause stoppt den Timer.",24,137,666,78,Muted,11);
  var win=CardAt(page,0,253,720,130);
  LabelAt(win,"Windows",24,10,660,40,Lilac,14,true);
  var startup=Add(win,new CheckBox(),24,56,670,52,"  Bei der Anmeldung minimiert und pausiert starten");
  BindStartup(startup);
 }
 void BindStartup(CheckBox box){
  const string path=@"Software\Microsoft\Windows\CurrentVersion\Run",name="Suppinis Auto Accept Tool";
  string command="\""+Application.ExecutablePath+"\" --minimized";
  if(testing||Environment.OSVersion.Platform!=PlatformID.Win32NT){box.Enabled=false;return;}
  try{
   using(var key=Registry.CurrentUser.OpenSubKey(path))box.Checked=key!=null&&String.Equals(key.GetValue(name) as string,command,StringComparison.OrdinalIgnoreCase);
  }catch(Exception ex){diagnostics.Error("startup read",ex);box.Enabled=false;Log("Autostart nicht verfügbar");return;}
  box.Click+=(o,e)=>{
   try{using(var key=Registry.CurrentUser.CreateSubKey(path)){
    if(box.Checked)key.SetValue(name,command);else key.DeleteValue(name,false);
   }}catch(Exception ex){diagnostics.Error("startup",ex);box.Checked=!box.Checked;Log("Autostart nicht verfügbar");}
  };
 }
}
