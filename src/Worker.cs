using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Worker
{
    internal SessionReport Report;
    void Trace(string message)
    {
        if (Report != null)
            Report.Add(message);
    }
    public volatile Settings Config;
    public volatile bool Live, Stop, Connected;
    public volatile string Phase = "";
    public static void Register(Dictionary<string, int> names, D row)
    {
        int id = row.N("id");
        string name = row.S("name");
        if (id <= 0 || id >= 60000 ||
            row.S("alias").StartsWith("Jade_", StringComparison.OrdinalIgnoreCase) ||
            String.IsNullOrWhiteSpace(name))
            return;
        int old;
        if (!names.TryGetValue(name, out old) || id < old)
            names[name] = id;
    }
    public Action<string> Status, Log;
    public Action Paused;
    Engine e = new Engine();
    IClient client;
    readonly CancellationTokenSource shutdown = new CancellationTokenSource();
    public Func<string, IClient> Connect;
    public Worker()
    {
        Connect = path => new Client(path, shutdown.Token);
    }
    public void Shutdown()
    {
        Stop = true;
        Live = false;
        shutdown.Cancel();
    }
    internal Action<string> Warn;
    internal static bool IsSwap(Job job)
    {
        return job.Key == "swap" || job.Key == "giveLast" || job.Key.StartsWith("incoming/");
    }

    System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    Dictionary<Job, long> pending = new Dictionary<Job, long>();
    public static string BanInfo(Settings c)
    {
        var names = c.Bans.Where(x => !String.IsNullOrWhiteSpace(x)).ToArray();
        return names.Length == 0 ? "Ban · Aus"
                                 : (c.Ban ? "Auto-Ban" : "Ban-Hover") + " · " + String.Join(" / ", names);
    }
    public void Pause()
    {
        Live = false;
        Paused();
    }
    internal static bool AllowedRequest(Job job, Settings c)
    {
        if (job == null)
            return false;
        if (!job.Path.EndsWith("/request", StringComparison.Ordinal))
            return job.Key != "swap" && job.Key != "giveLast";
        if (job.Key == "giveLast")
            return c.Outgoing == SwapMode.GiveLastToDuo &&
                   job.Path.StartsWith(Engine.Session + "/pick-order-swaps/", StringComparison.Ordinal);
        if (job.Key != "swap")
            return false;
        return ((c.Outgoing == SwapMode.FirstPick || c.Outgoing == SwapMode.GiveLastToDuo) &&
                job.Path.StartsWith(Engine.Session + "/pick-order-swaps/", StringComparison.Ordinal)) ||
               (c.Outgoing == SwapMode.Role &&
                job.Path.StartsWith(Engine.Session + "/position-swaps/", StringComparison.Ordinal));
    }
    void Send(Job job, Settings c, DelaySlot slot, long now, bool live)
    {
        if (job != null && IsSwap(job) && swapErrors >= 3)
            return;
        int i = (int)slot;
        if (!live || Config != c || live != Live || Stop || !e.Due(job, now, i < 0 ? 0 : c.Delay[i]))
            return;

        try
        {
            if (!AllowedRequest(job, c) || !Live || Stop || Config != c)
                return;
            Trace("send " +
                  (job.Key.StartsWith("incoming/")
                       ? job.Key.Split('/')[1] + (job.Path.EndsWith("/accept") ? " accept" : " decline")
                       : job.Key) +
                  " championId=" + job.Champ + " delayMs=" + (i < 0 ? 0 : c.Delay[i]) +
                  " retry=" + job.Retry + " slots=" + job.FromSlot + "->" + job.ToSlot);
            client.Call(job.Path, job.Id >= 0 || job.Key == "spells" ? "PATCH" : "POST", job.Body);
            if (IsSwap(job))
                swapErrors = 0;
            e.SentSwap(job, clock.ElapsedMilliseconds);
            Log("Gesendet · " + job.Label);
            if (slot == DelaySlot.Pick || slot == DelaySlot.Ban)
                pending[job] = now;
        }
        catch (Exception ex)
        {
            if (Stop)
                return;
            if (IsSwap(job) && (ex is IOException || ex is System.Net.WebException || ex is TimeoutException))
            {
                if (++swapErrors == 3)
                    Log("Tauschanfragen pausiert · bitte manuell tauschen");
                Log(job.Label + " nicht bestätigt · " + Problem(ex) + " · manuell prüfen");
                return;
            }
            if (slot == DelaySlot.Ban)
            {
                Log("Ban abgelehnt · " + job.Label + " · " + Problem(ex) + " · manuell prüfen");
                return;
            }
            if (job.Key == "chat" || job.Key == "endchat" || job.Key == "spells")
            {
                Log(job.Label + " nicht bestätigt · " + Problem(ex) + " · manuell prüfen");
                return;
            }
            Log("Abgelehnt oder unterbrochen · " + job.Label + " · " + Problem(ex) + " · manuell prüfen");
            Pause();
        }
    }
    void Verify(D session, long now, Settings current)
    {
        foreach (var j in pending.Keys.ToArray())
        {
            if (current != Config || !Live)
                return;
            var a = Engine.Actions(session).FirstOrDefault(x => x.N("id") == j.Id);
            if (j.Key.StartsWith("Ban-Hover") && a.N("championId") == j.Champ)
            {
                Trace("confirmed " + j.Key + " championId=" + j.Champ);
                Log("Bestätigt · " + j.Label);
            }
            else if (a.B("completed") && a.N("championId") == j.Champ)
            {
                Trace("confirmed " + j.Key + " championId=" + j.Champ);
                Log("Bestätigt · " + j.Label);
            }
            else if (current.Ban && j.Key.StartsWith("Ban") && !j.Key.StartsWith("Ban-Hover") &&
                     Engine.ActiveBan(a, session.N("localPlayerCellId"),
                                      session.Obj("timer").S("phase").ToUpperInvariant()) &&
                     !a.B("completed") && a.N("championId") == j.Champ && now - pending[j] >= 220 && Live &&
                     e.Plan(session, current).Any(x => x.Key == j.Key && x.Champ == j.Champ) &&
                     e.Done.Add("complete" + j.Id))
            {
                try
                {
                    if (Live && !Stop && current == Config)
                    {
                        client.Call(j.Path + "/complete", "POST");
                        Log("Ban nachbestätigt · " + j.Label);
                        pending[j] = now;
                        continue;
                    }
                }
                catch
                {
                    Log("Ban nicht bestätigt · bitte manuell prüfen");
                }
            }
            else if (now - pending[j] > 1400)
                Log("Unbestätigt · " + j.Label + " · bitte prüfen");
            else
                continue;
            pending.Remove(j);
        }
    }
    HashSet<int> Pool(string key)
    {
        var a = Data.Items(client.Call("/lol-champ-select/v1/" + key + "-champion-ids"));
        return new HashSet<int>(a.Select(x => Convert.ToInt32(x)));
    }
    public Action<string[], string[]> Duo;
    bool recordedDraft, enteredGame;
    string[] lastMatch, draftParty, displayed, displayedLast;
    static bool SameGroup(string[] a, string[] b)
    {
        return a == b || (a != null && b != null && a.SequenceEqual(b));
    }
    void ShowDuo(string phase = "")
    {
        var current = e.PartyNames;
        if (phase == "ChampSelect")
        {
            draftParty = current;
            recordedDraft = true;
        }
        if (phase == "GameStart" || phase == "InProgress" || phase == "Reconnect")
            current = draftParty;
        if (phase == "InProgress")
            enteredGame = true;
        if (recordedDraft && (phase == "WaitingForStats" || phase == "PreEndOfGame" || phase == "EndOfGame" ||
                              (enteredGame && (phase == "Lobby" || phase == "Matchmaking" ||
                                               phase == "ReadyCheck" || phase == "None"))))
        {
            lastMatch = draftParty;
            recordedDraft = false;
            enteredGame = false;
        }
        if ((!SameGroup(current, displayed) || !SameGroup(lastMatch, displayedLast)) && Duo != null)
        {
            displayed = current;
            displayedLast = lastMatch;
            Duo(current, lastMatch);
        }
    }
    void LoadBans()
    {
        foreach (string url in new[] { "/lol-champ-select/v1/bannable-champion-ids",
                                       "/lol-lobby-team-builder/champ-select/v1/bannable-champion-ids" })
        {
            try
            {
                var list = new HashSet<int>(
                    Data.Items(client.Call(url)).Select(x => Convert.ToInt32(x)).Where(x => x > 0));
                if (list.Count > 0)
                {
                    e.Bans = list;
                    return;
                }
            }
            catch
            {
            }
        }
        e.MissingBanList = true;
        Log("Banliste leer · prüfe Auswahl anhand des Drafts");
    }
    string reason = "", lastError = "";
    internal static string Problem(Exception ex)
    {
        var net = ex as System.Net.WebException;
        if (net != null)
        {
            var http = net.Response as System.Net.HttpWebResponse;
            return http == null ? net.Status.ToString() : "HTTP " + (int)http.StatusCode;
        }
        if (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            return "League-Ordner oder lockfile fehlt";
        if (ex is UnauthorizedAccessException)
            return "Zugriff auf League-Ordner verweigert";
        return ex.GetType().Name;
    }
    int failures;

    string lastDraft = null;
    Requeue queue = null;
    string path = null, phase = "";
    long partyAt = -1, chatAt = -1;
    string sentGame = null;
    Settings old = null;
    bool wasLive = false;
    void ReadyCheck(Settings c, long now, bool live)
    {
        var r = client.Call(Engine.Ready) as D;
        if (r.S("playerResponse") == "Accepted" && e.Done.Add("confirmed"))
            Log("Queue angenommen");
        Send(e.Queue(r), c, DelaySlot.Queue, now, live);
    }
    public void Run()
    {
        while (!Stop)
        {
            var c = Config;
            bool live = Live;
            try
            {
                string step = "League suchen";
                if (client == null || path != c.Folder)
                {
                    postMatch = "";
                    played = false;
                    recordedDraft = enteredGame = false;
                    draftParty = lastMatch = null;
                    e.Party(null);
                    ShowDuo();
                    reason = step;
                    client = Connect(c.Folder);
                    if (Report != null)
                        client = new DiagnosticClient(client, Report);
                    path = c.Folder;
                    BeginCatalog(client);
                }
                var now = clock.ElapsedMilliseconds;
                reason = "Client-Status";
                string p = client.Call("/lol-gameflow/v1/gameflow-phase") as string;
                if (String.IsNullOrEmpty(p))
                    throw new IOException();
                if (Phase != p)
                    Trace("phase " + (Window.KnownPhase(p) ? p : "unknown"));
                if (Report != null && (old != c || wasLive != live))
                    Report.Options(c, live);
                Phase = p;
                Connected = true;
                PublishCatalog();
                lastError = "";
                if (p != "ChampSelect")
                {
                    invalidDraft = false;
                    sentGame = null;
                    lastDraft = null;
                }
                if (!live || c.QueueDelay < 0)
                    queue = null;
                else if (queue == null || old == null || old.SessionKey != c.SessionKey ||
                         old.QueueDelay != c.QueueDelay)
                    queue = new Requeue();
                D observed = null;
                if (p == "Lobby" || p == "Matchmaking" || p == "ReadyCheck")
                {

                    if (now > partyAt || phase != p)
                    {
                        partyAt = now + 1200;
                        try
                        {
                            var lobby = observed = client.Call("/lol-lobby/v2/lobby") as D;
                            if (lobby != null || p != "ReadyCheck")
                                e.Party(lobby);
                        }
                        catch
                        {
                            if (p != "ReadyCheck")
                                e.Party(null);
                        }
                        if (e.HasPartner && p != "ReadyCheck")
                            e.ResolveName(client);
                    }
                }
                else if (p != "ChampSelect")
                    e.Party(null);
                ShowDuo(p);
                if (p == "Lobby" || p == "Matchmaking" || p == "ReadyCheck" || p == "None")
                {
                    draftParty = null;
                    recordedDraft = enteredGame = false;
                }
                if (old != null && old != c && old.SessionKey == c.SessionKey)
                {
                    if (old.Ban != c.Ban || !old.Bans.SequenceEqual(c.Bans))
                        foreach (var key in pending.Keys.Where(j => j.Key.StartsWith("Ban")).ToArray())
                            pending.Remove(key);
                    old = c;
                }
                if (phase != p || old != c || wasLive != live)
                {
                    e.Reset();
                    pending.Clear();
                    phase = p;
                    old = c;
                    wasLive = live;
                }
                PostGame(c, p, now, live);
                string countdown = queue == null ? null
                                                 : queue.Tick(client, p, observed, now, c.QueueDelay,
                                                              () => Live && !Stop && Config == c, Log, Trace);
                Status(countdown ?? (catalog.Full == null && catalog.Delayed && e.Names.Count == 0
                                         ? "Verbunden · Championliste lädt …"
                                         : "Verbunden  /  " + p));
                if (p == "ReadyCheck" && c.Accept)
                    ReadyCheck(c, now, live);
                else if (p == "ChampSelect")
                    Draft(c, now, live);
                failures = 0;
                shutdown.Token.WaitHandle.WaitOne(p == "ChampSelect" || p == "ReadyCheck" ? 130
                                                  : p == "InProgress"                     ? 2000
                                                                                          : 320);
            }
            catch (Exception ex)
            {
                if (Stop)
                    break;
                bool waiting = reason == "League suchen" &&
                               (ex is FileNotFoundException || ex is DirectoryNotFoundException);
                if (!waiting && Report != null && lastError != reason + " · " + Problem(ex))
                    Report.Error(reason, ex);
                Connected = false;
                queue = null;
                pending.Clear();
                if (client != null && reason != "League suchen" && !waiting &&
                    !(ex is UnauthorizedAccessException) &&
                    (ex is IOException || ex is System.Net.WebException || ex is TimeoutException) &&
                    ++failures <= 2)
                {
                    Trace("read retry=" + failures + " " + reason);
                    Status("Verbindung wird geprüft …");
                    shutdown.Token.WaitHandle.WaitOne(250 * failures);
                    continue;
                }
                failures = 0;
                generation++;
                Phase = "";
                Connected = false;
                client = null;
                e.Party(null);
                ShowDuo();
                if (Live)
                {
                    Pause();
                    Log("Verbindung verloren · Live pausiert");
                }
                string issue = waiting ? "Warte auf League …" : reason + " · " + Problem(ex);
                if (issue != lastError)
                {
                    if (waiting)
                        Trace("waiting for League");
                    else
                        Log(issue);
                    lastError = issue;
                }
                Status(issue);
                shutdown.Token.WaitHandle.WaitOne(1800);
            }
        }
    }
}
