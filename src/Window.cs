using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Window:Form {
 Color Bg=Color.FromArgb(16,17,27),Card=Color.FromArgb(30,32,49),Ink=Color.FromArgb(239,240,255),Muted=Color.FromArgb(185,189,213),Lilac=Color.FromArgb(191,169,255),Mint=Color.FromArgb(117,229,199);
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoLink","desktop.json");
 static bool testing;
 internal static void TestFile(string path){file=path;testing=true;}
 Settings initial=Settings.Load(file);
 Worker worker=new Worker();
 NotifyIcon tray=new NotifyIcon();
 Panel draft,options,logs;
 ComboBox trust,spell1,spell2;
 CheckBox chat;TextBox line;Label duoStatus;

 Button update;
 Label activeHint;
 Button draftTab,logTab,settingsTab;
 Label detail;
 void Page(Panel show){
  FinishSearch();
  foreach(var p in new[]{draft,options,logs,design})p.Visible=p==show;
  foreach(var b in new[]{draftTab,logTab,settingsTab,designTab}){b.BackColor=Card;b.ForeColor=Readable(Muted,Card);}
  currentPage=show;var active=show==design?designTab:show==draft?draftTab:show==logs?logTab:settingsTab;
  active.BackColor=Lilac;active.ForeColor=Contrast(Lilac);
  detail.Text=show==design?"Farbschema und eigene Farben":show==draft?"Picks, Bans, Zauber und Duo":show==logs?"Meldungen auswählen und kopieren":"Timing, League-Ordner und Chat";
 }

 TextBox[] champs=new TextBox[6];CheckBox[] flags=new CheckBox[5];
 ComboBox swap;TextBox folder;
 TrackBar[] times=new TrackBar[5];
 Label status,mode;Button start;
 ListBox events;

 Label recent,copyStatus;
 bool loading=true;
 T Add<T>(Control parent,T x,int left,int top,int w,int h,string t="") where T:Control{
  x.Bounds=new Rectangle(left,top,w,h);x.Text=t;x.ForeColor=Ink;x.BackColor=parent.BackColor;parent.Controls.Add(x);return x;
 }
 Label LabelAt(Control p,string s,int x,int y,int w,int h,Color color,float size=10,bool bold=false){
  var l=Add(p,new Label(),x,y,w,h,s);l.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;return l;
 }
 Button Btn(Control p,string s,int x,int y,int w,Action action){
  var b=Add(p,new Button(),x,y,w,35,s);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=Color.FromArgb(53,54,78);b.Cursor=Cursors.Hand;b.Click+=(o,e)=>action();return b;
 }
 ComboBox List(Control p,int x,int y,int w,string[] data,int index){
  var b=Add(p,new ComboBox(),x,y,w,28);b.BackColor=Bg;b.FlatStyle=FlatStyle.Flat;b.DropDownStyle=ComboBoxStyle.DropDownList;b.Items.AddRange(data);b.SelectedIndex=index;return b;
 }
 void Ui(Action a){if(!IsDisposed&&IsHandleCreated)try{BeginInvoke(a);}catch(InvalidOperationException){}}
 void Log(string text){
  string entry=DateTime.Now.ToString("HH:mm:ss")+"    "+text;
  events.Items.Insert(0,entry);if(events.Items.Count>300)events.Items.RemoveAt(300);
  recent.Text=entry;
 }
 void CopyLog(bool all){
  var rows=all?events.Items.Cast<string>():events.SelectedItems.Cast<string>();
  var text=String.Join(Environment.NewLine,rows.ToArray());
  if(text==""){copyStatus.Text="Bitte zuerst eine Meldung auswählen.";return;}
  try{
   Clipboard.SetText(Brand+" "+Updates.Current+Environment.NewLine+text);
   copyStatus.Text="Kopiert · vor dem Teilen auf Namen prüfen.";
  }catch(System.Runtime.InteropServices.ExternalException){copyStatus.Text="Zwischenablage belegt · erneut versuchen.";}
 }
 void OpenWindow(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Pause(){
  worker.Live=false;mode.Text="PAUSIERT";mode.ForeColor=Readable(Lilac,Bg);start.Text="Start";start.BackColor=Lilac;
  tray.Text=Brand+" · Pausiert";start.ForeColor=Contrast(Lilac);activeHint.Text="Automatisch gespeichert";
 }
 void SafeApply(bool live){
  try{Apply(live);}catch(Exception ex){Pause();Log("Einstellungen · "+ex.GetType().Name+" · pausiert");}
 }
 Settings Snapshot(){
  return new Settings{Folder=folder.Text.Trim().Trim(new char[]{(char)34}),Role=ProfileRole,Swap=swap.SelectedIndex,AcceptFriends=trust.SelectedIndex!=0,Policy=trust.SelectedIndex,
   Secondary=profiles[selected].Secondary,OtherPicks=profiles[selected].OtherPicks,
   Spell1=Engine.SpellIds[spell1.SelectedIndex],Spell2=Engine.SpellIds[spell2.SelectedIndex],Chat=chat.Checked,Message=line.Text.Trim(),
   Picks=champs.Take(3).Select(b=>b.Text.Trim()).ToArray(),Bans=champs.Skip(3).Select(b=>b.Text.Trim()).ToArray(),
   Hover=flags[0].Checked,Pick=flags[1].Checked,Ban=flags[2].Checked,Accept=flags[3].Checked,Tray=flags[4].Checked,Delay=times.Select(t=>t.Value*50).ToArray()};
 }
 void Apply(bool live){
  if(worker.Live){Pause();Log("Pausiert");return;}
  if(loading||installing)return;
  FinishSearch();
  var c=Snapshot();
  var filled=Slots().Select(b=>Finder.Key(b.Text)).Where(k=>k!="").ToArray();
  if(filled.Distinct().Count()!=filled.Length){Log("Jeder Champion darf nur einmal ausgewählt werden.");return;}
  if(c.Folder.Length==0){Log("Bitte einen lokalen League-Ordner wählen.");return;}
  if(live){
   if(!worker.Connected||worker.Config.Folder!=c.Folder){Log("League starten und auf Verbindung warten.");return;}
   if(c.Chat&&c.Message==""){Log("Bitte einen Chattext eintragen.");return;}
   if(c.Spell1>0&&c.Spell1==c.Spell2){Log("Bitte zwei verschiedene Spells wählen.");return;}
   if(champs.Any(b=>b.Text.Trim()!=""&&!roster.Contains(b.Text.Trim()))){Log("Champion aus der Liste wählen.");return;}
  }
  try{Persist(c);}catch(Exception ex){Log("Speichern fehlgeschlagen · "+ex.GetType().Name);return;}
  worker.Config=c;
  if(live){
   worker.Live=true;mode.Text="AKTIV";mode.ForeColor=Readable(Mint,Bg);start.Text="Pause";start.BackColor=Mint;
   tray.Text=Brand+" · Aktiv";start.ForeColor=Contrast(Mint);activeHint.Text="Aktiv · Änderungen nach Pause und Start";
  }
  Log(live?"Aktiv · Änderungen mit Pause und Start übernehmen":"Gespeichert");
 }
 readonly Dictionary<string,Bitmap> faces=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
 void SetPortrait(string name,byte[] bytes){
  try{
   Bitmap icon;
   using(var ms=new MemoryStream(bytes))using(var img=Image.FromStream(ms))icon=new Bitmap(img,32,32);
   Bitmap old;faces.TryGetValue(name,out old);faces[name]=icon;
   foreach(var b in previews.Keys)if(String.Equals(name,b.Text.Trim(),StringComparison.OrdinalIgnoreCase))UpdatePreview(b);
   if(old!=null)old.Dispose();if(popup.Visible)popup.Invalidate();
  }catch(ArgumentException){}
 }
 public Window(){
  InitProfiles();Text=Brand+" "+Updates.Current;Font=new Font("Segoe UI",10);BackColor=Bg;ForeColor=Ink;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(740,682);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
  LabelAt(this,Brand,22,6,304,41,Mint,16,true);
  status=LabelAt(this,"Verbinde …",23,50,296,23,Muted,9);
  mode=LabelAt(this,"PAUSIERT",424,554,105,26,Lilac,10,true);
  draft=Add(this,new Panel(),22,122,696,417);options=Add(this,new Panel(),22,122,696,417);options.Hide();
  logs=Add(this,new Panel(),22,122,696,417);logs.Hide();
  draftTab=Btn(this,"Draft",329,12,76,()=>Page(draft));
  logTab=Btn(this,"Logs",412,12,116,()=>Page(logs));
  settingsTab=Btn(this,"Settings",535,12,90,()=>Page(options));
  detail=LabelAt(this,"",330,49,388,23,Muted,9);
  BuildDesign();Page(draft);
  BuildUpdates();
  for(int i=0;i<2;i++){
   var card=Add(draft,new Panel(),i*355,0,341,201);card.BackColor=Card;
   LabelAt(card,i==0?"Picks":"Bans",15,7,128,29,i==0?Lilac:Color.FromArgb(255,157,175),13,true);
   for(int j=0;j<3;j++){
    LabelAt(card,j==0?"Erste Wahl":"Ersatz "+j,13,41+j*38,84,26,Muted);
    champs[i*3+j]=Champion(card,100,39+j*38,225,(i==0?initial.Picks:initial.Bans)[j]);
   }
   if(i==0){flags[0]=Add(card,new CheckBox(),16,158,138,31," Hover");flags[1]=Add(card,new CheckBox(),161,158,163,31," Lock-in");}
   else flags[2]=Add(card,new CheckBox(),16,158,300,31," Ban automatisch bestätigen");
  }
  var row=Add(draft,new Panel(),0,270,696,86);row.BackColor=Card;
  LabelAt(row,"Anfrage an First Pick",15,6,306,28,Ink,11,true);
  swap=List(row,15,43,305,new[]{"Aus","Pickreihenfolge","Rolle"},initial.Swap);

  LabelAt(row,"Eingehende Anfragen",370,6,301,28,Ink,11,true);
  trust=List(row,370,43,305,new[]{"Manuell","Duo annehmen · Rest manuell","Duo annehmen · Rest ablehnen","Alle ablehnen"},PolicyIndex(initial));
  flags[3]=Add(this,new CheckBox(),499,78,219,32," Auto-Accept");
  flags[3].Font=new Font("Segoe UI",11,FontStyle.Bold);flags[3].ForeColor=Mint;
  string[] names={"Hover","Lock-in","Ban","Tauschanfrage","Match annehmen"};
  for(int i=0;i<5;i++){
   LabelAt(options,names[i],4,i*40,150,33,Ink);
   var l=LabelAt(options,"",573,i*40,120,33,Lilac);
   var t=times[i]=Add(options,new TrackBar(),154,i*40,400,40);t.Maximum=100;t.TickStyle=TickStyle.None;t.Value=initial.Delay[i]/50;
   Action update=()=>l.Text=t.Value==0?"Sofort":(t.Value*50)+" ms";t.ValueChanged+=(o,e)=>update();update();
  }
  LabelAt(options,"League-Ordner mit LeagueClient.exe",4,203,420,27,Muted);
  folder=Add(options,new TextBox(),4,234,540,28,initial.Folder);folder.BackColor=Card;
  Btn(options,"Auswählen",553,229,140,()=>{using(var dlg=new FolderBrowserDialog()){if(dlg.ShowDialog()==DialogResult.OK)folder.Text=dlg.SelectedPath;}});
  flags[4]=Add(options,new CheckBox(),5,272,685,30," Beim Minimieren im Infobereich neben der Uhr weiterlaufen");
  LabelAt(draft,"Duo",3,363,330,24,Mint,10,true);
  LabelAt(draft,"Letztes Spiel",356,363,330,24,Lilac,10,true);
  duoStatus=LabelAt(draft,"Warte auf die League-Lobby …",3,388,338,26,Ink);
  var previous=LabelAt(draft,"Noch kein Duo in dieser Sitzung",356,388,335,26,Ink);
  worker.Duo=(value,last)=>Ui(()=>{duoStatus.Text=value;previous.Text=last;});
  spell1=SpellList(4,initial.Spell1,"D");
  spell2=SpellList(389,initial.Spell2,"F");
  Btn(draft,"⇄",315,217,65,ExchangeSpells);
  chat=Add(options,new CheckBox(),5,312,680,32," Insta-Chat · einmal pro Championauswahl ans Team");chat.Checked=initial.Chat;
  line=Add(options,new TextBox(),5,350,682,28,initial.Message);line.BackColor=Card;line.MaxLength=200;
  LabelAt(options,"Nachricht für dieses Profil · maximal 200 Zeichen",5,380,680,27,Muted,9);
  bool[] values={initial.Hover,initial.Pick,initial.Ban,initial.Accept,initial.Tray};for(int i=0;i<5;i++)flags[i].Checked=values[i];
  activeHint=LabelAt(this,"",22,543,400,46,Muted,9);
  start=Btn(this,"Start",535,548,183,()=>SafeApply(true));start.ForeColor=Bg;
  recent=LabelAt(this,"",22,642,696,29,Muted,9);
  recent.Cursor=Cursors.Hand;recent.Click+=(o,e)=>Page(logs);
  LabelAt(logs,"Aktivität",0,0,180,35,Lilac,13,true);
  Btn(logs,"Auswahl kopieren",341,0,176,()=>CopyLog(false));
  Btn(logs,"Alles kopieren",526,0,170,()=>CopyLog(true));
  events=Add(logs,new ListBox(),0,48,696,319);
  events.BackColor=Card;events.BorderStyle=BorderStyle.None;events.HorizontalScrollbar=true;
  events.SelectionMode=SelectionMode.MultiExtended;
  events.KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.C){CopyLog(false);e.SuppressKeyPress=true;}};
  copyStatus=LabelAt(logs,"Strg + C kopiert die Auswahl. Vor dem Teilen auf Namen prüfen.",0,373,696,32,Muted,9);
  tray.Icon=Icon;tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Öffnen",(o,e)=>OpenWindow()),new MenuItem("Pause",(o,e)=>{Pause();Log("Über Tray pausiert");}),new MenuItem("Beenden",(o,e)=>Close())});
  tray.DoubleClick+=(o,e)=>OpenWindow();tray.Visible=true;
  Resize+=(o,e)=>{if(WindowState==FormWindowState.Minimized&&flags[4].Checked)Hide();};
  popup.Face=Face;popup.Choose=name=>FinishSearch(name);Controls.Add(popup);
  Deactivate+=(o,e)=>FinishSearch();
  foreach(Control section in new Control[]{this,draft,logs,options})section.MouseDown+=(o,e)=>FinishSearch();
  foreach(var section in draft.Controls.OfType<Panel>())section.MouseDown+=(o,e)=>FinishSearch();
  worker.Portrait=(name,data)=>Ui(()=>SetPortrait(name,data));
  FormClosed+=(o,e)=>{foreach(var img in faces.Values)img.Dispose();faces.Clear();};
  FormClosing+=(o,e)=>{FinishSearch();timer.Stop();worker.Live=false;worker.Stop=true;tray.Visible=false;tray.Dispose();};
  worker.Config=initial;worker.Log=s=>Ui(()=>Log(s));worker.Paused=()=>Ui(Pause);
  worker.Status=s=>Ui(()=>status.Text=s);
  worker.Roster=arr=>Ui(()=>SetRoster(arr));
  ActiveControl=draftTab;
  LoadIcons();BuildProfiles();loading=false;Pause();RefreshDesign();Log("Pausiert · keine automatischen Aktionen");
  if(!testing)Shown+=(o,e)=>new Thread(worker.Run){IsBackground=true}.Start();
  Shown+=(o,e)=>{if(!testing){Updates.Cleanup();if(autoCheck.Checked)CheckUpdate(true);}};
 }
 [STAThread] public static void Main(string[] args){
  if(Updates.Replace(args))return;
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  bool unique;using(var gate=new Mutex(true,"DuoLinkDesktop_4351",out unique)){
   if(!unique){MessageBox.Show(Brand+" läuft bereits. Schau im Infobereich neben der Uhr nach.");return;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Window());
  }
 }
}
