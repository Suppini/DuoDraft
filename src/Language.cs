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
 string currentStatus="Verbinde …";
 string saveInfo="Automatisch gespeichert";
 string[] currentGroup,pastGroup;
 readonly Label[] groupCounts=new Label[2];
 readonly Label[,] groupRows=new Label[2,4];
 void RenderGroups(){
  for(int side=0;side<2;side++){
   var names=side==0?currentGroup:pastGroup;
   groupCounts[side].Text=names==null?"—":names.Length.ToString();
   for(int i=0;i<4;i++){
    var row=groupRows[side,i];
    bool filled=names!=null&&i<names.Length;
    row.Visible=filled||i==0;
    row.Text=filled?(i+1)+"   "+(String.IsNullOrWhiteSpace(names[i])?T("Name nicht verfügbar"):names[i])
     :i!=0?"":names!=null?T("Solo"):T(side==0?"Keine Gruppendaten":"Noch kein Spiel erfasst");
   }
  }
 }
 internal static string[] TranslationRow(string row){
  var parts=row.Split('|');
  if(parts.Length!=codes.Length||parts.Any(String.IsNullOrWhiteSpace))throw new InvalidDataException();
  foreach(var value in parts){
    if(value.Split(new[]{"{0}"},StringSplitOptions.None).Length!=parts[0].Split(new[]{"{0}"},StringSplitOptions.None).Length||value.Replace("{0}","").IndexOfAny(new[]{'{','}'})>=0)throw new InvalidDataException();
  }
  return parts;
 }
 void ReadLanguage(){
  using(var r=new StreamReader(typeof(Window).Assembly.GetManifestResourceStream("Languages.txt"))){
   string row;
   while((row=r.ReadLine())!=null){
    if(row.Length==0)continue;
    var parts=TranslationRow(row);
    words.Add(parts[0],parts);
   }
  }
  firstLaunch=!testing&&!File.Exists(file);
  lang=Array.IndexOf(codes,initial.Language);if(lang<0)lang=1;
 }
 string T(string s){
  string[] row;
  if(s==null||lang==0)return s??"";
  if(words.TryGetValue(s.Trim(),out row))return s.Substring(0,s.Length-s.TrimStart(new char[0]).Length)+row[lang];
  return s;
 }
 string RoleName(string value){
  switch(value){
   case "utility":return T("Support");
   case "middle":return T("Mitte");
   case "top":return T("Top");
   case "bottom":return T("Bot");
   case "jungle":return T("Dschungel");
   default:return T(value);
  }
 }
 string MessageText(string s){
  if(words.ContainsKey(s))return T(s);
  foreach(var prefix in new[]{"Aktiv · Ausgehende Anfrage · ","Ausgehende Anfrage · "}){
   if(!s.StartsWith(prefix,StringComparison.Ordinal))continue;
   var fields=s.Substring(prefix.Length).Split(new[]{" · Eingehende Anfragen · "},StringSplitOptions.None);
   if(fields.Length==2)return (prefix.StartsWith("Aktiv")?T("Aktiv")+" · ":"")+T("Ausgehende Anfrage")+" · "+T(fields[0])+" · "+T("Eingehende Anfragen")+" · "+T(fields[1]);
  }
  if(s.StartsWith("Verbunden  /  ")||s.StartsWith("Practice Tool  /  ")){
   var pair=s.Split(new[]{"  /  "},StringSplitOptions.None);
   string value;
   return T(pair[0]=="Practice Tool"?"Übungsmodus":pair[0])+(phases.TryGetValue(pair[1],out value)?" · "+T(value):"");
  }
  if(s.StartsWith("Profil · ")&&s.EndsWith(" · pausiert"))
   return T("Profil")+s.Substring("Profil".Length,s.Length-"Profil".Length-"pausiert".Length)+T("pausiert");
  var parts=s.Split(new[]{" · "},StringSplitOptions.None);
  for(int i=0;i<parts.Length;i++){
   string a=parts[i];
   if(i==1&&(parts[0]==T("Profil")||parts[0]=="Duo"))continue;
   string stage;
   if(i==1&&(s.StartsWith("Ban-Phase · ")||s.StartsWith("Keine aktive Ban-Aktion erkannt · "))&&phases.TryGetValue(a,out stage))parts[i]=T(stage);
   else if(a.EndsWith(" nicht bestätigt"))parts[i]=MessageText(a.Substring(0,a.Length-" nicht bestätigt".Length))+" "+T("nicht bestätigt");
   else if(a.StartsWith("Rolle: "))parts[i]=T("Rolle")+": "+RoleName(a.Substring(7));
   else if(a=="Summoner Spells")parts[i]=T("Beschwörerzauber");
   else if(a=="Practice Tool")parts[i]=T("Übungsmodus");
   else if(a=="First Pick")parts[i]=T("Erster Pick");
   else if(a.EndsWith(".")&&words.ContainsKey(a.TrimEnd(new char[]{'.'})))parts[i]=T(a.TrimEnd(new char[]{'.'}))+".";
   else parts[i]=T(a);
  }
  return String.Join(" · ",parts);
 }
 void BindLanguage(Control parent){
  foreach(Control c in parent.Controls){
   if((c is Label||c is Button||c is CheckBox)&&words.ContainsKey(c.Text.Trim())&&c!=status&&c!=heading&&c!=mode&&c!=start&&c!=activeHint&&c!=update&&c!=installButton)
    keys[c]=c.Text;
   var box=c as ComboBox;
   if(box!=null&&box!=customProfiles&&box!=language&&box!=spell1&&box!=spell2)lists[box]=box.Items.Cast<string>().ToArray();
   if(c is Panel)BindLanguage(c);
  }
 }
 void LanguagePage(){
  var bar=CardAt(options,0,0,720,92);
  LabelAt(bar,"Sprache",24,24,220,43,Lilac,13,true);
  language=List(bar,302,31,394,languages,lang);language.Name="Language";
  language.SelectedIndexChanged+=(o,e)=>{if(!loading&&language.SelectedIndex>=0){lang=language.SelectedIndex;RenderLanguage();AutoSave();}};
  var news=CardAt(updatesPage,0,188,720,260);
  var newsTitle=LabelAt(news,"",24,15,670,40,Lilac,14,true);
  redrawLanguage.Add(()=>newsTitle.Text=String.Format(T("Neu in {0}"),Updates.Current));
  var changes=Add(news,new Panel(),24,60,672,125);
  changes.Name="PatchNotes";changes.AutoScroll=true;changes.TabStop=true;
  var body=LabelAt(changes,"",0,0,640,32,Ink,11);
  body.Name="PatchText";body.AutoEllipsis=false;body.UseMnemonic=false;
  body.AutoSize=true;body.MaximumSize=new Size(640,0);
  string[] notes={"Weniger Anfragen während der Pause.","Gruppen- und Draftdaten werden erst nach dem Start geladen.","Minimieren und Wiederherstellen im Diagnosebericht."};
  redrawLanguage.Add(()=>{
   changes.AutoScrollPosition=Point.Empty;
   body.Text=String.Join("\r\n\r\n",notes.Select(note=>"•  "+T(note)));
  });
  Btn(news,"Versionsverlauf",24,195,262,()=>{try{System.Diagnostics.Process.Start("https://github.com/Suppini/DuoDraft/blob/duolink/CHANGELOG.md");}catch{Log("https://github.com/Suppini/DuoDraft/blob/duolink/CHANGELOG.md");}});
 }
 readonly Dictionary<Control,string> helpKeys=new Dictionary<Control,string>();
 void Hint(Control target,string key){helpKeys[target]=key;}
 void ShowSave(string value){
  saveInfo=value;
  activeHint.Text=value.StartsWith("Aktiv ·")?T("Aktiv"):value.StartsWith("Gespeichert ·")?T("Änderungen ausstehend"):MessageText(value);
 }
 void RenderRecent(){
  if(rawLog.Count==0)return;
  var msg=rawLog[0].Substring(12);
  bool routine=msg.StartsWith("Pausiert")||msg.StartsWith("Aktiv ·")||msg=="Im Infobereich pausiert";
  recent.Text=routine?"":events.Items[0].ToString();
 }
 static readonly Dictionary<string,string> phases=new Dictionary<string,string>{
  {"InProgress","Im Spiel"},{"GameStart","Spiel startet"},{"Lobby","Lobby"},{"Matchmaking","Spielsuche"},
  {"ReadyCheck","Spiel gefunden"},{"ChampSelect","Championauswahl"},{"EndOfGame","Spiel beendet"},
  {"WaitingForStats","Warte auf Statistiken"},{"PreEndOfGame","Spiel endet"},{"Reconnect","Neu verbinden"},
  {"None","Bereit"},{"FailedToLaunch","Start fehlgeschlagen"},{"TerminatedInError","Spiel abgebrochen"},
  {"CheckedIntoTournament","Turnier"},{"PLANNING","Planung"},{"BAN_PICK","Championauswahl"},
  {"PICK","Picks"},{"BAN","Bans"},{"FINALIZATION","Vorbereitung"},{"GAME_STARTING","Spiel startet"}
 };
 void RenderStatus(){
  status.Text=MessageText(currentStatus);
  status.ForeColor=Readable(worker.Connected?Mint:currentStatus=="Warte auf League …"?Muted:Color.FromArgb(245,182,96),Bg);

 }
 void RenderUpdates(){
  installedVersion.Text=T("Installiert")+"   v"+Updates.Current;
  onlineVersion.Text=T("Online")+"   "+(remoteVersion==""?"—":"v"+remoteVersion+(available!=null&&available.B("preview")?" · Beta":""));
  updateState.Text=checking?T("Prüfe …"):checkedAt=="offline"?T("offline"):checkedAt==""?
   "—":T("Geprüft um")+" "+checkedAt;
  update.Text=T(checking?"Prüfe …":"Jetzt prüfen");installButton.Text=T(installing?"Lädt …":"Aktualisieren");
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
    RenderRecent();
   }finally{events.EndUpdate();}
   var menu=tray.ContextMenu.MenuItems;
   menu[0].Text=T("Öffnen");RefreshTray();menu[2].Text=T("Beenden");
   start.Text=T(worker.Live?"Pause":"Start");mode.Text=T(worker.Live?"AKTIV":"PAUSIERT");
   tray.Text=Brand+" · "+T(worker.Live?"Aktiv":"Pausiert");
   foreach(var kv in helpKeys){
    var help=T(kv.Value);kv.Key.AccessibleDescription=help;
    if(kv.Key.Text=="⇄")kv.Key.AccessibleName=help;
   }
   rename.AccessibleName=T("Profil umbenennen");
   if(colorHint.Text!="")colorHint.Text=T("Bitte sechs Hex-Ziffern eingeben.");
   copyStatus.Text="";ShowSave(saveInfo);popup.EmptyText=T("Keine Treffer");
   RenderGroups();RenderStatus();RenderUpdates();Page(currentPage);
   spell1.Invalidate();spell2.Invalidate();flags[3].Invalidate();
  }finally{loading=was;syncing=false;ResumeLayout();}
 }
 void FirstLanguage(){
  using(var f=new Form{Text=Brand,BackColor=Card,Font=Font,ClientSize=new Size(398,270),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var title=LabelAt(f,T("Sprache"),24,16,350,34,Ink,14,true);
   var choice=List(f,24,65,350,languages,lang);
   var risk=LabelAt(f,T("Automatisierung kann zu einer Kontosperre führen."),24,107,350,85,Readable(Color.Salmon,Card),11,true);
   var next=Btn(f,T("Weiter"),194,205,180,()=>{language.SelectedIndex=choice.SelectedIndex;AutoSave();f.Close();});
   choice.SelectedIndexChanged+=(o,e)=>{int i=choice.SelectedIndex;if(i>=0){risk.Text=words["Automatisierung kann zu einer Kontosperre führen."][i];title.Text=words["Sprache"][i];next.Text=words["Weiter"][i];}};
   f.AcceptButton=next;f.ShowDialog(this);
  }
 }
}
