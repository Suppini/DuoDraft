using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Settings {public string Language;}
public class AcceptToggle:CheckBox {
 public Color Track;
 public AcceptToggle(){DoubleBuffered=true;Cursor=Cursors.Hand;AutoSize=false;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(BackColor);
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  int x=Width-64,y=(Height-28)/2;
  Color bg=Checked?Track:Color.FromArgb(95,99,115);
  using(var b=new SolidBrush(bg)){
   g.FillEllipse(b,x,y,28,28);g.FillRectangle(b,x+14,y,24,28);g.FillEllipse(b,x+24,y,28,28);
  }
  using(var b=new SolidBrush(Window.Contrast(bg)))g.FillEllipse(b,x+(Checked?27:3),y+3,22,22);
  TextRenderer.DrawText(g,Text,Font,new Rectangle(5,0,x-6,Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);
 }
 protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
}
public partial class Window {
 internal static readonly string[] codes={"DE","GB","TR","FR","ES","RU","PL"};
 static readonly string[] languages={"Deutsch","English (UK)","Türkçe","Français","Español","Русский","Polski"};
 readonly Dictionary<string,string[]> words=new Dictionary<string,string[]>();
 readonly Dictionary<Control,string> keys=new Dictionary<Control,string>();
 readonly Dictionary<ComboBox,string[]> lists=new Dictionary<ComboBox,string[]>();
 readonly List<Action> redrawLanguage=new List<Action>();
 int lang;
 ComboBox language;
 bool firstLaunch;
 string currentStatus="Verbinde …",currentDuo="Warte auf die League-Lobby …",pastDuo="Noch kein Duo in dieser Sitzung";
 string updateInfo="alle 5 Min.",saveInfo="Automatisch gespeichert";
 Label previousDuo;
 void ReadLanguage(){
  using(var r=new StreamReader(typeof(Window).Assembly.GetManifestResourceStream("Languages.txt"))){
   string row;
   while((row=r.ReadLine())!=null){
    if(row.Length==0)continue;
    var parts=row.Split(new char[]{'|'});if(parts.Length!=7||parts.Any(String.IsNullOrWhiteSpace))throw new InvalidDataException(row);
    words.Add(parts[0],parts);
   }
  }
  firstLaunch=!testing&&!File.Exists(file)&&!File.Exists(preference);
  lang=Array.IndexOf(codes,initial.Language);if(lang<0)lang=1;
 }
 string T(string s){
  string[] row;
  if(s==null||lang==0)return s??"";
  if(words.TryGetValue(s.Trim(),out row))return s.Substring(0,s.Length-s.TrimStart(new char[0]).Length)+row[lang];
  return s;
 }
 string MessageText(string s){
  if(lang==0||words.ContainsKey(s))return T(s);
  var parts=s.Split(new[]{" · "},StringSplitOptions.None);
  for(int i=0;i<parts.Length;i++){
   string a=parts[i];
   if(i==1&&(parts[0]==T("Profil")||parts[0]=="Duo"))continue;
   if(a.EndsWith(" nicht bestätigt"))parts[i]=T(a.Substring(0,a.Length-" nicht bestätigt".Length))+" "+T("nicht bestätigt");
   else if(a.StartsWith("Rolle: "))parts[i]=T("Rolle")+": "+T(a.Substring(7));
   else parts[i]=T(a);
  }
  return String.Join(" · ",parts);
 }
 void BindLanguage(Control parent){
  foreach(Control c in parent.Controls){
   if((c is Label||c is Button||c is CheckBox)&&words.ContainsKey(c.Text.Trim())&&c!=status&&c!=heading&&c!=detail&&c!=mode&&c!=start&&c!=activeHint&&c!=previousDuo&&c!=duoStatus&&c!=update&&c!=installButton)
    keys[c]=c.Text;
   var box=c as ComboBox;
   if(box!=null&&box!=customProfiles&&box!=language&&box!=spell1&&box!=spell2)lists[box]=box.Items.Cast<string>().ToArray();
   if(c is Panel)BindLanguage(c);
  }
 }
 void LanguagePage(){
  var bar=CardAt(options,0,0,720,70);
  LabelAt(bar,"Sprache",22,13,220,43,Ink,12,true);
  language=List(bar,303,18,393,languages,lang);language.Name="Language";
  language.SelectedIndexChanged+=(o,e)=>{if(!loading&&language.SelectedIndex>=0){lang=language.SelectedIndex;RenderLanguage();AutoSave();}};
  var news=CardAt(options,0,359,720,88);
  var newsTitle=LabelAt(news,"",20,5,423,28,Lilac,10,true);
  redrawLanguage.Add(()=>newsTitle.Text=String.Format(T("Neu in {0}"),Updates.Current));
  LabelAt(news,"Startfehler nach dem Update behoben.",20,32,454,48,Ink,9);
  Btn(news,"Versionsverlauf",482,22,222,()=>{try{System.Diagnostics.Process.Start("https://github.com/Suppini/DuoDraft/blob/duolink/CHANGELOG.md");}catch{Log("https://github.com/Suppini/DuoDraft/blob/duolink/CHANGELOG.md");}});
 }
 void RenderStatus(){
  status.Text=MessageText(currentStatus).Replace("Verbunden  /  ",T("Verbunden")+"  /  ");
  duoStatus.Text=T(currentDuo);previousDuo.Text=T(pastDuo);
 }
 void RenderUpdates(){
  updateState.Text="v"+Updates.Current+(available!=null?" → "+available.S("version"):" · "+(updateInfo.StartsWith("aktuell um ")?T("aktuell um")+updateInfo.Substring(10):T(updateInfo)));
  update.Text=T(checking?"Prüfe …":"Jetzt prüfen");installButton.Text=T(installing?"Lädt …":"Update now");
 }
 void RenderLanguage(){
  bool was=loading;loading=true;syncing=true;SuspendLayout();
  try{
   foreach(var kv in keys)kv.Key.Text=T(kv.Value);
   foreach(var kv in lists){
    int i=kv.Key.SelectedIndex;
    for(int j=0;j<kv.Value.Length;j++)kv.Key.Items[j]=T(kv.Value[j]);
    kv.Key.SelectedIndex=i;
   }
   foreach(var f in redrawLanguage)f();
   events.BeginUpdate();
   try{
    for(int i=0;i<rawLog.Count;i++)events.Items[i]=rawLog[i].Substring(0,12)+MessageText(rawLog[i].Substring(12));
    if(rawLog.Count>0)recent.Text=events.Items[0].ToString();
   }finally{events.EndUpdate();}
   var menu=tray.ContextMenu.MenuItems;
   menu[0].Text=T("Öffnen");menu[1].Text=T("Pause");menu[2].Text=T("Beenden");
   start.Text=T(worker.Live?"Pause":"Start");mode.Text=T(worker.Live?"AKTIV":"PAUSIERT");
   tray.Text=Brand+" · "+T(worker.Live?"Aktiv":"Pausiert");
   activeHint.Text=MessageText(saveInfo);popup.EmptyText=T("Keine Treffer");
   RenderStatus();RenderUpdates();Page(currentPage);
   spell1.Invalidate();spell2.Invalidate();flags[3].Invalidate();
  }finally{loading=was;syncing=false;ResumeLayout();}
 }
 void FirstLanguage(){
  using(var f=new Form{Text=Brand,BackColor=Card,Font=Font,ClientSize=new Size(398,192),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var title=LabelAt(f,T("Sprache"),24,16,350,34,Ink,14,true);
   var choice=List(f,24,65,350,languages,lang);
   var next=Btn(f,T("Weiter"),194,122,180,()=>{language.SelectedIndex=choice.SelectedIndex;AutoSave();f.Close();});
   choice.SelectedIndexChanged+=(o,e)=>{int i=choice.SelectedIndex;if(i>=0){title.Text=words["Sprache"][i];next.Text=words["Weiter"][i];}};
   f.AcceptButton=next;f.ShowDialog(this);
  }
 }
}
