using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
public partial class Window {
 Panel design,currentPage;
 Button designTab;
 int theme;
 string[] custom={"#10111B","#1E2031","#BFA9FF","#75E5C7","#EFF0FF"};
 readonly string[][] themes={
  new[]{"#10111B","#1E2031","#BFA9FF","#75E5C7","#EFF0FF"},
  new[]{"#1A1231","#302249","#FFAFDA","#99E5FC","#FFF2FC"},
  new[]{"#110C13","#291722","#FF6889","#EEC99A","#FFF3EC"},
  new[]{"#081728","#112D44","#72D4FF","#F8CD82","#ECFAFF"},
  new[]{"#081D1C","#163634","#84E8AE","#FCD883","#E7FFF3"},
  new[]{"#1E1F22","#2B2D31","#9EA9FF","#72DBAD","#E3E5E8"}
 };
 readonly string[] schemeNames={"Klassisch","Spirit Blossom","Black Rose","Wintersegen","Elderwood","Eigene Farben","Dark Mode"};
 ComboBox scheme,part;
 TextBox hex;
 TrackBar[] rgb=new TrackBar[3];
 TextBox[] levels=new TextBox[3];
 Label preview,colorHint;
 bool syncing;
 readonly Dictionary<Control,Color[]> original=new Dictionary<Control,Color[]>();
 static bool ValidHex(string s){return s!=null&&System.Text.RegularExpressions.Regex.IsMatch(s,"^#[0-9A-Fa-f]{6}$");}
 static Color ColorOf(string s){return Color.FromArgb(Convert.ToInt32(s.Substring(1,2),16),Convert.ToInt32(s.Substring(3,2),16),Convert.ToInt32(s.Substring(5,2),16));}
 static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
 static double Lum(Color c){Func<double,double> f=x=>x<=10?x/3294.6:Math.Pow((x/255+.055)/1.055,2.4);return f(c.R)*.2126+f(c.G)*.7152+f(c.B)*.0722;}
 internal static Color Contrast(Color c){return Lum(c)>.179?Color.Black:Color.White;}
 static Color Readable(Color text,Color bg){double a=Lum(text)+.05,b=Lum(bg)+.05;return Math.Max(a/b,b/a)>=4.5?text:Contrast(bg);}
 static Color Mix(Color a,Color b,int amount){return Color.FromArgb((a.R*(100-amount)+b.R*amount)/100,(a.G*(100-amount)+b.G*amount)/100,(a.B*(100-amount)+b.B*amount)/100);}
 void BuildDesign(){
  design=Add(this,new Panel(),22,122,696,371);
  designTab=Btn(this,"Design",632,12,86,()=>Page(design));
  LabelAt(design,"Farbschema",6,4,260,32,Lilac,13,true);
  scheme=List(design,6,46,279,schemeNames,theme);
  LabelAt(design,"Farbe bearbeiten",6,96,270,24,Ink,10,true);
  part=List(design,6,130,279,new[]{"Hintergrund","Flächen","Auswahl","Akzent","Text"},2);
  hex=Add(design,new TextBox(),6,184,126,30);hex.BackColor=Card;hex.MaxLength=7;
  preview=LabelAt(design,"",146,181,139,32,Ink,10,true);preview.TextAlign=ContentAlignment.MiddleCenter;
  colorHint=LabelAt(design,"",6,217,310,30,Muted,9);
  for(int i=0;i<3;i++){
   LabelAt(design,new[]{"Rot","Grün","Blau"}[i],318,48+i*70,62,32,Ink);
   int channel=i;
   var field=levels[i]=Add(design,new TextBox(),640,50+i*70,54,30);
   field.Name="RGB"+i;field.MaxLength=16;field.BackColor=Card;field.TextAlign=HorizontalAlignment.Center;
   field.Click+=(o,e)=>field.SelectAll();
   field.KeyPress+=(o,e)=>{if(!char.IsControl(e.KeyChar)&&!char.IsDigit(e.KeyChar)&&e.KeyChar!='-')e.Handled=true;};
   field.TextChanged+=(o,e)=>{
    if(syncing||field.Text==""||field.Text=="-")return;
    long n;
    if(!long.TryParse(field.Text,out n)){field.Text=rgb[channel].Value.ToString();return;}
    int bounded=(int)Math.Max(0L,Math.Min(255L,n));
    rgb[channel].Value=bounded;
    if(field.Text!=bounded.ToString())field.Text=bounded.ToString();
    field.SelectionStart=field.TextLength;
   };
   field.Leave+=(o,e)=>{syncing=true;field.Text=rgb[channel].Value.ToString();syncing=false;};
   field.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter){rgb[channel].Focus();e.SuppressKeyPress=true;}};
   var bar=rgb[i]=Add(design,new TrackBar(),373,46+i*70,267,40);bar.TickStyle=TickStyle.None;bar.Maximum=255;
   bar.ValueChanged+=(o,e)=>{if(!syncing)EditColor(Color.FromArgb(rgb[0].Value,rgb[1].Value,rgb[2].Value),true);};
  }
  Btn(design,"Dark Mode",6,260,150,()=>scheme.SelectedIndex=6);

  Btn(design,"Eigene Farben zurücksetzen",6,324,245,()=>{custom=(string[])themes[0].Clone();theme=5;RefreshDesign();AutoSave();});
  scheme.SelectedIndexChanged+=(o,e)=>{if(!syncing){theme=scheme.SelectedIndex;RefreshDesign();AutoSave();}};
  part.SelectedIndexChanged+=(o,e)=>RefreshDesign();
  hex.TextChanged+=(o,e)=>{
   if(syncing)return;var s=hex.Text.StartsWith("#")?hex.Text:"#"+hex.Text;
   if(ValidHex(s))EditColor(ColorOf(s),false);else colorHint.Text="Bitte sechs Hex-Ziffern eingeben.";
  };
  hex.Leave+=(o,e)=>RefreshDesign();
 }
 void EditColor(Color c,bool rewrite){
  if(theme!=5)custom=(string[])themes[theme==6?5:theme].Clone();
  custom[part.SelectedIndex]=Hex(c);theme=5;RefreshDesign(rewrite);AutoSave();
 }
 void PaintTree(Control c){
  if(!original.ContainsKey(c))original[c]=new[]{c.BackColor,c.ForeColor};
  var p=original[c];string back=Hex(p[0]),fore=Hex(p[1]);
  c.BackColor=back=="#1E2031"?Card:back=="#35364E"||back=="#32354C"?Field:Bg;
  c.ForeColor=Readable(fore=="#BFA9FF"?Lilac:fore=="#75E5C7"?Mint:fore=="#B9BDD5"||fore=="#9295AF"?Muted:fore=="#FF9DAF"?Color.FromArgb(255,157,175):Ink,c.BackColor);
  foreach(Control child in c.Controls)PaintTree(child);
 }
 void RefreshDesign(bool rewrite=true){
  syncing=true;SuspendLayout();
  try{
   var palette=theme==5?custom:themes[theme==6?5:theme];scheme.SelectedIndex=theme;
   Bg=ColorOf(palette[0]);Card=ColorOf(palette[1]);Lilac=ColorOf(palette[2]);Mint=ColorOf(palette[3]);Ink=ColorOf(palette[4]);
   Muted=Readable(Mix(Ink,Bg,22),Bg);Field=Mix(Card,Contrast(Card),16);FocusField=Lilac;
   PaintTree(this);Page(currentPage);UpdateProfiles();
   popup.BackColor=Card;popup.ForeColor=Lilac;
   start.BackColor=worker.Live?Mint:Lilac;start.ForeColor=Contrast(start.BackColor);
   mode.ForeColor=Readable(start.BackColor,Bg);installButton.BackColor=Mint;installButton.ForeColor=Contrast(Mint);
   var v=palette[part.SelectedIndex];var c=ColorOf(v);if(rewrite)hex.Text=v;
   preview.Text=v;preview.BackColor=c;preview.ForeColor=Contrast(c);
   colorHint.Text="";
   for(int i=0;i<3;i++){rgb[i].Value=new[]{c.R,c.G,c.B}[i];levels[i].Text=rgb[i].Value.ToString();}
  }finally{ResumeLayout();syncing=false;}
 }
}
