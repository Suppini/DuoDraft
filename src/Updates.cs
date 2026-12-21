using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Threading;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;
[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:System.Reflection.AssemblyVersion("1.0.1.0")]
public static class Updates {
 public const string Current="1.0.1";
 public static Uri Source(string file){
  if(file!="version.json"&&file!="DuoLink.exe")throw new ArgumentException();
  return new Uri("https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/"+file);
 }
 public static byte[] Read(string file){
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(Source(file));
  req.UserAgent="DuoLink/"+Current;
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
 static readonly string Cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoLink","updates");
 static readonly string Helper=Path.Combine(Cache,"DuoLink.next.exe");
 public static void Cleanup(){
  try{if(File.Exists(Helper))File.Delete(Helper);}catch{}
 }
 public static void Install(byte[] bytes,string digest){
  if(!Valid(bytes,digest))throw new IOException();
  Directory.CreateDirectory(Cache);
  using(var fs=new FileStream(Helper,FileMode.CreateNew,FileAccess.Write))fs.Write(bytes,0,bytes.Length);
  if(!Valid(File.ReadAllBytes(Helper),digest))throw new IOException();
  using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,"DuoLinkReady"+Process.GetCurrentProcess().Id)){
   Process.Start(new ProcessStartInfo(Helper,"--replace "+Process.GetCurrentProcess().Id){UseShellExecute=false});
   if(!ready.WaitOne(10000))throw new TimeoutException();
  }
 }
 public static void SwapFile(string app,string source,string backup){
  string temp=app+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.Copy(app,backup,true);
   File.Copy(source,temp,false);
   File.Replace(temp,app,null);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static bool Replace(string[] args){
  if(args.Length!=2||args[0]!="--replace"||!String.Equals(Application.ExecutablePath,Helper,StringComparison.OrdinalIgnoreCase))return false;
  try{
   string app;
   using(var parent=Process.GetProcessById(int.Parse(args[1]))){
    app=parent.MainModule.FileName;
    using(var ready=EventWaitHandle.OpenExisting("DuoLinkReady"+parent.Id))ready.Set();
    if(!parent.WaitForExit(15000))throw new TimeoutException();
   }
   string backup=Path.Combine(Cache,"DuoLink.previous");
   SwapFile(app,Helper,backup);
   try{Process.Start(new ProcessStartInfo(app){UseShellExecute=false});}
   catch{File.Copy(backup,app,true);throw;}
  }catch{MessageBox.Show("Update fehlgeschlagen. DuoLink erneut öffnen. Die Sicherung liegt unter %LOCALAPPDATA%\\DuoLink\\updates.");}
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
     if(worker.Live||!Visible||MessageBox.Show(this,"Version "+v+" aus Suppini/DuoDraft installieren und neu starten? Ungespeicherte Änderungen gehen verloren.","DuoLink",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
     start.Enabled=update.Enabled=false;
     new Thread(()=>{
      try{
       var data=Updates.Read("DuoLink.exe");
       Ui(()=>{try{Updates.Install(data,m.S("sha256"));Close();}catch{start.Enabled=update.Enabled=true;Log("Update nicht installiert · Prüfsumme, Dateiname oder Schreibrechte prüfen.");}});
      }catch{Ui(()=>{start.Enabled=update.Enabled=true;Log("Download fehlgeschlagen · GitHub-Zugriff prüfen.");});}
     }){IsBackground=true}.Start();
    });
   }catch{Ui(()=>Log("Updates nicht erreichbar · Internetverbindung und GitHub prüfen."));}
   finally{Ui(()=>{if(start.Enabled)update.Enabled=true;});}
  }){IsBackground=true}.Start();
 }
}
