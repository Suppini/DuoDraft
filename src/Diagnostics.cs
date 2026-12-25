using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

// Session-only. Record structured values, never request bodies, paths or exception messages.
sealed class SessionReport
{
    readonly Queue<string> lines = new Queue<string>();
    int skipped;
    internal static bool Sensitive(string entry)
    {
        if (String.IsNullOrEmpty(entry) || entry.Length > 1024 || entry.Any(Char.IsControl))
            return true;
        return new[] { "\r",     "\n",      "\\",       "/home/", "/Users/",
                       "/tmp/",  "file:",   "http:",    "https:", "authorization",
                       "basic ", "bearer ", "password", "token",  "puuid",
                       "@",      "#",       "{",        "}",      "\"",
                       "%2f",    "%5c" }
            .Any(k => entry.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
    }
    public void Add(string entry)
    {
        if (Sensitive(entry))
            entry = "[redacted]";
        lock (lines)
        {
            if (lines.Count >= 5000)
            {
                lines.Dequeue();
                skipped++;
            }
            lines.Enqueue(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz") + "  " + entry);
        }
    }
    public void Error(string area, Exception ex)
    {
        Add("ERROR " + area + " " + ex.GetType().Name + " " + Worker.Problem(ex) + " HRESULT=0x" +
            ex.HResult.ToString("X8"));
    }
    public void Options(Settings c, bool live)
    {
        Add("settings live=" + live + " autoAccept=" + c.Accept + " hover=" + c.Hover + " lock=" + c.Pick +
            " ban=" + c.Ban + " pickCount=" + c.Picks.Count(x => !String.IsNullOrEmpty(x)) +
            " banCount=" + c.Bans.Count(x => !String.IsNullOrEmpty(x)) + " spells=" + c.Spell1 + "," +
            c.Spell2 + " outgoing=" + c.Swap + " incoming=" + c.Policy + " retrySec=" + c.RetrySeconds +
            " requeueSec=" + c.QueueDelay + " draftChat=" + c.Chat + " endChat=" + c.EndChat +
            " delayMs=" + String.Join(",", c.Delay));
    }
    public string Report()
    {
        lock (lines) return "Suppinis Auto Accept Tool " + Updates.Current +
            " | session diagnostics\r\nOS " + Environment.OSVersion.Version + " | CLR " +
            Environment.Version + " | process " + (IntPtr.Size * 8) + " bit | omitted=" + skipped +
            "\r\nRequeue seconds: -1 off, 0 instant. Timestamps use local time.\r\n" +
            String.Join("\r\n", lines) + "\r\n";
    }
    public void Save(string path)
    {
        File.WriteAllText(path, Report(), new UTF8Encoding(true));
    }
}

sealed class DiagnosticClient : IClient
{
    readonly IClient inner;
    readonly SessionReport report;
    internal DiagnosticClient(IClient client, SessionReport log)
    {
        inner = client;
        report = log;
    }
    static string Category(string path)
    {
        foreach (string key in new[] { "matchmaking/search", "ready-check", "pick-order-swaps",
                                       "position-swaps", "trades", "my-selection", "actions", "conversations",
                                       "gameflow-phase", "champion-icons", "champion-summary",
                                       "bannable-champion-ids", "pickable-champion-ids", "lol-gameflow",
                                       "lol-lobby", "lol-champ-select", "lol-summoner", "lol-end-of-game" })
            if (path.Contains("/" + key))
                return key;
        return "client";
    }
    public object Call(string path, string method = "GET", string body = null)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = inner.Call(path, method, body);
            if (method != "GET" || watch.ElapsedMilliseconds >= 750)
                report.Add(method + " " + Category(path) + " OK " + watch.ElapsedMilliseconds + "ms");
            return result;
        }
        catch (Exception ex)
        {
            report.Error(method + " " + Category(path) + " " + watch.ElapsedMilliseconds + "ms", ex);
            throw;
        }
    }
}

public partial class Window
{
    internal static bool KnownPhase(string value)
    {
        return phases.ContainsKey(value);
    }
    internal readonly SessionReport diagnostics = new SessionReport();
    void ExportLog() { ExportLog(this, copyStatus); }
    void ExportLog(Form owner, Label status)
    {
        try
        {
            using (var picker = new SaveFileDialog {
                Filter = "TXT (*.txt)|*.txt", DefaultExt = "txt", RestoreDirectory = true,
                FileName = "Suppinis-Diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt"
            })
            {
                if (picker.ShowDialog(owner) != DialogResult.OK)
                    return;
                diagnostics.Add("export language=" + codes[lang] + " connected=" + worker.Connected +
                                " live=" + worker.Live);
                diagnostics.Options(worker.Config, worker.Live);
                diagnostics.Add("editor=" + InspectEditor(Snapshot()) + " rosterCount=" + roster.Length +
                    " settingsAtStart=" + (initial.Recovery == null ? "normal" :
                    initial.Recovery == "Sicherung geladen" ? "backup" : "defaults") +
                    " lastInterruption=" + (worker.LastInterruption ?? "none") +
                    " update=" + (checking ? "checking" : checkedAt == "" ? "unknown" :
                    checkedAt == "offline" ? "failed" : "checked"));
                diagnostics.Save(picker.FileName);
                status.Text = T("Diagnose gespeichert");
            }
        }
        catch (Exception ex)
        {
            diagnostics.Error("export", ex);
            status.Text = T("Export fehlgeschlagen");
        }
    }
    void RecordActivity(string text)
    {
        // Free-form profile names and champion inputs must not enter the file.
        string key = text.Split(new[] { " · " }, StringSplitOptions.None)[0];
        if (words.ContainsKey(text))
            diagnostics.Add("event " + text);
        else if (words.ContainsKey(key) ||
                 new[] { "Unbestätigt", "Ban nachbestätigt", "Ban abgelehnt", "Abgelehnt oder unterbrochen",
                         "Ban-Phase", "Speichern", "Einstellungen", "Speichern fehlgeschlagen" }
                     .Contains(key))
            diagnostics.Add("event " + key);
    }
}
