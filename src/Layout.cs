using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Window {
 Panel queuePage,updatesPage,rail,duoPage,chatPage,timing,spellCard;
 Label heading;
 bool compact;
 int height,pageY;
 readonly Dictionary<Panel,Button> navigation=new Dictionary<Panel,Button>();

 Panel CardAt(Control parent,int x,int y,int w,int h){
  var card=Add(parent,new Panel(),x,y,w,h);card.BackColor=Card;return card;
 }
 Panel Section(string name,string hint,int index){
  var p=Add(this,new Panel(),250,pageY,720,448);p.Visible=false;
  int pitch=compact?46:51;
  int position=navigation.Count;
  var b=Btn(rail,name,14,(compact?207:232)+pitch*position+(position>=5?14:0),194,()=>Page(p));
  b.Height=Math.Max(44,pitch-5);b.TextAlign=ContentAlignment.MiddleLeft;b.Padding=new Padding(43,0,0,0);
  b.Paint+=(o,a)=>DrawSymbol(a.Graphics,b,index);
  navigation.Add(p,b);Hint(b,hint);
  return p;
 }
 static void DrawSymbol(Graphics g,Button b,int index){
  g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  g.TranslateTransform(15,b.Height/2-9);
  using(var pen=new Pen(b.ForeColor,1.65f)){
   switch(index){
    case 0:for(int n=0;n<4;n++)g.DrawRectangle(pen,n%2*11,n/2*11,7,7);break;
    case 1:g.DrawLine(pen,0,5,18,5);g.DrawLines(pen,new[]{new Point(13,0),new Point(18,5),new Point(13,10)});g.DrawLine(pen,0,14,18,14);g.DrawLines(pen,new[]{new Point(5,9),new Point(0,14),new Point(5,19)});break;
    case 2:g.DrawPolygon(pen,new[]{new Point(0,1),new Point(18,1),new Point(18,14),new Point(8,14),new Point(2,18),new Point(2,14),new Point(0,14)});g.DrawLine(pen,4,7,14,7);break;
    case 3:g.DrawEllipse(pen,0,0,18,18);g.DrawLines(pen,new[]{new Point(9,3),new Point(9,9),new Point(14,12)});break;
    case 4:for(int n=0;n<3;n++){int y=n*7+2,x=n==1?11:3;g.DrawLine(pen,0,y,x,y);g.DrawEllipse(pen,x,y-2,4,4);g.DrawLine(pen,x+4,y,18,y);}break;
    case 8:g.DrawLine(pen,9,0,9,12);g.DrawLines(pen,new[]{new Point(3,6),new Point(9,12),new Point(15,6)});g.DrawLine(pen,1,17,17,17);break;
    case 7:g.DrawArc(pen,0,0,18,18,-65,294);g.DrawLines(pen,new[]{new Point(8,0),new Point(14,1),new Point(13,7)});break;
    case 5:g.DrawEllipse(pen,0,3,14,14);g.DrawEllipse(pen,6,0,12,12);break;
    default:for(int n=0;n<3;n++){g.DrawLine(pen,0,n*7+2,2,n*7+2);g.DrawLine(pen,6,n*7+2,18,n*7+2);}break;
   }
  }
  g.ResetTransform();
 }
 void Page(Panel show){
  bool enteringUpdates=show==updatesPage&&currentPage!=show;
  FinishSearch();currentPage=show;
  foreach(var pair in navigation){
   var b=pair.Value;bool on=pair.Key==show;
   pair.Key.Visible=on;b.BackColor=on?Lilac:Card;b.ForeColor=on?Contrast(Lilac):Readable(Ink,Card);
   b.FlatAppearance.MouseOverBackColor=on?Lilac:Mix(Card,Contrast(Card),9);
  }
  heading.Text=navigation[show].Text;
  if(enteringUpdates)OnUpdatePage();
 }
 TextBox TextField(Panel card,int x,int y,int width,string value){
  var frame=Add(card,new Panel(),x,y,width,46);frame.BackColor=Bg;
  var input=Add(frame,new TextBox(),12,11,width-24,28,value);
  input.BorderStyle=BorderStyle.None;input.Top=(frame.Height-input.Height)/2;
  frame.Cursor=Cursors.IBeam;frame.Click+=(o,e)=>input.Focus();
  frame.Paint+=(o,e)=>{using(var pen=new Pen(input.Focused?Lilac:Mix(Card,Ink,22)))e.Graphics.DrawRectangle(pen,0,0,width-1,45);};
  input.GotFocus+=(o,e)=>frame.Invalidate();input.LostFocus+=(o,e)=>frame.Invalidate();
  return input;
 }
 void CreateLayout(){
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  compact=area.Height<820;height=compact?658:754;pageY=compact?98:115;
  AutoScroll=true;ClientSize=new Size(Math.Min(1000,area.Width-20),Math.Min(height,area.Height-54));
  rail=CardAt(this,0,0,222,height);
  rail.Paint+=(o,e)=>{
   int y=(compact?207+46*5:232+51*5)+5;
   using(var pen=new Pen(Mix(Card,Ink,16)))e.Graphics.DrawLine(pen,20,y,202,y);
  };
  LabelAt(rail,"Suppinis",22,13,190,37,Mint,19,true);
  LabelAt(rail,"Auto Accept Tool",24,49,185,24,Muted,10);
  heading=LabelAt(this,"",250,compact?10:21,299,43,Ink,20,true);

  flags[3]=Add(this,new AcceptToggle(),556,compact?10:21,228,52,"Auto-Accept");
  flags[3].Font=new Font("Segoe UI",11,FontStyle.Bold);flags[3].ForeColor=Mint;flags[3].BackColor=Card;
  start=Btn(this,"Start",800,compact?10:21,170,()=>SafeApply(true));start.Height=52;
  start.Font=new Font("Segoe UI",12,FontStyle.Bold);
  mode=LabelAt(this,"PAUSIERT",804,compact?64:75,162,22,Lilac,9,true);mode.TextAlign=ContentAlignment.MiddleCenter;
  var overview=Btn(this,"Übersicht",630,height-55,158,Overview);
  overview.Name="Overview";overview.Height=44;overview.Font=new Font("Segoe UI",10);
  Hint(flags[3],"Nimmt ein gefundenes Spiel automatisch an.");
  Hint(start,"Zum Übernehmen der Änderungen auf „Pause“ und dann auf „Start“ klicken.");
  draft=Section("Draft","Championauswahl und Beschwörerzauber",0);
  draftTab=navigation[draft];
  queuePage=Section("Queue","Matchannahme und erneute Suche",7);
  duoPage=Section("Gruppe && Tausch","Premades und Tauschanfragen",1);
  chatPage=Section("Chat","Nachrichten für dieses Profil",2);
  timing=Section("Timing","Verzögerungen für alle Profile",3);
  options=Section("Einstellungen","Sprache, League-Ordner und Windows",4);
  design=Section("Design","Farben für die gesamte App",5);
  updatesPage=Section("Updates","Updateprüfung und Versionsverlauf",8);
  logs=Section("Logs","Die letzten 300 Meldungen dieser Sitzung",6);
  status=LabelAt(this,"Verbinde …",250,height-91,350,34,Mint,10,true);status.Name="Connection";
  activeHint=LabelAt(this,"",605,height-91,365,34,Muted,9);activeHint.TextAlign=ContentAlignment.MiddleRight;
  recent=LabelAt(this,"",250,height-54,370,40,Muted,10);recent.Name="Recent";recent.Cursor=Cursors.Hand;recent.Click+=(o,e)=>Page(logs);
  if(!compact)LabelAt(rail,"Version "+Updates.Current,24,height-44,182,30,Muted,9);
  BuildDesign();BuildUpdates();Page(draft);
 }
 void ConfigurePages(){
  for(int i=0;i<2;i++){
   var card=CardAt(draft,i*370,0,350,290);
   LabelAt(card,i==0?"Picks":"Bans",19,12,240,34,i==0?Lilac:Color.FromArgb(255,157,175),15,true);
   for(int j=0;j<3;j++){
    LabelAt(card,j==0?"Erste Wahl":"Ersatz "+j,18,58+j*58,92,42,Muted,10);
    champs[i*3+j]=Champion(card,110,56+j*58,224,(i==0?initial.Picks:initial.Bans)[j]);
   }
   if(i==0){flags[0]=Add(card,new CheckBox(),20,233,140,41,"  Hover");flags[1]=Add(card,new CheckBox(),178,233,152,41,"  Lock-in");}
   else {
    flags[2]=Add(card,new CheckBox(),20,233,320,41,"  Ban automatisch bestätigen");
    Hint(flags[2],"Ohne Haken wird der Ban nur vorausgewählt. Du bestätigst ihn selbst.");
   }
  }
  Hint(flags[0],"Zeigt deinem Team deine Championwahl.");
  Hint(flags[1],"Bestätigt deine Wahl, sobald du an der Reihe bist.");
  spellCard=CardAt(draft,0,308,720,132);
  LabelAt(spellCard,"Beschwörerzauber",19,11,410,34,Ink,13,true);
  spell1=SpellList(20,initial.Spell1,"D");spell2=SpellList(408,initial.Spell2,"F");
  Hint(Btn(spellCard,"⇄",326,61,68,ExchangeSpells),"Zauber tauschen");
  for(int side=0;side<2;side++){
   var box=CardAt(duoPage,side*370,0,350,236);
   LabelAt(box,side==0?"Aktuelle Gruppe":"Letztes Spiel",17,10,261,36,side==0?Mint:Lilac,12,true);
   var count=groupCounts[side]=LabelAt(box,"",285,10,48,36,side==0?Mint:Lilac,13,true);
   count.Name="GroupCount"+side;count.TextAlign=ContentAlignment.MiddleCenter;
   for(int i=0;i<4;i++){
    var line=groupRows[side,i]=LabelAt(box,"",16,54+i*44,318,38,Ink,10);
    line.Name="Member"+side+"_"+i;line.UseMnemonic=false;line.BackColor=Bg;
    line.Padding=new Padding(9,0,5,0);
   }
  }
  worker.Duo=(value,last)=>Ui(()=>{currentGroup=value;pastGroup=last;RenderGroups();});
  var row=CardAt(duoPage,0,254,720,194);
  RetryControls(row);
  QueuePage(queuePage);
  LabelAt(row,"Ausgehende Anfrage",22,9,260,42,Ink,11,true);
  swap=List(row,286,15,410,new[]{"Aus","First Pick anfragen","Rolle mit First Pick tauschen","Last Pick fürs Duo → First Pick für mich"},initial.Swap);
  LabelAt(row,"Eingehende Anfragen",22,134,260,42,Ink,11,true);
  trust=List(row,286,140,410,new[]{"Manuell","Gruppe annehmen · Rest manuell","Gruppe annehmen · Rest ablehnen","Alle ablehnen"},PolicyIndex(initial));
  for(int i=0;i<2;i++){
   bool end=i==1;
   var box=CardAt(chatPage,0,232*i,720,216);
   var enabled=Add(box,new CheckBox(),24,19,660,43,end?"  Nach dem Spiel":"  Zu Beginn der Championauswahl");
   enabled.Checked=end?initial.EndChat:initial.Chat;
   string help=end?"Einmal in der Ergebnislobby. Auch Gegner können mitlesen.":"Sendet die Nachricht einmal pro Championauswahl an dein Team.";
   var input=TextField(box,24,81,672,end?initial.EndMessage:initial.Message);
   Hint(enabled,help);Hint(input,help);
   input.Name=end?"EndMessage":"DraftMessage";input.BackColor=Bg;input.MaxLength=200;
   if(end){endLine=input;endChat=enabled;}else{line=input;chat=enabled;}
   var count=LabelAt(box,"",24,145,672,36,Muted);count.TextAlign=ContentAlignment.MiddleRight;
   Action updateCount=()=>count.Text=input.Text.Length+" / 200 "+T("Zeichen");
   redrawLanguage.Add(updateCount);input.TextChanged+=(o,e)=>updateCount();updateCount();
  }
  var delays=CardAt(timing,0,0,720,286);
  LabelAt(delays,"Draft",24,10,660,42,Lilac,14,true);
  DelayRow(delays,0,"Hover",60);
  DelayRow(delays,1,"Lock-in",134);
  DelayRow(delays,2,"Ban",208);
  var requests=CardAt(timing,0,302,720,146);
  LabelAt(requests,"Gruppe && Tausch",24,9,660,41,Mint,14,true);
  DelayRow(requests,3,"Tauschanfrage",66);
  LanguagePage();
  var general=CardAt(options,0,108,720,136);
  LabelAt(general,"League-Ordner",24,10,620,40,Lilac,13,true);
  folder=TextField(general,24,59,491,initial.Folder);folder.BackColor=Bg;
  Btn(general,"Auswählen",531,60,165,()=>{using(var dlg=new FolderBrowserDialog()){if(dlg.ShowDialog()==DialogResult.OK)folder.Text=dlg.SelectedPath;}});
  var win=CardAt(options,0,260,720,188);
  LabelAt(win,"Windows",24,10,320,40,Mint,13,true);
  Btn(win,"Systemdiagnose",376,10,320,ShowHealth).Name="SystemHealth";
  var startup=Add(win,new CheckBox(),24,57,670,48,"  Bei der Anmeldung minimiert und pausiert starten");
  startup.Name="WindowsStartup";BindStartup(startup);
  flags[4]=Add(win,new CheckBox(),24,113,670,48,"  Beim Minimieren nur im Infobereich anzeigen");
 }
 void DelayRow(Panel card,int i,string title,int y){
  LabelAt(card,title,24,y,194,44,Ink,11);
  var l=LabelAt(card,"",570,y,126,44,Lilac,11,true);l.TextAlign=ContentAlignment.MiddleRight;
  var t=times[i]=Add(card,new TrackBar(),220,y,350,44);t.Name="Delay"+i;
  Hint(t,"Verzögerungen für alle Profile");t.Maximum=100;t.TickStyle=TickStyle.None;t.Value=initial.Delay[i]/50;
  Action redraw=()=>l.Text=t.Value==0?T("Sofort"):(t.Value*50)+" ms";
  redrawLanguage.Add(redraw);t.ValueChanged+=(o,e)=>redraw();redraw();
 }
}
