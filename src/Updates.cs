using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
[assembly:System.Reflection.AssemblyVersion("0.4.1.0")]
public static class Updates {
 public const string Current="0.4.1";
 public static Uri Source(string file){
  if(file!="version.json"&&file!="PocketDraft.exe")throw new ArgumentException();
  return new Uri("https://raw.githubusercontent.com/Suppini/DuoDraft/main/dist/"+file);
 }
 public static byte[] Read(string file){
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(Source(file));
  req.UserAgent="PocketDraft/"+Current;
  req.AllowAutoRedirect=false;
  req.Timeout=req.ReadWriteTimeout=20000;
  req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  int limit=file=="version.json"?8192:8388608;
  using(var res=(System.Net.HttpWebResponse)req.GetResponse()){
   if((int)res.StatusCode!=200||res.ContentLength>limit)throw new IOException();
   using(var input=res.GetResponseStream())using(var bytes=new MemoryStream()){
    byte[] buffer=new byte[16384];int count;
    while((count=input.Read(buffer,0,buffer.Length))>0){
     if(bytes.Length+count>limit)throw new IOException();
     bytes.Write(buffer,0,count);
    }
    return bytes.ToArray();
   }
  }
 }
 public static D Manifest(byte[] data){
  return new JavaScriptSerializer().DeserializeObject(System.Text.Encoding.UTF8.GetString(data)) as D;
 }
 public static bool Valid(byte[] data,string expected){
  if(data.Length<2||data[0]!=77||data[1]!=90)return false;
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").Equals(expected,StringComparison.OrdinalIgnoreCase);
 }
 public static string Here(string name){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name);}
 public static void Install(byte[] bytes,string digest){
  if(!Valid(bytes,digest)||Path.GetFileName(Application.ExecutablePath)!="PocketDraft.exe")throw new IOException();
  string next=Here("PocketDraft.next.exe");
  using(var fs=new FileStream(next,FileMode.CreateNew,FileAccess.Write))fs.Write(bytes,0,bytes.Length);
  if(!Valid(File.ReadAllBytes(next),digest))throw new IOException();
  Process.Start(new ProcessStartInfo(next,"--replace "+Process.GetCurrentProcess().Id){UseShellExecute=false});
 }
 public static bool Replace(string[] args){
  if(args.Length!=2||args[0]!="--replace"||Path.GetFileName(Application.ExecutablePath)!="PocketDraft.next.exe")return false;
  try{
   try{using(var p=Process.GetProcessById(int.Parse(args[1])))if(!p.WaitForExit(12000))throw new TimeoutException();}catch(ArgumentException){}
   string app=Here("PocketDraft.exe"),temp=Here("PocketDraft.stage"),backup=Here("PocketDraft.previous");
   File.Copy(Application.ExecutablePath,temp,false);
   File.Replace(temp,app,backup);
   try{Process.Start(new ProcessStartInfo(app){UseShellExecute=false});}
   catch{File.Replace(backup,app,null);throw;}
  }catch{MessageBox.Show("Update fehlgeschlagen. PocketDraft.exe erneut öffnen. Die vorherige Version liegt nach einem Austausch als PocketDraft.previous im Ordner.");}
  return true;
 }
}
public partial class Window {
 void CheckUpdate(bool automatic){
  if(worker.Live){Log("Für Updates bitte zuerst pausieren.");return;}
  update.Enabled=false;
  new Thread(()=>{
   try{
    var m=Updates.Manifest(Updates.Read("version.json"));
    var v=new Version(m.S("version"));
    if(v<=new Version(Updates.Current)){if(!automatic)Ui(()=>Log("Aktuell · "+Updates.Current));return;}
    Ui(()=>{
     Log("Update verfügbar · "+v);
     if(worker.Live||!Visible||MessageBox.Show(this,"Version "+v+" aus Suppini/DuoDraft installieren und neu starten? Ungespeicherte Änderungen gehen verloren.","Pocket Draft",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
     start.Enabled=update.Enabled=false;
     new Thread(()=>{
      try{
       var data=Updates.Read("PocketDraft.exe");
       Ui(()=>{try{Updates.Install(data,m.S("sha256"));Close();}catch{start.Enabled=update.Enabled=true;Log("Update nicht installiert · Prüfsumme, Dateiname oder Schreibrechte prüfen.");}});
      }catch{Ui(()=>{start.Enabled=update.Enabled=true;Log("Download fehlgeschlagen · GitHub-Zugriff prüfen.");});}
     }){IsBackground=true}.Start();
    });
   }catch{Ui(()=>Log("Updates nicht erreichbar · Internetverbindung und GitHub prüfen."));}
   finally{Ui(()=>{if(start.Enabled)update.Enabled=true;});}
  }){IsBackground=true}.Start();
 }
}
