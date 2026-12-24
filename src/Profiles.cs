using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Settings {
 public Settings CopyForProfile(){var item=(Settings)MemberwiseClone();item.Profiles=null;item.Titles=null;item.Custom=null;return item;}
 public int Policy=-1,SelectedProfile,Theme;
 public string[] Custom;
 public List<string> Titles;
 public List<Settings> Profiles;
}
public partial class Window {
 const string Brand="Suppinis Auto Accept Tool";
 readonly string[] defaults={"Top","Jungle","Mid","ADC","Support"};
 readonly string[] lanes={"top","jungle","middle","bottom","utility"};
 List<Settings> profiles;
 List<string> titles;
 int selected;
 string ProfileRole {get{return selected<5?lanes[selected]:profiles[selected].Role??"";}}
 ComboBox customProfiles;
 Button rename,addProfile;
 bool exchanging;
 int PolicyIndex(Settings c){return c.Policy>=0&&c.Policy<=3?c.Policy:c.AcceptFriends?1:0;}
 Settings Empty(string roleName){
  return new Settings{Role=roleName,Picks=new[]{"","",""},Bans=new[]{"","",""},Accept=true,AcceptFriends=false,Swap=0};
 }
 void InitProfiles(){
  profiles=initial.Profiles;titles=initial.Titles;selected=initial.SelectedProfile;
  if(profiles==null||titles==null||profiles.Count<5||profiles.Count!=titles.Count||selected<0||selected>=titles.Count){
   titles=defaults.ToList();profiles=lanes.Select(Empty).ToList();selected=Array.IndexOf(lanes,initial.Role);
   if(selected<0){selected=5;titles.Add("Alle Rollen");profiles.Add(initial);}
   profiles[selected]=initial;
  }
  theme=Math.Max(0,Math.Min(6,initial.Theme));
  if(initial.Custom!=null&&initial.Custom.Length==5&&initial.Custom.All(ValidHex))custom=initial.Custom;
 }
 void Persist(Settings c){
  var copy=c.CopyForProfile();
  profiles[selected]=copy;
  c.Language=codes[lang];c.Profiles=profiles;c.Titles=titles;c.SelectedProfile=selected;c.Theme=theme;c.Custom=custom;
  c.Save(file);
 }
 int OutgoingMode {get{return swap.SelectedIndex>=1&&swap.SelectedIndex<=3?swap.SelectedIndex:0;}}
 int IncomingPolicy {get{return trust.SelectedIndex>=1&&trust.SelectedIndex<=3?trust.SelectedIndex:0;}}
 static string SwapInfo(Settings c){
  return "Ausgehende Anfrage · "+(c.Swap==1?"First Pick anfragen":c.Swap==2?"Rolle mit First Pick tauschen":c.Swap==3?"Last Pick fürs Duo → First Pick für mich":"Aus")+
   " · Eingehende Anfragen · "+new[]{"Manuell","Gruppe annehmen · Rest manuell","Gruppe annehmen · Rest ablehnen","Alle ablehnen"}[c.Policy];
 }
 void ApplySwapControls(){
  if(loading||events==null)return;
  // Publish a new snapshot before disk I/O. Jobs using the old snapshot
  // are rejected by Send without resetting the draft or its completed actions.
  if(worker.Live){
   var next=worker.Config.CopyForProfile();
   next.RetrySeconds=Retry;next.Swap=OutgoingMode;next.Policy=IncomingPolicy;next.AcceptFriends=next.Policy>0;
   worker.Config=next;
   Log(SwapInfo(next));
  }
  if(AutoSave()&&worker.Live)ShowSave("Tauschregeln aktiv");
 }
 bool AutoSave(){
  if(loading||events==null)return true;
  try{
   var c=Snapshot();Persist(c);
   if(!worker.Live){if(worker.Config==null||worker.Config.Folder!=c.Folder)worker.Config=c;ShowSave("Automatisch gespeichert");}
   else {
    var running=worker.Config;
    var bans=champs.Skip(3).Select(b=>values[b]).ToArray();
    if(running.Ban!=c.Ban||!running.Bans.SequenceEqual(bans)){
     var next=running.CopyForProfile();next.Bans=bans;next.Ban=c.Ban;
     worker.Config=next;
     Log(Worker.BanInfo(next));
     ShowSave("Ban-Einstellung aktiv");
    }else ShowSave("Gespeichert · aktiv nach Pause und Start");
   }
   return true;
  }catch(Exception ex){diagnostics.Error("save",ex);ShowSave("Speichern fehlgeschlagen · Ordner prüfen");Log("Speichern · "+ex.GetType().Name);return false;}
 }
 void BuildProfiles(){
  LabelAt(rail,"PROFIL",20,compact?80:95,180,25,Muted,9,true);
  customProfiles=List(rail,18,compact?109:124,185,titles.ToArray(),selected,true);
  customProfiles.Name="ProfileSelector";
  customProfiles.DrawMode=DrawMode.OwnerDrawFixed;
  customProfiles.ItemHeight=compact?31:36;
  customProfiles.DropDownWidth=294;customProfiles.MaxDropDownItems=7;
  customProfiles.Cursor=Cursors.Hand;
  customProfiles.DrawItem+=(o,e)=>{
   if(e.Index<0||e.Index>=customProfiles.Items.Count)return;
   bool closed=(e.State&DrawItemState.ComboBoxEdit)!=0;
   bool active=e.Index==selected,hot=!closed&&(e.State&DrawItemState.Selected)!=0;
   var r=e.Bounds;var g=e.Graphics;
   using(var baseBrush=new SolidBrush(Bg))g.FillRectangle(baseBrush,r);
   r.Inflate(-2,-2);
   var fill=hot?Mix(Card,Lilac,28):active?Mix(Card,Lilac,16):Card;
   using(var br=new SolidBrush(fill))g.FillRectangle(br,r);
   using(var pen=new Pen(active?Lilac:Mix(fill,Ink,16)))g.DrawRectangle(pen,r.X,r.Y,r.Width-1,r.Height-1);
   using(var br=new SolidBrush(active?Lilac:Muted))g.FillEllipse(br,r.Left+10,r.Top+r.Height/2-3,7,7);
   var format=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
   TextRenderer.DrawText(g,customProfiles.Items[e.Index].ToString(),Font,new Rectangle(r.Left+24,r.Top,r.Width-51,r.Height),Readable(Ink,fill),format);
   if(active)TextRenderer.DrawText(g,"✓",Font,new Rectangle(r.Right-24,r.Top,22,r.Height),Readable(Lilac,fill),format);
  };
  addProfile=Btn(rail,"+ Neu",18,compact?152:171,70,()=>NameDialog(true));
  rename=Btn(rail,"Name",96,compact?152:171,107,()=>NameDialog(false));
  Hint(rename,"Profil umbenennen");Hint(addProfile,"Profil erstellen");
  UpdateProfiles();
  customProfiles.SelectedIndexChanged+=(o,e)=>{if(!loading&&customProfiles.SelectedIndex>=0)Switch(customProfiles.SelectedIndex);};
  foreach(var x in new[]{swap,trust})x.SelectedIndexChanged+=(o,e)=>ApplySwapControls();
  foreach(var x in flags.Concat(new[]{chat,endChat}))x.CheckedChanged+=(o,e)=>AutoSave();
  foreach(var x in times)x.ValueChanged+=(o,e)=>AutoSave();
  endLine.TextChanged+=(o,e)=>AutoSave();line.TextChanged+=(o,e)=>AutoSave();folder.TextChanged+=(o,e)=>AutoSave();
  foreach(var x in new[]{spell1,spell2})x.SelectedIndexChanged+=(o,e)=>{
   if(loading||exchanging)return;
   if(spell1.SelectedIndex>0&&spell1.SelectedIndex==spell2.SelectedIndex){
    exchanging=true;(x==spell1?spell2:spell1).SelectedIndex=0;exchanging=false;
    Log("Doppelter Zauber · anderen Platz bitte prüfen");
   }
   AutoSave();
  };
 }
 void UpdateProfiles(){
  bool prev=loading;loading=true;
  if(!customProfiles.Items.Cast<string>().SequenceEqual(titles)){
   customProfiles.Items.Clear();customProfiles.Items.AddRange(titles.ToArray());
  }
  customProfiles.SelectedIndex=selected;customProfiles.Invalidate();rename.Visible=selected>=5;addProfile.Width=selected>=5?70:185;
  loading=prev;
 }
 void Switch(int index){
  if(index==selected)return;
  FinishSearch();if(!AutoSave()){UpdateProfiles();return;}
  if(worker.Live)Pause();
  selected=index;var c=profiles[index];loading=true;
  try{
   for(int i=0;i<3;i++){Put(champs[i],c.Picks[i]);Put(champs[i+3],c.Bans[i]);}
   swap.SelectedIndex=c.Swap;trust.SelectedIndex=PolicyIndex(c);
   flags[0].Checked=c.Hover;flags[1].Checked=c.Pick;flags[2].Checked=c.Ban;flags[3].Checked=c.Accept;
   line.Text=c.Message;chat.Checked=c.Chat;endLine.Text=c.EndMessage;endChat.Checked=c.EndChat;
   spell1.SelectedIndex=Math.Max(0,Array.IndexOf(Engine.SpellIds,c.Spell1));
   spell2.SelectedIndex=Math.Max(0,Array.IndexOf(Engine.SpellIds,c.Spell2));
   UpdateProfiles();
  }finally{loading=false;}
  AutoSave();Log("Profil · "+titles[index]+" · pausiert");
 }
 internal bool SetName(string name,bool create){
  name=name.Trim();
  if(name.Length==0||name.Length>24||titles.Any(t=>String.Equals(t,name,StringComparison.OrdinalIgnoreCase)))return false;
  if(create){titles.Add(name);profiles.Add(Empty(""));Switch(titles.Count-1);}
  else if(selected>=5){titles[selected]=name;UpdateProfiles();AutoSave();}else return false;
  return true;
 }
 void NameDialog(bool create){
  using(var f=new Form{Text=T(create?"Profil erstellen":"Profil umbenennen"),Font=Font,BackColor=Card,ClientSize=new Size(340,150),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var msg=LabelAt(f,T("Profilname · bis zu 24 Zeichen"),16,6,310,30,Ink);
   var input=Add(f,new TextBox(),16,42,308,30,create?"":titles[selected]);input.BackColor=Bg;input.MaxLength=24;
   f.AcceptButton=Btn(f,T(create?"Erstellen":"Umbenennen"),172,84,152,()=>{if(SetName(input.Text,create))f.Close();else msg.Text=T("Bitte einen freien Namen wählen.");});
   f.CancelButton=Btn(f,T("Abbrechen"),16,84,139,()=>f.Close());f.ShowDialog(this);
  }
 }
 void LoadIcons(){
  using(var r=new BinaryReader(typeof(Window).Assembly.GetManifestResourceStream("Portraits.bin"))){
   while(r.BaseStream.Position<r.BaseStream.Length){var name=r.ReadString();SetPortrait(name,r.ReadBytes(r.ReadInt32()));}
  }
  SetRoster(faces.Keys.Except(Engine.SpellNames).ToArray());
 }
 ComboBox SpellList(int x,int value,string key){
  LabelAt(spellCard,key,x,61,32,44,Mint,13,true);
  var list=List(spellCard,x+34,62,256,Engine.SpellNames,Math.Max(0,Array.IndexOf(Engine.SpellIds,value)),true);
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=38;list.Height=44;list.MaxDropDownItems=7;
  list.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   Color bg=(e.State&DrawItemState.Selected)!=0?Lilac:Bg;
   using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
   var name=Engine.SpellNames[e.Index];var face=Face(name);int size=Math.Min(32,Math.Max(1,Math.Min(e.Bounds.Height,list.Height-4)-4));
   if(face!=null)e.Graphics.DrawImage(face,e.Bounds.Left+4,e.Bounds.Top+2,size,size);
   TextRenderer.DrawText(e.Graphics,T(name),Font,new Rectangle(e.Bounds.Left+46,e.Bounds.Top,e.Bounds.Width-47,size+4),Contrast(bg),TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  };
  return list;
 }
 void ExchangeSpells(){
  exchanging=true;int before=spell1.SelectedIndex;spell1.SelectedIndex=spell2.SelectedIndex;spell2.SelectedIndex=before;exchanging=false;AutoSave();
 }
}
