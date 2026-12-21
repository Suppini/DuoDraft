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
 Button[] roleButtons=new Button[5];
 ComboBox customProfiles;
 Button rename,newProfile;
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
  theme=Math.Max(0,Math.Min(5,initial.Theme));
  if(initial.Custom!=null&&initial.Custom.Length==5&&initial.Custom.All(ValidHex))custom=initial.Custom;
 }
 void Persist(Settings c){
  var copy=c.CopyForProfile();
  profiles[selected]=copy;
  c.Profiles=profiles;c.Titles=titles;c.SelectedProfile=selected;c.Theme=theme;c.Custom=custom;
  c.Save(file);
 }
 bool AutoSave(){
  if(loading||events==null)return true;
  try{
   var c=Snapshot();Persist(c);
   if(!worker.Live){if(worker.Config==null||worker.Config.Folder!=c.Folder)worker.Config=c;activeHint.Text="Automatisch gespeichert";}
   else activeHint.Text="Gespeichert · aktiv nach Pause und Start";
   return true;
  }catch{activeHint.Text="Speichern fehlgeschlagen · Ordner prüfen";return false;}
 }
 void BuildProfiles(){
  for(int i=0;i<5;i++){
   int n=i;roleButtons[i]=Btn(this,defaults[i],22+i*79,78,74,()=>Switch(n));
  }
  customProfiles=List(this,419,82,169,new[]{"Eigene Profile"},0);
  rename=Btn(this,"Neues Profil",596,78,122,()=>NameDialog(selected<5));
  newProfile=Btn(this,"+",673,78,45,()=>NameDialog(true));
  UpdateProfiles();
  customProfiles.SelectedIndexChanged+=(o,e)=>{if(!loading){if(customProfiles.SelectedIndex>0)Switch(customProfiles.SelectedIndex+4);else UpdateProfiles();}};
  foreach(var x in new[]{role,secondary,swap,trust})x.SelectedIndexChanged+=(o,e)=>AutoSave();
  foreach(var x in flags.Concat(new[]{chat}))x.CheckedChanged+=(o,e)=>AutoSave();
  foreach(var x in times)x.ValueChanged+=(o,e)=>AutoSave();
  line.TextChanged+=(o,e)=>AutoSave();folder.TextChanged+=(o,e)=>AutoSave();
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
  customProfiles.Items.Clear();customProfiles.Items.Add("Eigene Profile");customProfiles.Items.AddRange(titles.Skip(5).ToArray());
  customProfiles.SelectedIndex=selected<5?0:selected-4;rename.Text=selected<5?"+ Profil":"Name";rename.Width=selected<5?122:70;newProfile.Visible=selected>=5;
  for(int i=0;i<5;i++){roleButtons[i].BackColor=i==selected?Lilac:Card;roleButtons[i].ForeColor=i==selected?Contrast(Lilac):Readable(Ink,Card);}
  loading=prev;
 }
 void Switch(int index){
  if(index==selected)return;
  FinishSearch();if(!AutoSave()){UpdateProfiles();return;}
  if(worker.Live)Pause();
  selected=index;var c=profiles[index];loading=true;
  try{
   for(int i=0;i<3;i++){Put(champs[i],c.Picks[i]);Put(champs[i+3],c.Bans[i]);Put(backups[i],c.OtherPicks[i]);}
   role.SelectedIndex=Math.Max(0,Array.IndexOf(roles,c.Role));
   secondary.SelectedIndex=c.Secondary==""?0:Math.Max(0,Array.IndexOf(roles,c.Secondary)+1);
   swap.SelectedIndex=c.Swap;trust.SelectedIndex=PolicyIndex(c);
   flags[0].Checked=c.Hover;flags[1].Checked=c.Pick;flags[2].Checked=c.Ban;flags[3].Checked=c.Accept;
   line.Text=c.Message;chat.Checked=c.Chat;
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
  using(var f=new Form{Text=create?"Profil erstellen":"Profil umbenennen",Font=Font,BackColor=Card,ClientSize=new Size(340,136),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
   var msg=LabelAt(f,"Profilname · bis zu 24 Zeichen",16,6,310,30,Ink);
   var input=Add(f,new TextBox(),16,42,308,30,create?"":titles[selected]);input.BackColor=Bg;input.MaxLength=24;
   f.AcceptButton=Btn(f,create?"Erstellen":"Umbenennen",172,84,152,()=>{if(SetName(input.Text,create))f.Close();else msg.Text="Bitte einen freien Namen wählen.";});
   f.CancelButton=Btn(f,"Abbrechen",16,84,139,()=>f.Close());f.ShowDialog(this);
  }
 }
 void LoadIcons(){
  using(var r=new BinaryReader(typeof(Window).Assembly.GetManifestResourceStream("Portraits.bin"))){
   while(r.BaseStream.Position<r.BaseStream.Length){var name=r.ReadString();SetPortrait(name,r.ReadBytes(r.ReadInt32()));}
  }
  SetRoster(faces.Keys.Except(Engine.SpellNames).ToArray());
 }
 ComboBox SpellList(int x,int value,string key){
  LabelAt(extra,key,x,201,32,34,Mint,13,true);
  var list=List(extra,x+34,200,264,Engine.SpellNames,Math.Max(0,Array.IndexOf(Engine.SpellIds,value)));
  list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=32;list.MaxDropDownItems=7;
  list.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   Color bg=(e.State&DrawItemState.Selected)!=0?Lilac:Bg;
   using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,e.Bounds);
   var name=Engine.SpellNames[e.Index];var face=Face(name);
   if(face!=null)e.Graphics.DrawImage(face,e.Bounds.Left+4,e.Bounds.Top+2,28,28);
   TextRenderer.DrawText(e.Graphics,name,Font,new Point(e.Bounds.Left+40,e.Bounds.Top+6),Contrast(bg));
  };
  return list;
 }
 void ExchangeSpells(){
  exchanging=true;int before=spell1.SelectedIndex;spell1.SelectedIndex=spell2.SelectedIndex;spell2.SelectedIndex=before;exchanging=false;AutoSave();
 }
}
