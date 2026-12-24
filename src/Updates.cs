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
[assembly:System.Reflection.AssemblyVersion("1.11.4.0")]
public static class Updates {
 public const string Current="1.11.4";
 public static Uri Source(string file){
  if(file!="version.json"&&file!="DuoLink.exe")throw new ArgumentException();
  return new Uri("https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/"+file);
 }
 internal static Uri RequestUri(string file,string hash=null){
  var source=Source(file);
  if(file=="version.json")return new Uri(source,"?check="+Guid.NewGuid().ToString("N"));
  if(hash==null||!System.Text.RegularExpressions.Regex.IsMatch(hash,@"\A[a-fA-F0-9]{64}\z"))throw new ArgumentException();
  return new Uri(source,"?sha256="+hash);
 }
 internal static Uri RevisionUri(string file,string revision){
  if(revision==null||!System.Text.RegularExpressions.Regex.IsMatch(revision,@"\A[a-f0-9]{40}\z"))throw new ArgumentException();
  return new Uri(Source(file).AbsoluteUri.Replace("/duolink/dist/","/"+revision+"/dist/"));
 }
 internal static D Latest(bool resolveHead){
  if(resolveHead){
   try{
    var head=Manifest(Fetch(new Uri("https://api.github.com/repos/Suppini/DuoDraft/git/ref/heads/duolink"),8192,6000));
    string revision=head.Obj("object").S("sha");
    var info=Manifest(Fetch(RevisionUri("version.json",revision),8192,10000));
    info["revision"]=revision;
    return info;
   }catch(System.Net.WebException){}catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
  }
  var fallback=Manifest(Fetch(RequestUri("version.json"),8192,20000));
  fallback.Remove("revision");
  return fallback;
 }
 internal static byte[] Download(D offer){
  var revision=offer.S("revision");
  Uri address=revision==""?RequestUri("DuoLink.exe",offer.S("sha256")):RevisionUri("DuoLink.exe",revision);
  return Fetch(address,8388608,20000);
 }
 static byte[] Fetch(Uri address,int limit,int timeout){
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(address);
  req.UserAgent="DuoLink/"+Current;
  req.AllowAutoRedirect=false;
  req.Timeout=req.ReadWriteTimeout=timeout;
  req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);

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
  }catch{MessageBox.Show("Update fehlgeschlagen. App erneut öffnen. Die Sicherung liegt unter %LOCALAPPDATA%\\DuoLink\\updates.");}
  return true;
 }
}
public partial class Window {
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=60000};
 CheckBox autoCheck;
 Label updateState,installedVersion,onlineVersion;
 string remoteVersion="",checkedAt="";
 internal Func<D> TestManifest;
 Button installButton;
 bool checking,installing,checkingBackground,manualQueued;
 DateTime nextHeadCheck=DateTime.MinValue;
 D available;
 string preference {get{return Path.Combine(Path.GetDirectoryName(file),"manual-check");}}
 void BuildUpdates(){
  var bar=CardAt(updatesPage,0,0,720,196);
  LabelAt(bar,"Updateprüfung",24,10,384,42,Mint,14,true);
  autoCheck=Add(bar,new CheckBox(),24,122,672,46,"  Automatisch nach Updates suchen");
  autoCheck.Checked=!File.Exists(preference);
  updateState=LabelAt(bar,"",412,10,284,42,Muted,10);
  updateState.TextAlign=System.Drawing.ContentAlignment.MiddleRight;
  installedVersion=LabelAt(bar,"",24,52,425,34,Ink,11);
  onlineVersion=LabelAt(bar,"",24,86,425,34,Ink,11);
  onlineVersion.Name="OnlineVersion";installedVersion.Name="InstalledVersion";
  update=Btn(bar,"Jetzt prüfen",476,64,220,()=>CheckUpdate(false));
  installButton=Btn(this,"Aktualisieren",800,height-55,170,InstallOffered);
  installButton.Visible=false;
  timer.Tick+=(o,e)=>CheckUpdate(true);
  autoCheck.CheckedChanged+=(o,e)=>{
   if(!testing)try{
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    if(autoCheck.Checked)File.Delete(preference);else File.WriteAllText(preference,"off");
   }catch{Log("Update-Einstellung konnte nicht gespeichert werden.");}
   timer.Enabled=autoCheck.Checked&&!testing;
   if(autoCheck.Checked&&!testing)CheckUpdate(true);
   else RenderUpdates();
  };

  timer.Enabled=autoCheck.Checked&&!testing;
 }
 internal void Offer(D m){
  var v=new Version(m.S("version"));
  if(v>new Version(Updates.Current)&&!System.Text.RegularExpressions.Regex.IsMatch(m.S("sha256"),"^[a-fA-F0-9]{64}$"))throw new IOException();
  available=v>new Version(Updates.Current)?m:null;
  bool newer=available!=null;
  remoteVersion=v.ToString();checkedAt=DateTime.Now.ToString("HH:mm:ss");RenderUpdates();
  updateState.ForeColor=newer?Mint:Muted;

  installButton.Visible=newer;installButton.BackColor=Mint;installButton.ForeColor=Contrast(Mint);
 }
 void CheckUpdate(bool automatic){
  if(installing||automatic&&!autoCheck.Checked||testing&&TestManifest==null)return;
  if(checking){if(!automatic&&checkingBackground)manualQueued=true;return;}
  bool resolveHead=!automatic||DateTime.UtcNow>=nextHeadCheck;
  if(resolveHead)nextHeadCheck=DateTime.UtcNow.AddSeconds(110);
  checkingBackground=automatic;
  var testSource=TestManifest;
  diagnostics.Add("update check automatic="+automatic);checking=true;RenderUpdates();
  new Thread(()=>{
   D m=null;
   try{m=testSource!=null?testSource():Updates.Latest(resolveHead);}catch(Exception ex){diagnostics.Error("manifest",ex);}
   Ui(()=>{
    checking=false;update.Text=T("Jetzt prüfen");
    try{if(m==null)throw new IOException();
     // A cached branch response must not supersede a newer revision we just verified.
     if(m.S("revision")==""&&(new Version(m.S("version"))<new Version(Updates.Current)||
       available!=null&&available.S("revision")!=""&&new Version(m.S("version"))<=new Version(available.S("version")))){
      RenderUpdates();diagnostics.Add("stale branch response ignored");
     }else Offer(m);diagnostics.Add("update available="+(available!=null));}
    catch{remoteVersion="";checkedAt="offline";RenderUpdates();if(!automatic)Log("Updateprüfung fehlgeschlagen · bitte später erneut versuchen.");}
    if(manualQueued){manualQueued=false;CheckUpdate(false);}
   });
  }){IsBackground=true}.Start();
 }
 internal static bool DraftBusy(string p){return p=="ChampSelect"||p=="ReadyCheck";}
 void InstallOffered(){
  if(installing||available==null)return;
  if(DraftBusy(worker.Phase)){Log("Installation nach Matchannahme und Draft möglich.");return;}
  FinishSearch();
  var m=available;
  installing=true;start.Enabled=false;installButton.Text=T("Lädt …");
  new Thread(()=>{
   byte[] data=null;
   try{data=Updates.Download(m);}catch(Exception ex){diagnostics.Error("download",ex);}
   Ui(()=>{
    try{
     if(DraftBusy(worker.Phase)){Log("Draft begonnen · Installation verschoben.");return;}
     if(data==null||!Updates.Valid(data,m.S("sha256"))){Log("Download oder Prüfsumme fehlerhaft · erneut prüfen.");return;}
     FinishSearch();Persist(Snapshot());Pause();Updates.Cleanup();Updates.Install(data,m.S("sha256"));Close();
    }catch(Exception ex){diagnostics.Error("install",ex);Log("Update fehlgeschlagen · Schreibrechte und Verbindung prüfen.");}
    finally{if(!IsDisposed){installing=false;start.Enabled=true;installButton.Text=T("Aktualisieren");}}
   });
  }){IsBackground=true}.Start();
 }
}
