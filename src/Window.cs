using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Window:Form {
 static readonly Color Bg=Color.FromArgb(16,17,27),Card=Color.FromArgb(30,32,49),Ink=Color.FromArgb(239,240,255),Muted=Color.FromArgb(185,189,213),Lilac=Color.FromArgb(191,169,255),Mint=Color.FromArgb(117,229,199);
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PocketDraft","desktop.json");
 internal static void TestFile(string path){file=path;}
 Settings initial=Settings.Load(file);
 Worker worker=new Worker();
 NotifyIcon tray=new NotifyIcon();
 Panel draft,options,extra;
 ComboBox secondary,trust,spell1,spell2;
 CheckBox chat;TextBox line,tag;
 ComboBox[] backups=new ComboBox[3];
 Button update;
 void Page(Panel show){foreach(var p in new[]{draft,options,extra})p.Visible=p==show;}

 ComboBox[] champs=new ComboBox[6];CheckBox[] flags=new CheckBox[5];
 ComboBox role,swap;TextBox folder;
 TrackBar[] times=new TrackBar[5];
 Label status,mode;Button start,save;
 ListBox events;

 string[] roles={"utility","bottom","middle","top","jungle",""};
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
 void Log(string text){events.Items.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"    "+text);if(events.Items.Count>80)events.Items.RemoveAt(80);}
 void OpenWindow(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Pause(){
  worker.Live=false;mode.Text="VORSCHAU";mode.ForeColor=Lilac;start.Text="Live aktivieren";start.BackColor=Lilac;
  tray.Text="Pocket Draft · Vorschau";extra.Enabled=draft.Enabled=options.Enabled=save.Enabled=true;
 }
 void SafeApply(bool live){
  try{Apply(live);}catch(Exception ex){Pause();Log("Einstellungen · "+ex.GetType().Name+" · pausiert");}
 }
 void Apply(bool live){
  if(worker.Live){Pause();Log("Pausiert");return;}
  if(loading)return;
  var c=new Settings{Folder=folder.Text.Trim().Trim(new char[]{(char)34}),Role=roles[role.SelectedIndex],Swap=swap.SelectedIndex,AcceptFriends=trust.SelectedIndex!=0,Trust=trust.SelectedIndex,DuoTag=tag.Text.Trim(),
   Secondary=secondary.SelectedIndex==0?"":roles[secondary.SelectedIndex-1],OtherPicks=backups.Select(b=>b.Text.Trim()).ToArray(),
   Spell1=Engine.SpellIds[spell1.SelectedIndex],Spell2=Engine.SpellIds[spell2.SelectedIndex],Chat=chat.Checked,Message=line.Text.Trim(),
   Picks=champs.Take(3).Select(b=>b.Text.Trim()).ToArray(),Bans=champs.Skip(3).Select(b=>b.Text.Trim()).ToArray(),
   Hover=flags[0].Checked,Pick=flags[1].Checked,Ban=flags[2].Checked,Accept=flags[3].Checked,Tray=flags[4].Checked,Delay=times.Select(t=>t.Value*50).ToArray()};
  if(c.Folder.Length==0){Log("Bitte einen lokalen League-Ordner wählen.");return;}
  if(live){
   if(!worker.Connected||worker.Config.Folder!=c.Folder){Log("Ordner unter Timing prüfen, Vorschau speichern und auf Verbindung warten.");return;}
   if(c.Chat&&c.Message==""){Log("Bitte einen Chattext eintragen.");return;}
   if(c.Trust==1&&c.DuoTag!=""&&!c.DuoTag.Contains("#")){Log("Bitte Riot-ID samt #Tag eingeben.");return;}
   if(c.Spell1>0&&c.Spell1==c.Spell2){Log("Bitte zwei verschiedene Spells wählen.");return;}
   if(c.Secondary!=""&&(c.Role==""||c.Role==c.Secondary||!c.OtherPicks.Any(x=>x!=""))){Log("Andere Zweitrolle und mindestens einen Pick wählen.");return;}
   if(champs.Concat(backups).Any(b=>b.Text.Trim()!=""&&!b.Items.Contains(b.Text.Trim()))){Log("Champion aus der Liste wählen.");return;}
   if(((c.Pick||c.Hover)&&!c.Picks.Any(n=>n!=""))||(c.Ban&&!c.Bans.Any(n=>n!=""))){Log("Auswahl fehlt. Pick oder Ban ergänzen oder deaktivieren.");return;}
   if(MessageBox.Show(this,"Automatisierung kann zu einer Kontosperre führen. Aktive Funktionen gelten auch bei minimiertem Fenster. Jetzt starten?"+(c.Chat?"\nEinmal pro Draft an dein Team: "+c.Message:""),"Pocket Draft",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||!worker.Connected)return;
  }
  try{c.Save(file);}catch{Log("Speichern fehlgeschlagen · Einstellungen unverändert");return;}
  worker.Config=c;
  if(live){
   worker.Live=true;mode.Text="LIVE";mode.ForeColor=Mint;start.Text="Pausieren";start.BackColor=Mint;
   tray.Text="Pocket Draft · LIVE";extra.Enabled=draft.Enabled=options.Enabled=save.Enabled=false;
  }
  Log(live?"Live aktiv · zum Ändern pausieren":"Vorschau gespeichert");
 }
 public Window(){
  Text="Pocket Draft 0.4.1";Font=new Font("Segoe UI",10);BackColor=Bg;ForeColor=Ink;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(740,650);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
  LabelAt(this,"Pocket Draft",23,10,212,41,Ink,21,true);
  status=LabelAt(this,"Verbinde …",25,50,430,23,Muted);
  mode=LabelAt(this,"VORSCHAU",225,20,115,26,Lilac,10,true);
  draft=Add(this,new Panel(),22,85,696,371);options=Add(this,new Panel(),22,85,696,371);options.Hide();
  extra=Add(this,new Panel(),22,85,696,371);extra.Hide();
  Btn(this,"Draft",345,16,85,()=>Page(draft));
  Btn(this,"Duo && Chat",438,16,125,()=>Page(extra));
  Btn(this,"Timing && Ordner",571,16,147,()=>Page(options));
  update=Btn(this,"Updates",308,462,125,()=>CheckUpdate(false));
  for(int i=0;i<2;i++){
   var card=Add(draft,new Panel(),i*355,0,341,201);card.BackColor=Card;
   LabelAt(card,i==0?"Picks":"Bans",15,7,128,29,i==0?Lilac:Color.FromArgb(255,157,175),13,true);
   for(int j=0;j<3;j++){
    LabelAt(card,j==0?"Priorität":"Backup "+j,15,44+j*36,87,26,Muted);
    var b=champs[i*3+j]=Add(card,new ComboBox(),103,45+j*36,221,28);
    b.BackColor=Bg;b.FlatStyle=FlatStyle.Flat;b.AutoCompleteMode=AutoCompleteMode.SuggestAppend;b.AutoCompleteSource=AutoCompleteSource.ListItems;
    b.Text=(i==0?initial.Picks:initial.Bans)[j];b.MaxDropDownItems=12;
   }
   if(i==0){flags[0]=Add(card,new CheckBox(),16,158,138,31," Hover");flags[1]=Add(card,new CheckBox(),161,158,163,31," Lock-in");}
   else flags[2]=Add(card,new CheckBox(),16,158,300,31," Ban automatisch bestätigen");
  }
  var row=Add(draft,new Panel(),0,214,696,89);row.BackColor=Card;
  LabelAt(row,"Tauschanfrage",15,6,220,28,Ink,11,true);
  swap=List(row,15,43,222,new[]{"Aus","Pickreihenfolge","Rolle"},initial.Swap);
  LabelAt(row,"→ First Pick",248,39,112,30,Lilac);
  LabelAt(row,"Eingehende Swaps",370,6,301,28,Ink,11,true);
  trust=List(row,370,43,305,new[]{"Manuell","Nur mein Duo","Alle Freunde"},initial.AcceptFriends?Math.Min(2,Math.Max(1,initial.Trust)):0);
  flags[3]=Add(draft,new CheckBox(),3,320,290,31," Auto-Accept Queue");
  LabelAt(draft,"Draft aktiv für",365,320,132,28,Muted);
  role=List(draft,502,321,194,new[]{"Support","Bot","Mid","Top","Jungle","Alle Rollen"},Math.Max(0,Array.IndexOf(roles,initial.Role)));
  string[] names={"Hover","Lock-in","Ban","Swap","Auto-Accept"};
  for(int i=0;i<5;i++){
   LabelAt(options,names[i],4,i*44,150,33,Ink);
   var l=LabelAt(options,"",573,i*44,120,33,Lilac);
   var t=times[i]=Add(options,new TrackBar(),154,i*44,400,40);t.Maximum=100;t.TickStyle=TickStyle.None;t.Value=initial.Delay[i]/50;
   Action update=()=>l.Text=t.Value==0?"Sofort":(t.Value*50)+" ms";t.ValueChanged+=(o,e)=>update();update();
  }
  LabelAt(options,"Ordner mit LeagueClient.exe",4,219,420,27,Muted);
  folder=Add(options,new TextBox(),4,253,540,28,initial.Folder);folder.BackColor=Card;
  Btn(options,"Auswählen",553,247,140,()=>{using(var dlg=new FolderBrowserDialog()){if(dlg.ShowDialog()==DialogResult.OK)folder.Text=dlg.SelectedPath;}});
  flags[4]=Add(options,new CheckBox(),5,302,685,30," Beim Minimieren im Infobereich neben der Uhr weiterlaufen");
  LabelAt(options,"Doppelklick aufs Symbol öffnet das Fenster. X beendet Pocket Draft.",5,336,685,30,Muted,9);
  LabelAt(extra,"Nur mein Duo   /   Riot-ID mit #Tag",4,0,490,28,Lilac,11,true);
  tag=Add(extra,new TextBox(),4,34,344,28,initial.DuoTag);tag.BackColor=Card;
  LabelAt(extra,"Leer = aktueller Freund in der Zweiergruppe",362,31,332,33,Muted,9);
  LabelAt(extra,"Zweitrolle und Picks",4,75,400,27,Lilac,11,true);
  secondary=List(extra,4,109,138,new[]{"Aus","Support","Bot","Mid","Top","Jungle"},initial.Secondary==""?0:Math.Max(0,Array.IndexOf(roles,initial.Secondary)+1));
  for(int i=0;i<3;i++){
   var b=backups[i]=Add(extra,new ComboBox(),152+i*181,109,171,28);b.BackColor=Card;b.FlatStyle=FlatStyle.Flat;b.AutoCompleteMode=AutoCompleteMode.SuggestAppend;b.AutoCompleteSource=AutoCompleteSource.ListItems;b.Text=initial.OtherPicks[i];
   LabelAt(extra,i==0?"Priorität":"Backup "+i,152+i*181,137,165,21,Muted,9);
  }
  LabelAt(extra,"Summoner Spells",4,168,470,27,Lilac,11,true);
  spell1=List(extra,4,203,230,Engine.SpellNames,Math.Max(0,Array.IndexOf(Engine.SpellIds,initial.Spell1)));
  spell2=List(extra,248,203,230,Engine.SpellNames,Math.Max(0,Array.IndexOf(Engine.SpellIds,initial.Spell2)));
  LabelAt(extra,"Slot 1  /  Slot 2",500,201,180,28,Muted);
  chat=Add(extra,new CheckBox(),4,247,650,32," Insta-Chat   ·   einmal pro Championauswahl ans Team");chat.Checked=initial.Chat;
  line=Add(extra,new TextBox(),4,287,682,28,initial.Message);line.BackColor=Card;line.MaxLength=200;
  LabelAt(extra,"Maximal 200 Zeichen. In der Vorschau wird nichts gesendet.",4,324,680,27,Muted,9);
  bool[] values={initial.Hover,initial.Pick,initial.Ban,initial.Accept,initial.Tray};for(int i=0;i<5;i++)flags[i].Checked=values[i];
  save=Btn(this,"Vorschau speichern",22,462,194,()=>SafeApply(false));
  start=Btn(this,"Live aktivieren",535,462,183,()=>SafeApply(true));start.ForeColor=Bg;
  LabelAt(this,"Aktivität",23,511,220,26,Muted,10,true);
  events=Add(this,new ListBox(),22,542,696,94);events.BackColor=Card;events.BorderStyle=BorderStyle.None;events.HorizontalScrollbar=true;
  tray.Icon=Icon;tray.ContextMenu=new ContextMenu(new[]{new MenuItem("Öffnen",(o,e)=>OpenWindow()),new MenuItem("Pausieren",(o,e)=>{Pause();Log("Über Tray pausiert");}),new MenuItem("Beenden",(o,e)=>Close())});
  tray.DoubleClick+=(o,e)=>OpenWindow();tray.Visible=true;
  Resize+=(o,e)=>{if(WindowState==FormWindowState.Minimized&&flags[4].Checked)Hide();};
  FormClosing+=(o,e)=>{worker.Live=false;worker.Stop=true;tray.Visible=false;tray.Dispose();};
  worker.Config=initial;worker.Log=s=>Ui(()=>Log(s));worker.Paused=()=>Ui(Pause);
  worker.Status=s=>Ui(()=>status.Text=s);
  worker.Roster=arr=>Ui(()=>{foreach(var b in champs.Concat(backups)){var name=b.Text;b.BeginUpdate();b.Items.Clear();b.Items.AddRange(arr);b.Text=name;b.EndUpdate();}});
  loading=false;Pause();Log("Vorschau · keine automatischen Aktionen");
  Shown+=(o,e)=>new Thread(worker.Run){IsBackground=true}.Start();
  Shown+=(o,e)=>{if(Path.GetFileName(Application.ExecutablePath)=="PocketDraft.exe"){try{File.Delete(Updates.Here("PocketDraft.next.exe"));}catch{} CheckUpdate(true);}};
 }
 [STAThread] public static void Main(string[] args){
  if(Updates.Replace(args))return;
  bool unique;using(var gate=new Mutex(true,"PocketDraftDesktop_4351",out unique)){
   if(!unique){MessageBox.Show("Pocket Draft läuft bereits. Schau im Infobereich neben der Uhr nach.");return;}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Window());
  }
 }
}
