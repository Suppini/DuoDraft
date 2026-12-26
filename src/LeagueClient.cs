using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;

public interface IClient
{
    object Call(string path, string method = "GET", string body = null);
}
public class Client : IClient
{
    readonly System.Threading.CancellationToken stop;
    string auth;
    int port;
    bool awaitingStatus = true;
    internal const string PhasePath = "/lol-gameflow/v1/gameflow-phase";
    internal static int TimeoutFor(string path, string method, bool recovering)
    {
        if (method == "GET" && path == PhasePath && recovering) return 4500;
        return method == "GET" && path.EndsWith("/champion-summary.json") ? 6500 : 1800;
    }
    public static string Locate(string folder)
    {
        if (!String.IsNullOrEmpty(folder) && !folder.StartsWith(@"\\") &&
            File.Exists(Path.Combine(folder, "lockfile")))
            return folder;
        bool denied = false;
        foreach (string exe in new[] { "LeagueClient", "LeagueClientUx" })
        {
            foreach (var proc in System.Diagnostics.Process.GetProcessesByName(exe))
            {
                using (proc)
                try
                {
                    string dir = Path.GetDirectoryName(proc.MainModule.FileName);
                    if (File.Exists(Path.Combine(dir, "lockfile")))
                        return dir;
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    denied |= ex.NativeErrorCode == 5;
                }
                catch (InvalidOperationException)
                { /* client exited */
                }
                catch (UnauthorizedAccessException)
                {
                    denied = true;
                }
            }
        }
        if (denied)
            throw new UnauthorizedAccessException();
        throw new FileNotFoundException();
    }
    public Client(string folder,
                  System.Threading.CancellationToken token = default(System.Threading.CancellationToken))
    {
        stop = token;
        folder = Locate(folder);
        if (String.IsNullOrEmpty(folder) || folder.StartsWith(@"\\"))
            throw new IOException();
        string[] p;
        using (var stream = new FileStream(Path.Combine(folder, "lockfile"), FileMode.Open, FileAccess.Read,
                                           FileShare.ReadWrite |
                                               FileShare.Delete)) using (var input = new StreamReader(stream))
            p = input.ReadToEnd().Trim().Split(new char[] { ':' });
        if (p.Length != 5 || p[4] != "https" || !int.TryParse(p[2], out port) || port < 1 || port > 65535)
            throw new IOException();
        auth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("riot:" + p[3]));
    }
    public object Call(string path, string method = "GET", string body = null)
    {
        stop.ThrowIfCancellationRequested();
        if (String.IsNullOrEmpty(path) || !path.StartsWith("/", StringComparison.Ordinal))
            throw new ArgumentException("path");
        var req = (HttpWebRequest)WebRequest.Create("https://127.0.0.1:" + port + path);
        using (stop.Register(req.Abort))
        {
            req.Proxy = null;
            req.AllowAutoRedirect = false;
            bool status = method == "GET" && path == PhasePath;
            req.Timeout = req.ReadWriteTimeout = TimeoutFor(path, method, awaitingStatus);
            if (path.StartsWith("/lol-game-data/") || path.EndsWith("/owned-champions-minimal"))
                req.ConnectionGroupName = "catalog";
            if (status) awaitingStatus = true; // Keep recovery budget after a failed read.
            req.ServerCertificateValidationCallback = (sender, cert, chain, errors) =>
                req.RequestUri.Host == "127.0.0.1" && req.RequestUri.Port == port && cert != null;
            req.Method = method;
            req.Headers["Authorization"] = auth;
            req.ContentType = "application/json";
            if (method != "GET")
            {
                var b = Encoding.UTF8.GetBytes(body ?? "");
                req.ContentLength = b.Length;
                if (b.Length > 0)
                    using (var st = req.GetRequestStream()) st.Write(b, 0, b.Length);
            }
            try
            {
                using (var res = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)res.StatusCode >= 300)
                        throw new IOException();
                    if (path.StartsWith("/lol-game-data/assets/v1/champion-icons/"))
                    {
                        using (var buffer = new MemoryStream())
                        {
                            res.GetResponseStream().CopyTo(buffer);
                            return buffer.ToArray();
                        }
                    }
                    var text = new StreamReader(res.GetResponseStream()).ReadToEnd();
                    var value = text.Length == 0 ? null : new JavaScriptSerializer().DeserializeObject(text);
                    if (status && !String.IsNullOrEmpty(value as string)) awaitingStatus = false;
                    return value;
                }
            }
            catch (WebException e)
            {
                using (var res = e.Response as HttpWebResponse)
                {
                    if (method == "GET" && res != null && res.StatusCode == HttpStatusCode.NotFound)
                        return null;
                    throw;
                }
            }
        }
    }
}
