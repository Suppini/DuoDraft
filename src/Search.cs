using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

public static class Finder {
 public static string Key(string value){
  return new string((value??"").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
 }
 public static int Score(string name,string query){
  var s=Key(name);var q=Key(query);
  if(q=="")return 0;
  if(s==q)return 0;
  if(s.StartsWith(q))return 1;
  if(s.Contains(q))return 2;
  if(q.Length<3||q.Length>24||s.Length==0)return 999;
  var d=new int[q.Length+1,s.Length+1];
  for(int i=0;i<=q.Length;i++)d[i,0]=i;
  for(int j=0;j<=s.Length;j++)d[0,j]=j;
  for(int i=1;i<=q.Length;i++)for(int j=1;j<=s.Length;j++){
   int cost=q[i-1]==s[j-1]?0:1;
   d[i,j]=Math.Min(Math.Min(d[i-1,j]+1,d[i,j-1]+1),d[i-1,j-1]+cost);
   if(i>1&&j>1&&q[i-1]==s[j-2]&&q[i-2]==s[j-1])d[i,j]=Math.Min(d[i,j],d[i-2,j-2]+1);
  }
  int best=d[q.Length,s.Length];
  for(int j=Math.Max(2,q.Length-1);j<s.Length;j++)best=Math.Min(best,d[q.Length,j]);
  if(best>(q.Length<5?1:2))return 999;
  return 4*best+(d[q.Length,s.Length]==best?0:1);
 }
 public static string[] Find(IEnumerable<string> all,string text,IEnumerable<string> other){
  var used=new HashSet<string>(other.Select(Key));
  return all.Where(x=>!used.Contains(Key(x))).Select(x=>new{n=x,k=Score(x,text)}).Where(x=>x.k<999).OrderBy(x=>x.k).ThenBy(x=>x.n).Select(x=>x.n).ToArray();
 }
}
public class SuggestionPanel:Control {
 public string EmptyText="Keine Treffer";
 public const int Row=42;
 public int Selected,TopRow;
 public string[] Names=new string[0];
 public Action<string> Choose;
 public Func<string,Bitmap> Face;
 public SuggestionPanel(){DoubleBuffered=true;SetStyle(ControlStyles.Selectable,false);TabStop=false;Visible=false;}
 public void Set(string[] data){Names=data;Selected=TopRow=0;Height=Row*Math.Max(1,Math.Min(6,data.Length))+4;Invalidate();}
 public void MoveBy(int by){
  Selected=Math.Max(0,Math.Min(Names.Length-1,Selected+by));
  TopRow=Math.Max(0,Math.Max(Selected-5,Math.Min(Selected,TopRow)));Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){MoveBy(-3*Math.Sign(e.Delta));}
 protected override void OnMouseMove(MouseEventArgs e){int i=TopRow+(e.Y-2)/Row;if(i>=0&&i<Names.Length&&i!=Selected){Selected=i;Invalidate();}}
 protected override void OnMouseDown(MouseEventArgs e){int i=TopRow+(e.Y-2)/Row;if(e.Button==MouseButtons.Left&&i>=0&&i<Names.Length)Choose(Names[i]);}
 protected override void OnPaint(PaintEventArgs a){
  var g=a.Graphics;g.Clear(BackColor);
  using(var border=new Pen(ForeColor))g.DrawRectangle(border,0,0,Width-1,Height-1);
  if(Names.Length==0)TextRenderer.DrawText(g,EmptyText,Font,new Point(11,10),Window.Contrast(BackColor));
  for(int i=TopRow;i<Math.Min(Names.Length,TopRow+6);i++){
   int y=(i-TopRow)*Row+2;
   if(i==Selected)using(var b=new SolidBrush(ForeColor))g.FillRectangle(b,2,y,Width-4,Row);
   var icon=Face(Names[i]);
   if(icon!=null)g.DrawImage(icon,8,y+5,32,32);
   else TextRenderer.DrawText(g,Names[i].Substring(0,1),Font,new Point(14,y+8),Color.MediumAquamarine);
   TextRenderer.DrawText(g,Names[i],Font,new Rectangle(43,y,Width-50,Row),Window.Contrast(i==Selected?ForeColor:BackColor),TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  }
  if(Names.Length>6)g.FillRectangle(Brushes.MediumAquamarine,Width-5,2+TopRow*(Height-4)/Names.Length,3,Math.Max(6,6*(Height-4)/Names.Length));
 }
}
public partial class Window {
 readonly SuggestionPanel popup=new SuggestionPanel();
 readonly Dictionary<TextBox,PictureBox> previews=new Dictionary<TextBox,PictureBox>();
 readonly Dictionary<TextBox,string> values=new Dictionary<TextBox,string>();
 readonly Dictionary<TextBox,Label> hints=new Dictionary<TextBox,Label>();
 readonly Dictionary<TextBox,Label> clears=new Dictionary<TextBox,Label>();
 string[] roster=new string[0];
 TextBox editing;
 bool writing;
 Bitmap Face(string name){Bitmap b;faces.TryGetValue(name,out b);return b;}
 IEnumerable<TextBox> Slots(){return champs.Where(b=>b!=null);}
 void UpdatePreview(TextBox b){
  var img=Face(b.Text.Trim());
  previews[b].Image=img;previews[b].Invalidate();
  hints[b].Visible=b.Text.Length==0&&!b.Focused;
  clears[b].Text=b.Text==""?"+":"×";
  clears[b].ForeColor=Readable(b.Text==""?Mint:Muted,Bg);
 }
 void Put(TextBox b,string value){
  writing=true;values[b]=value;b.Text=value;writing=false;UpdatePreview(b);
 }
 void FinishSearch(string choice=null,bool cancel=false){
  if(editing==null)return;
  var b=editing;editing=null;popup.Hide();b.Parent.BackColor=Field;
  var value=cancel?values[b]:choice??b.Text.Trim();
  if(value!=""){
   string exact=roster.FirstOrDefault(x=>Finder.Key(x)==Finder.Key(value));
   if(exact!=null)value=exact;
   else if(roster.Length>0){value=values[b];Log("Bitte einen Vorschlag auswählen oder mit Enter bestätigen.");}
   if(values.Any(x=>x.Key!=b&&Finder.Key(x.Value)==Finder.Key(value)&&value!="")){
    Log("Schon ausgewählt · "+value);value=values[b];
   }
  }
  Put(b,value);b.SelectAll();AutoSave();
 }
 void OpenSearch(TextBox b,bool all){
  if(editing!=null&&editing!=b)FinishSearch();
  editing=b;b.Parent.BackColor=FocusField;
  var names=Finder.Find(roster,all?"":b.Text,values.Where(x=>x.Key!=b).Select(x=>x.Value));
  popup.Set(names);popup.Width=Math.Max(234,b.Parent.Width);
  var pos=PointToClient(b.Parent.PointToScreen(Point.Empty));
  popup.Location=new Point(Math.Min(pos.X,ClientSize.Width-popup.Width-12),pos.Y+50);
  if(popup.Bottom>ClientSize.Height-4)popup.Top=pos.Y-popup.Height-4;
  popup.Show();popup.BringToFront();
 }
 Color Field=Color.FromArgb(50,53,76),FocusField=Color.FromArgb(163,138,237);
 TextBox Champion(Control parent,int x,int y,int width,string name){
  var shell=Add(parent,new Panel(),x,y,width,46);shell.BackColor=Field;
  var bg=Add(shell,new Panel(),1,1,width-2,44);bg.BackColor=Bg;
  var icon=Add(shell,new PictureBox(),6,7,32,32);icon.BackColor=Bg;icon.SizeMode=PictureBoxSizeMode.Zoom;
  var b=Add(shell,new TextBox(),45,12,width-86,24);b.BorderStyle=BorderStyle.None;b.BackColor=Bg;b.MaxLength=35;
  var clear=LabelAt(shell,"+",width-38,1,37,44,Mint,13);clear.TextAlign=ContentAlignment.MiddleCenter;clear.BackColor=Bg;clear.Cursor=Cursors.Hand;
  b.BringToFront();clear.BringToFront();icon.BringToFront();
  var hint=LabelAt(shell,"Suchen …",45,2,width-87,41,Color.FromArgb(146,149,175),9);
  hint.BackColor=Bg;hint.Cursor=Cursors.IBeam;hints[b]=hint;hint.BringToFront();
  previews[b]=icon;clears[b]=clear;
  icon.Paint+=(o,a)=>{if(icon.Image==null){var t=b.Text.Trim();TextRenderer.DrawText(a.Graphics,t.Length==0?"•":t.Substring(0,1),Font,icon.ClientRectangle,Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}};
  if(name!=""&&values.Values.Any(v=>Finder.Key(v)==Finder.Key(name)))name="";
  Put(b,name);
  Action open=()=>{b.Focus();b.SelectAll();OpenSearch(b,true);};
  hint.Click+=(o,e)=>open();
  icon.Click+=(o,e)=>open();bg.Click+=(o,e)=>open();
  clear.Click+=(o,e)=>{if(b.Text==""){open();return;}FinishSearch(null,true);Put(b,"");AutoSave();};
  b.Enter+=(o,e)=>{hint.Hide();if(!loading&&Visible){b.SelectAll();OpenSearch(b,true);}};
  b.MouseDown+=(o,e)=>{hint.Hide();if(!popup.Visible)OpenSearch(b,true);};
  b.MouseUp+=(o,e)=>{if(b.Text==values[b]&&b.SelectionLength==0)b.SelectAll();};
  b.Leave+=(o,e)=>{if(editing==b)FinishSearch();hint.Visible=b.Text.Length==0;};
  b.TextChanged+=(o,e)=>{if(!writing){UpdatePreview(b);OpenSearch(b,false);}};
  b.MouseWheel+=(o,e)=>{if(popup.Visible)popup.MoveBy(-3*Math.Sign(e.Delta));};
  b.PreviewKeyDown+=(o,e)=>{if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up||e.KeyCode==Keys.Enter||e.KeyCode==Keys.Escape)e.IsInputKey=true;};
  b.KeyDown+=(o,e)=>{
   if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){
    if(!popup.Visible)OpenSearch(b,true);else popup.MoveBy(e.KeyCode==Keys.Down?1:-1);
   }else if(e.KeyCode==Keys.Enter&&popup.Visible){if(popup.Names.Length>0)FinishSearch(popup.Names[popup.Selected]);}
   else if(e.KeyCode==Keys.Escape)FinishSearch(null,true);
   else return;
   e.SuppressKeyPress=true;
  };
  return b;
 }
 void SetRoster(string[] names){
  roster=names.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToArray();
  foreach(var b in Slots()){
   if(b==editing)continue;
   var exact=roster.FirstOrDefault(x=>Finder.Key(x)==Finder.Key(b.Text));
   if(exact!=null)Put(b,exact);
  }
  if(editing!=null)OpenSearch(editing,editing.Text==values[editing]);
 }
}
