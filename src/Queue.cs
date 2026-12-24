using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using Microsoft.Win32;
using D=System.Collections.Generic.Dictionary<string,object>;

public partial class Settings {
 public int RetrySeconds=5,RequeueMinutes;
}

// Only arm for the party we observed entering a non-practice draft.
class Requeue {
 const string Lobby="/lol-lobby/v2/lobby",Search=Lobby+"/matchmaking/search";
 string group,previous="";
 bool armed,stopping;
 long due,stopUntil;
 public void Draft(){armed=group!=null;}
 static string Fingerprint(D lobby){
  var me=lobby.Obj("localMember");
  var cfg=lobby.Obj("gameConfig");
  if(!me.B("isLeader")||cfg.N("queueId")<=0||cfg.B("isCustomGame")||lobby.S("partyId")==""||me.S("puuid")=="")return null;
  var ids=lobby.Rows("members").Select(m=>m.S("puuid")).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
  if(!ids.Contains(me.S("puuid"))||ids.Contains("")||ids.Distinct().Count()!=ids.Length)return null;
  return lobby.S("partyId")+"|"+cfg.N("queueId")+"|"+me.S("puuid")+"|"+String.Join(",",ids);
 }
 public string Tick(IClient client,string phase,D lobby,long now,int minutes,Func<bool> active,Action<string> log){
  string last=previous;previous=phase;
  bool returned=armed&&last=="ChampSelect"&&(phase=="Lobby"||phase=="Matchmaking");
  if(phase!="ChampSelect")armed=false;
  try{
   if(returned){
    var dodge=(client.Call("/lol-gameflow/v1/session") as D).Obj("gameDodge");
    if(dodge.S("state")!="StrangerDodged"||dodge.S("phase")!="ChampSelect"||Fingerprint(lobby)!=group)return null;
    if(phase=="Matchmaking"){
     if(!active()||client.Call("/lol-gameflow/v1/gameflow-phase") as string!="Matchmaking"||!active())return null;
     client.Call(Search,"DELETE");stopping=true;stopUntil=now+5000;
    }
    due=now+minutes*60000L;log("Dodge erkannt · "+minutes+" min");
   }
   if(due==0){
    if(phase!="ChampSelect"&&(lobby!=null||last!=phase))group=Fingerprint(lobby);
    return null;
   }
   if(stopping&&phase=="Matchmaking"&&now<stopUntil)return "Spielsuche";
   stopping=false;
   if(phase!="Lobby"||(lobby!=null&&Fingerprint(lobby)!=group)){
    due=0;log("Neustart abgebrochen");return null;
   }
   if(now<due)return "Neue Suche in · "+TimeSpan.FromMilliseconds(due-now+999).ToString(@"mm\:ss");
   due=0;
   var current=client.Call(Lobby) as D;
   if(Fingerprint(current)!=group||!current.B("canStartActivity")||
      client.Call("/lol-gameflow/v1/gameflow-phase") as string!="Lobby"||!active()){
    log("Neustart abgebrochen");return null;
   }
   client.Call(Search,"POST");log("Spielsuche gestartet");
  }catch{due=0;stopping=false;log("Neustart fehlgeschlagen");}
  return null;
 }
}

public partial class Window {
 NumericUpDown retrySeconds,minutes;
 CheckBox retryEnabled;
 ComboBox requeue;
 int Retry {get{return retryEnabled.Checked?(int)retrySeconds.Value:0;}}
 int WaitMinutes {get{return requeue.SelectedIndex==4?(int)minutes.Value:new[]{0,1,5,10}[Math.Max(0,requeue.SelectedIndex)];}}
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
  int wait=initial.RequeueMinutes;
  int i=Array.IndexOf(new[]{0,1,5,10},wait);
  requeue=List(box,24,80,330,new[]{"Aus","1 min","5 min","10 min","Eigene Wartezeit"},i>=0?i:wait>0&&wait<=59?4:0);
  requeue.Name="Requeue";
  minutes=Number(box,400,79,1,59,wait);minutes.Name="Minutes";
  var unit=LabelAt(box,"min",523,70,130,44,Muted,12);
  Action change=()=>{
   if(loading)return;
   minutes.Visible=unit.Visible=requeue.SelectedIndex==4;
   if(worker.Live){var next=worker.Config.CopyForProfile();next.RequeueMinutes=WaitMinutes;worker.Config=next;}
   if(AutoSave())ShowSave("Automatisch gespeichert");
  };
  minutes.Visible=unit.Visible=requeue.SelectedIndex==4;
  minutes.ValueChanged+=(o,e)=>change();requeue.SelectedIndexChanged+=(o,e)=>change();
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
  }catch{box.Enabled=false;Log("Autostart nicht verfügbar");return;}
  box.Click+=(o,e)=>{
   try{using(var key=Registry.CurrentUser.CreateSubKey(path)){
    if(box.Checked)key.SetValue(name,command);else key.DeleteValue(name,false);
   }}catch{box.Checked=!box.Checked;Log("Autostart nicht verfügbar");}
  };
 }
}
