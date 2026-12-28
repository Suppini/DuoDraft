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
    readonly AutoResetEvent resume = new AutoResetEvent(false);
    volatile bool liveEnabled;
    public volatile bool Stop, Connected;
    public bool Live
    {
        get { return liveEnabled; }
        set
        {
            liveEnabled = value;
            if (value) resume.Set();
        }
    }
    internal int IdleInterval = 5000;
    void WaitPaused()
    {
        resume.Reset();
        if (!Stop && !Live) WaitHandle.WaitAny(new WaitHandle[] { resume, shutdown.Token.WaitHandle }, IdleInterval);
    }
    void PausedStatus(string current, Settings settings, bool restoring)
    {
        if (catalog != null)
        {
            generation++;
            catalog = null;
        }
        queue.Configure(settings, false, Log);
        pending.Clear();
        if (wasLive)
        {
            e.Reset();
            e.Party(null);
            draftParty = null;
            recordedDraft = enteredGame = played = false;
            postMatch = "";
            sentGame = null;
            lastDraft = null;
            partyAt = 0;
            ShowDuo();
        }
        wasLive = false;
        phase = "";
        old = settings;
        failures = 0;
        lastError = "";
        Status("Verbunden  /  " + current);
        if (restoring)
        {
            Trace("client connection restored");
            Log("Verbindung wiederhergestellt");
        }
        WaitPaused();
    }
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
        Connect = path => new Client(path, shutdown.Token) { PhaseTrace = Trace };
    }
    public void Shutdown()
    {
        Stop = true;
        Live = false;
        shutdown.Cancel();
    }
    internal Action<string> Warn;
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
            return job.Kind != ActionKind.Swap && job.Kind != ActionKind.GiveLast;
        if (job.Kind == ActionKind.GiveLast)
            return c.Outgoing == SwapMode.GiveLastToDuo &&
                   job.Path.StartsWith(Engine.Session + "/pick-order-swaps/", StringComparison.Ordinal);
        if (job.Kind != ActionKind.Swap)
            return false;
        return ((c.Outgoing == SwapMode.FirstPick || c.Outgoing == SwapMode.GiveLastToDuo) &&
                job.Path.StartsWith(Engine.Session + "/pick-order-swaps/", StringComparison.Ordinal)) ||
               (c.Outgoing == SwapMode.Role &&
                job.Path.StartsWith(Engine.Session + "/position-swaps/", StringComparison.Ordinal));
    }
    void Send(Job job, Settings c, long now, bool live)
    {
        if (job == null)
            return;
        var slot = job.Timing;
        if (job.IsSwap && swapErrors >= 3)
            return;
        int i = (int)slot;
        if (!live || Config != c || live != Live || Stop || !e.Due(job, now, i < 0 ? 0 : c.Delay[i]))
            return;

        try
        {
            if (!AllowedRequest(job, c) || !Live || Stop || Config != c)
                return;
            Trace("send " +
                  (job.Kind == ActionKind.Incoming
                       ? job.Key.Split('/')[1] + (job.Path.EndsWith("/accept") ? " accept" : " decline")
                       : job.Key) +
                  " championId=" + job.Champ + " delayMs=" + (i < 0 ? 0 : c.Delay[i]) +
                  " retry=" + job.Retry + " slots=" + job.FromSlot + "->" + job.ToSlot);
            client.Call(job.Path, job.Id >= 0 || job.Kind == ActionKind.Spells ? "PATCH" : "POST", job.Body);
            if (job.IsSwap)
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
            bool transport = ex is IOException || ex is System.Net.WebException || ex is TimeoutException;
            // Due() already consumed this opportunity. Never repeat an ambiguous write.
            if (transport && (job.Kind == ActionKind.Accept || job.Kind == ActionKind.Pick ||
                              job.Kind == ActionKind.Hover))
            {
                var warning = job.Kind == ActionKind.Accept ? "Annahme unbestätigt · bitte prüfen"
                                                            : "Pick unbestätigt · bitte prüfen";
                Log(warning + " · " + Problem(ex));
                Status(warning);
                if (Warn != null && Live && Config == c)
                    Warn(warning);
                return;
            }
            if (job.IsSwap && transport)
            {
                if (++swapErrors == 3)
                    Log("Tauschanfragen pausiert · bitte manuell tauschen");
                Log(job.Label + " nicht bestätigt · " + Problem(ex) + " · manuell prüfen");
                return;
            }
            if (slot == DelaySlot.Ban)
            {
                Log((transport ? "Ban unbestätigt · " : "Ban abgelehnt · ") + job.Label + " · " + Problem(ex) + " · manuell prüfen");
                return;
            }
            if (job.Kind == ActionKind.DraftChat || job.Kind == ActionKind.ResultChat ||
                job.Kind == ActionKind.Spells)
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
            if (j.Kind == ActionKind.BanHover && a.N("championId") == j.Champ)
            {
                Trace("confirmed " + j.Key + " championId=" + j.Champ);
                Log("Bestätigt · " + j.Label);
            }
            else if (a.B("completed") && a.N("championId") == j.Champ)
            {
                Trace("confirmed " + j.Key + " championId=" + j.Champ);
                Log("Bestätigt · " + j.Label);
            }
            else if (current.Ban && j.Kind == ActionKind.Ban &&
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
    internal volatile string LastInterruption;
    internal static int PhaseInterval(string state)
    {
        if (state == "None") return 1200;
        if (state == "InProgress") return 2000;
        if (state == "ReadyCheck" || state == "ChampSelect") return 130;
        return 320;
    }
    int failures;
    bool quietPhaseRetry;

    string lastDraft = null;
    readonly Requeue queue = new Requeue();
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
        Send(e.Queue(r), c, now, live);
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
                    quietPhaseRetry = false;
                    path = c.Folder;
                    generation++;
                    catalog = null;
                    e.Names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                }
                reason = "Client-Status";
                long phaseStart = clock.ElapsedMilliseconds;
                string p = client.Call(Client.PhasePath) as string;
                // A slow idle response may already be obsolete. Confirm once before waiting again.
                if (p == "None" && live && Live && !Stop &&
                    clock.ElapsedMilliseconds - phaseStart >= PhaseInterval("None"))
                {
                    Trace("slow idle phase recheck");
                    p = client.Call(Client.PhasePath) as string;
                }
                var now = clock.ElapsedMilliseconds;
                if (String.IsNullOrEmpty(p))
                    throw new IOException();
                if (Phase != p)
                    Trace("phase " + (Window.KnownPhase(p) ? p : "unknown"));
                if (Report != null && (old != c || wasLive != live))
                    Report.Options(c, live);
                if (Phase != p || failures > 0) Trace("phase read confirmed intervalMs=" + (live && Live ? PhaseInterval(p) : IdleInterval));
                Phase = p;
                bool restoring = !Connected && LastInterruption != null && !quietPhaseRetry;
                if (quietPhaseRetry) Trace("phase retry succeeded");
                quietPhaseRetry = false;
                Connected = true;
                if (!live || !Live)
                {
                    PausedStatus(p, c, restoring);
                    continue;
                }
                if (catalog == null)
                    BeginCatalog(client);
                if (catalog != null)
                    PublishCatalog();
                lastError = "";
                if (p != "ChampSelect")
                {
                    invalidDraft = false;
                    sentGame = null;
                    lastDraft = null;
                }
                queue.Configure(c, live, Log);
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
                        foreach (var key in pending.Keys.Where(j => j.IsBan).ToArray())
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
                string countdown = !live ? null
                                         : queue.Tick(client, p, observed, now, c.QueueDelay,
                                                      () => Live && !Stop && Config == c, Log, Trace);
                Status(countdown ?? (catalog != null && catalog.Full == null && catalog.Delayed && e.Names.Count == 0
                                         ? "Verbunden · Championliste lädt …"
                                         : "Verbunden  /  " + p));
                if (p == "ReadyCheck" && c.Accept)
                    ReadyCheck(c, now, live);
                else if (p == "ChampSelect")
                    Draft(c, now, live);
                if (restoring)
                {
                    Trace("client connection restored");
                    Log("Verbindung wiederhergestellt");
                }
                failures = 0;
                shutdown.Token.WaitHandle.WaitOne(PhaseInterval(p));
            }
            catch (Exception ex)
            {
                if (Stop)
                    break;
                bool waiting = reason == "League suchen" &&
                               (ex is FileNotFoundException || ex is DirectoryNotFoundException);
                if (!waiting && Report != null && lastError != reason + " · " + Problem(ex))
                    Report.Error(reason, ex);
                // Suppress only the first isolated phase timeout. Invalidate actions immediately.
                var webError = ex as System.Net.WebException;
                quietPhaseRetry = Connected && failures == 0 && reason == "Client-Status" &&
                    (ex is TimeoutException || (webError != null && webError.Status == System.Net.WebExceptionStatus.Timeout));
                if (Connected && failures == 0)
                    LastInterruption = DateTime.Now.ToString("HH:mm:ss");
                Connected = false;
                pending.Clear();
                if (client != null && reason != "League suchen" && !waiting &&
                    !(ex is UnauthorizedAccessException) &&
                    (ex is IOException || ex is System.Net.WebException || ex is TimeoutException) &&
                    ++failures <= 2)
                {
                    Trace("read retry=" + failures + " " + reason);
                    if (!quietPhaseRetry) Status("Verbindung wird geprüft …");
                    shutdown.Token.WaitHandle.WaitOne(250 * failures);
                    continue;
                }
                failures = 0;
                queue.Reset(Log);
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
                if (!Live) WaitPaused();
                else shutdown.Token.WaitHandle.WaitOne(1800);
            }
        }
    }
}
