using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Threading;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;
[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:System.Reflection.AssemblyVersion("1.15.1.0")]
[assembly:System.Reflection.AssemblyProduct("Suppinis Auto Accept Tool")]
[assembly:System.Reflection.AssemblyTitle("Suppinis Auto Accept Tool")]
public static class Updates
{
    internal const string PreviewName = "Suppinis-Auto-Accept-Tool-Beta.exe";
    internal const string DownloadName = "Suppinis-Auto-Accept-Tool.exe";
    public const string Current = "1.15.1";
    public static Uri Source(string file)
    {
        if (file != "version.json" && file != "DuoLink.exe" && file != PreviewName && file != DownloadName)
            throw new ArgumentException();
        return new Uri("https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/" + file);
    }
    internal static Uri RequestUri(string file, string hash = null)
    {
        var source = Source(file);
        if (file == "version.json")
            return new Uri(source, "?check=" + Guid.NewGuid().ToString("N"));
        if (hash == null || !System.Text.RegularExpressions.Regex.IsMatch(hash, @"\A[a-fA-F0-9]{64}\z"))
            throw new ArgumentException();
        return new Uri(source, "?sha256=" + hash);
    }
    internal static Uri RevisionUri(string file, string revision)
    {
        if (revision == null || !System.Text.RegularExpressions.Regex.IsMatch(revision, @"\A[a-f0-9]{40}\z"))
            throw new ArgumentException();
        return new Uri(Source(file).AbsoluteUri.Replace("/duolink/dist/", "/" + revision + "/dist/"));
    }
    internal static D Latest(bool resolveHead)
    {
        if (resolveHead)
        {
            try
            {
                var head = Manifest(
                    Fetch(new Uri("https://api.github.com/repos/Suppini/DuoDraft/git/ref/heads/duolink"),
                          8192, 6000));
                string revision = head.Obj("object").S("sha");
                var info = Manifest(Fetch(RevisionUri("version.json", revision), 8192, 10000));
                info["revision"] = revision;
                return info;
            }
            catch (System.Net.WebException)
            {
            }
            catch (IOException)
            {
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }
        var fallback = Manifest(Fetch(RequestUri("version.json"), 8192, 20000));
        fallback.Remove("revision");
        return fallback;
    }
    internal static byte[] Download(D offer)
    {
        var revision = offer.S("revision");
        var file = offer.B("preview") ? PreviewName : DownloadName;
        Uri address = revision == "" ? RequestUri(file, offer.S("sha256")) : RevisionUri(file, revision);
        return Fetch(address, 8388608, 20000);
    }
    static byte[] Fetch(Uri address, int limit, int timeout)
    {
        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(address);
        req.UserAgent = "Suppinis-Auto-Accept-Tool/" + Current;
        req.AllowAutoRedirect = false;
        req.Timeout = req.ReadWriteTimeout = timeout;
        req.CachePolicy =
            new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);

        using (var res = (System.Net.HttpWebResponse)req.GetResponse())
        {
            if ((int)res.StatusCode != 200 || res.ContentLength > limit)
                throw new IOException();
            using (var input = res.GetResponseStream()) using (var bytes = new MemoryStream())
            {
                byte[] buffer = new byte[16384];
                int count;
                while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (bytes.Length + count > limit)
                        throw new IOException();
                    bytes.Write(buffer, 0, count);
                }
                return bytes.ToArray();
            }
        }
    }
    public static D Manifest(byte[] data)
    {
        return new JavaScriptSerializer().DeserializeObject(System.Text.Encoding.UTF8.GetString(data)) as D;
    }
    public static bool Valid(byte[] data, string expected)
    {
        if (data.Length < 2 || data[0] != 77 || data[1] != 90)
            return false;
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data))
            .Replace("-", "")
            .Equals(expected, StringComparison.OrdinalIgnoreCase);
    }
    internal static string FailureText(string language)
    {
        int i = Array.IndexOf(Window.codes, language);
        string[] text = { "Update fehlgeschlagen. App erneut öffnen.",
                          "Update failed. Reopen the app.",
                          "Güncelleme başarısız. Uygulamayı yeniden aç.",
                          "Échec de la mise à jour. Rouvre l’application.",
                          "Error al actualizar. Vuelve a abrir la aplicación.",
                          "Обновление не удалось. Открой приложение снова.",
                          "Aktualizacja nie powiodła się. Otwórz aplikację ponownie." };
        return text[i < 0 ? 1 : i] + Environment.NewLine + Cache;
    }
    static readonly string Cache = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuoLink", "updates");
    static readonly string Helper = Path.Combine(Cache, "DuoLink.next.exe");
    public static void Cleanup()
    {
        try
        {
            if (File.Exists(Helper))
                File.Delete(Helper);
        }
        catch
        {
        }
    }
    public static void Install(byte[] bytes, string digest)
    {
        if (!Valid(bytes, digest))
            throw new IOException();
        Directory.CreateDirectory(Cache);
        using (var fs = new FileStream(Helper, FileMode.CreateNew, FileAccess.Write))
            fs.Write(bytes, 0, bytes.Length);
        if (!Valid(File.ReadAllBytes(Helper), digest))
            throw new IOException();
        using (var ready = new EventWaitHandle(false, EventResetMode.AutoReset,
                                               "DuoLinkReady" + Process.GetCurrentProcess().Id))
        {
            Process.Start(new ProcessStartInfo(
                Helper, "--replace " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            if (!ready.WaitOne(10000))
                throw new TimeoutException();
        }
    }
    public static void SwapFile(string app, string source, string backup)
    {
        string temp = app + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.Copy(app, backup, true);
            File.Copy(source, temp, false);
            File.Replace(temp, app, null);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
    static void Restore(string source, string target)
    {
        string tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.Copy(source, tmp, false);
            if (File.Exists(target))
                File.Replace(tmp, target, null);
            else
                File.Move(tmp, target);
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }
    internal static bool RolledBack()
    {
        var marker = Path.Combine(Cache, "rollback.flag");
        try
        {
            if (!File.Exists(marker))
                return false;
            File.Delete(marker);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
    internal static void ConfirmLaunch(string[] args)
    {
        Guid token;
        if (args.Length != 2 || args[0] != "--updated" || !Guid.TryParseExact(args[1], "N", out token))
            return;
        try
        {
            using (var started = EventWaitHandle.OpenExisting("SuppinisStarted" + token.ToString("N")))
                started.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
        }
    }
    public static bool Replace(string[] args)
    {
        if (args.Length != 2 || args[0] != "--replace" ||
            !String.Equals(Application.ExecutablePath, Helper, StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            string app;
            using (var parent = Process.GetProcessById(int.Parse(args[1])))
            {
                app = parent.MainModule.FileName;
                using (var ready = EventWaitHandle.OpenExisting("DuoLinkReady" + parent.Id)) ready.Set();
                if (!parent.WaitForExit(15000))
                    throw new TimeoutException();
            }
            string backup = Path.Combine(Cache, "DuoLink.previous");
            string settings = Path.Combine(Path.GetDirectoryName(Cache), "desktop.json");
            bool hasSettings = File.Exists(settings);
            if (hasSettings)
                File.Copy(settings, settings + ".before-update", true);
            SwapFile(app, Helper, backup);
            try
            {
                string token = Guid.NewGuid().ToString("N");
                using (var started = new EventWaitHandle(
                           false, EventResetMode.ManualReset,
                           "SuppinisStarted" +
                               token)) using (var child =
                                                  Process.Start(new ProcessStartInfo(
                                                      app, "--updated " + token) { UseShellExecute = false }))
                {
                    // Never replace a running process, even on a very slow machine.
                    if (child.WaitForExit(10000) && (child.ExitCode != 0 || !started.WaitOne(0)))
                        throw new IOException();
                }
            }
            catch
            {
                Restore(backup, app);
                if (hasSettings)
                    Restore(settings + ".before-update", settings);
                File.WriteAllText(Path.Combine(Cache, "rollback.flag"), Current);
                Process.Start(new ProcessStartInfo(app) { UseShellExecute = false });
            }
        }
        catch
        {
            MessageBox.Show(FailureText(Settings.Load(Path.Combine(Cache, "..", "desktop.json")).Language));
        }
        return true;
    }
}
