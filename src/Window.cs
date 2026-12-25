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
 CheckBox chat,endChat;TextBox line,endLine;

 Button update;
 Label activeHint;
 Button draftTab;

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
  var b=Add(p,new Button(),x,y,w,44,s);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=Color.FromArgb(53,54,78);b.Cursor=Cursors.Hand;b.Click+=(o,e)=>action();return b;
 }
 ComboBox List(Control p,int x,int y,int w,string[] data,int index,bool customDrawing=false){
  var b=Add(p,new ThemeList(),x,y,w,28);b.BackColor=Bg;b.FlatStyle=FlatStyle.Flat;b.DropDownStyle=ComboBoxStyle.DropDownList;b.Font=new Font("Segoe UI",12);if(!customDrawing){
   b.DrawMode=DrawMode.OwnerDrawFixed;b.ItemHeight=28;
   b.DrawItem+=(o,e)=>DrawChoice(b,e);
   b.GotFocus+=(o,e)=>b.Invalidate();
   b.LostFocus+=(o,e)=>b.Invalidate();
   b.DropDownClosed+=(o,e)=>b.Invalidate();
  }
  b.Items.AddRange(data);b.SelectedIndex=index;return b;
 }
 void DrawChoice(ComboBox box,DrawItemEventArgs e){
  bool closed=(e.State&DrawItemState.ComboBoxEdit)!=0;
  bool selected=(e.State&DrawItemState.Selected)!=0;
  bool focus=closed&&(box.Focused||(e.State&DrawItemState.Focus)!=0);
  var fill=!closed&&selected?Lilac:Bg;
  var r=e.Bounds;
  using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,r);
  if(focus){
   using(var brush=new SolidBrush(Readable(Lilac,Bg)))e.Graphics.FillRectangle(brush,r.Left,r.Top+3,3,Math.Max(1,r.Height-6));
  }
  if(e.Index<0||e.Index>=box.Items.Count)return;
  r.Inflate(-8,0);
  TextRenderer.DrawText(e.Graphics,box.GetItemText(box.Items[e.Index]),box.Font,r,
   !closed&&selected?Contrast(fill):Readable(Ink,fill),
   TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
 }
 void Ui(Action a){if(!IsDisposed&&IsHandleCreated)try{BeginInvoke(a);}catch(InvalidOperationException){}}
 readonly List<string> rawLog=new List<string>();
 void Log(string text){
  RecordActivity(text);
  string prefix=DateTime.Now.ToString("HH:mm:ss")+"    ";rawLog.Insert(0,prefix+text);if(rawLog.Count>300)rawLog.RemoveAt(300);
  string entry=prefix+MessageText(text);
  if(events==null)return;
  events.Items.Insert(0,entry);if(events.Items.Count>300)events.Items.RemoveAt(300);
  RenderRecent();
 }
 void CopyLog(bool all){
  var rows=all?events.Items.Cast<string>():events.SelectedItems.Cast<string>();
  var text=String.Join(Environment.NewLine,rows.ToArray());
  if(text==""){copyStatus.Text=T("Bitte zuerst eine Meldung auswählen.");return;}
  try{
   Clipboard.SetText(Brand+" "+Updates.Current+Environment.NewLine+text);
   copyStatus.Text=T("Kopiert · vor dem Teilen auf Namen prüfen.");
  }catch(System.Runtime.InteropServices.ExternalException){copyStatus.Text=T("Zwischenablage belegt · erneut versuchen.");}
 }
 internal void OpenWindow(){
  if(IsDisposed||Disposing)return;
  if(!Visible)Show();
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  BringToFront();Activate();
 }
 internal void WatchOpen(EventWaitHandle signal){
  var registration=ThreadPool.RegisterWaitForSingleObject(signal,(state,timeout)=>Ui(OpenWindow),null,Timeout.Infinite,false);
  FormClosed+=(o,e)=>registration.Unregister(null);
 }
 void RefreshTray(){tray.ContextMenu.MenuItems[1].Text=T(worker.Live?"Pause":"Start");}
 void Pause(){
  diagnostics.Add("paused");worker.Live=false;RefreshTray();mode.Text=T("PAUSIERT");mode.ForeColor=Readable(Lilac,Bg);start.Text=T("Start");start.BackColor=Lilac;
  tray.Text=Brand+" · "+T("Pausiert");start.ForeColor=Contrast(Lilac);ShowSave("Automatisch gespeichert");
 }
 void SafeApply(bool live){
  try{Apply(live);}catch(Exception ex){diagnostics.Error("apply",ex);Pause();Log("Einstellungen · "+ex.GetType().Name+" · pausiert");}
 }
 Settings Snapshot(){
  return new Settings{Folder=folder.Text.Trim().Trim(new char[]{(char)34}),RetrySeconds=Retry,RequeueSeconds=WaitSeconds,Role=ProfileRole,Swap=OutgoingMode,AcceptFriends=IncomingPolicy>0,Policy=IncomingPolicy,
   Secondary=profiles[selected].Secondary,OtherPicks=profiles[selected].OtherPicks,
   Spell1=Engine.SpellIds[spell1.SelectedIndex],Spell2=Engine.SpellIds[spell2.SelectedIndex],Chat=chat.Checked,Message=line.Text.Trim(),EndChat=endChat.Checked,EndMessage=endLine.Text.Trim(),
   Picks=champs.Take(3).Select(b=>b.Text.Trim()).ToArray(),Bans=champs.Skip(3).Select(b=>values[b]).ToArray(),
   Hover=flags[0].Checked,Pick=flags[1].Checked,Ban=flags[2].Checked,Accept=flags[3].Checked,TrayOnly=flags[4].Checked,Delay=times.Select(t=>t.Value*50).ToArray()};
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
   if((c.Chat&&c.Message=="")||(c.EndChat&&c.EndMessage=="")){Log("Bitte einen Chattext eintragen.");return;}
   if(c.Spell1>0&&c.Spell1==c.Spell2){Log("Bitte zwei verschiedene Spells wählen.");return;}
   if(champs.Any(b=>b.Text.Trim()!=""&&!roster.Contains(b.Text.Trim()))){Log("Champion aus der Liste wählen.");return;}
  }
  try{Persist(c);}catch(Exception ex){Log("Speichern fehlgeschlagen · "+ex.GetType().Name);return;}
  worker.Config=c;
  if(live){
   diagnostics.Options(c,true);worker.Live=true;RefreshTray();mode.Text=T("AKTIV");mode.ForeColor=Readable(Mint,Bg);start.Text=T("Pause");start.BackColor=Mint;
   tray.Text=Brand+" · "+T("Aktiv");start.ForeColor=Contrast(Mint);ShowSave("Aktiv · Änderungen nach Pause und Start");
  }
  Log(live?"Aktiv · "+SwapInfo(c):"Gespeichert");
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
  worker.Report=diagnostics;diagnostics.Add("session start");
  InitProfiles();ReadLanguage();Text=Brand+" "+Updates.Current;Font=new Font("Segoe UI",11);BackColor=Bg;ForeColor=Ink;
  AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
  CreateLayout();ConfigurePages();
  bool[] values={initial.Hover,initial.Pick,initial.Ban,initial.Accept,initial.TrayOnly};for(int i=0;i<5;i++)flags[i].Checked=values[i];
  var tools=CardAt(logs,0,0,720,82);
  Hint(Btn(tools,"Auswahl kopieren",18,19,238,()=>CopyLog(false)),"Strg + C kopiert die Auswahl. Vor dem Teilen auf Namen prüfen.");
  Btn(tools,"Alles kopieren",268,19,210,()=>CopyLog(true));
  var export=Btn(tools,"Exportieren",490,19,212,ExportLog);export.Font=new Font(Font,FontStyle.Bold);export.ForeColor=Mint;
  events=Add(logs,new ListBox(),0,98,720,300);
  events.BackColor=Card;events.BorderStyle=BorderStyle.None;events.HorizontalScrollbar=true;
  events.SelectionMode=SelectionMode.MultiExtended;
  events.KeyDown+=(o,e)=>{if(e.Control&&e.KeyCode==Keys.C){CopyLog(false);e.SuppressKeyPress=true;}};
  Hint(events,"Strg + C kopiert die Auswahl. Vor dem Teilen auf Namen prüfen.");
  copyStatus=LabelAt(logs,"",0,408,720,38,Muted,9);
  tray.Icon=Icon;tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Öffnen",(o,e)=>OpenWindow()),new MenuItem("Start",(o,e)=>{bool starting=!worker.Live;SafeApply(true);if(starting&&!worker.Live)OpenWindow();}),new MenuItem("Beenden",(o,e)=>Close())});
  tray.ContextMenu.Popup+=(o,e)=>RefreshTray();
  tray.DoubleClick+=(o,e)=>OpenWindow();tray.Visible=true;
  Resize+=(o,e)=>{if(WindowState==FormWindowState.Minimized&&flags[4].Checked)Hide();};
  popup.Face=Face;popup.Choose=name=>FinishSearch(name);Controls.Add(popup);
  Deactivate+=(o,e)=>FinishSearch();
  foreach(Control section in new Control[]{this,draft,logs,options})section.MouseDown+=(o,e)=>FinishSearch();
  foreach(var section in draft.Controls.OfType<Panel>())section.MouseDown+=(o,e)=>FinishSearch();
  worker.Portrait=(name,data)=>Ui(()=>SetPortrait(name,data));
  FormClosed+=(o,e)=>{foreach(var img in faces.Values)img.Dispose();faces.Clear();};
  FormClosing+=(o,e)=>{FinishSearch();timer.Stop();worker.Shutdown();tray.Visible=false;tray.Dispose();};
  worker.Warn=message=>Ui(()=>{if(!worker.Live||testing)return;try{tray.ShowBalloonTip(4500,Brand,MessageText(message),ToolTipIcon.Warning);}catch(Exception ex){diagnostics.Error("notification",ex);}});
  worker.Config=initial;worker.Log=s=>Ui(()=>Log(s));worker.Paused=()=>Ui(Pause);
  worker.Status=s=>Ui(()=>{currentStatus=s;RenderStatus();});
  worker.Roster=arr=>Ui(()=>SetRoster(arr));
  ActiveControl=draftTab;
  LoadIcons();BuildProfiles();BindLanguage(this);loading=false;Pause();RefreshDesign();RenderLanguage();Log("Pausiert · keine automatischen Aktionen");
  if(!testing&&!firstLaunch&&Environment.GetCommandLineArgs().Contains("--minimized"))Shown+=(o,e)=>WindowState=FormWindowState.Minimized;
  if(initial.Recovery!=null)Log(initial.Recovery);
  if(!testing&&Updates.RolledBack())Log("Vorherige Version wiederhergestellt");
  if(firstLaunch)Shown+=(o,e)=>FirstLanguage();
  if(!testing)Shown+=(o,e)=>new Thread(worker.Run){IsBackground=true}.Start();
  Shown+=(o,e)=>{if(!testing)Updates.Cleanup();StartUpdateChecks();};
 }
 [STAThread] public static void Main(string[] args){
  if(Updates.Replace(args))return;
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  bool unique;
  using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,"DuoLinkDesktop_Show"))
  using(var gate=new Mutex(true,"DuoLinkDesktop_4351",out unique)){
   if(!unique){signal.Set();return;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);var window=new Window();
   window.Shown+=(o,e)=>{window.WatchOpen(signal);Updates.ConfirmLaunch(args);};
   Application.Run(window);
  }
 }
}
