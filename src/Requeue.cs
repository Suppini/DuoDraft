using System;
using System.Linq;
using System.IO;
using D = System.Collections.Generic.Dictionary<string, object>;

// Only a verified non-practice draft with the same party leader can arm a restart.
sealed class Requeue
{
    const string Lobby = "/lol-lobby/v2/lobby", Search = Lobby + "/matchmaking/search";
    const string Checking = "Neustart wird geprüft …";
    string group, previous = "", returnPhase;
    object session;
    int delay = -1, attempts;
    bool armed, stopping;
    long due = -1, stopUntil, unclearAt = -1, checkUntil;
    public void Configure(Settings c, bool live, Action<string> log)
    {
        if (!live || c.QueueDelay < 0 || session != c.SessionKey || delay != c.QueueDelay)
        {
            Reset(log);
            if (live && c.QueueDelay >= 0)
            {
                session = c.SessionKey;
                delay = c.QueueDelay;
            }
        }
    }
    public void Reset(Action<string> log)
    {
        if (armed || returnPhase != null || due >= 0)
            Cancel(log, "Neustart abgebrochen");
        previous = "";
        group = null;
        session = null;
        delay = -1;
        unclearAt = -1;
    }
    public void Draft()
    {
        armed = group != null;
        unclearAt = -1;
    }
    public void ExcludeDraft()
    {
        armed = false;
        unclearAt = -1;
    }
    public void Unclear(long now, Action<string> log)
    {
        if (!armed)
            return;
        if (unclearAt < 0)
            unclearAt = now;
        if (now - unclearAt > 2500)
            Cancel(log, "Neustart abgebrochen · Draftdaten unklar");
    }
    string Cancel(Action<string> log, string message)
    {
        armed = stopping = false;
        returnPhase = null;
        due = -1;
        attempts = 0;
        unclearAt = -1;
        group = null;
        log(message);
        return message;
    }
    string Retry(long now, Action<string> log)
    {
        if (++attempts > 2 || now > checkUntil)
            return Cancel(log, "Neustart abgebrochen · Lobby unklar");
        if (attempts == 1)
            log(Checking);
        return Checking;
    }
    static string Fingerprint(D lobby)
    {
        var me = lobby.Obj("localMember");
        var cfg = lobby.Obj("gameConfig");
        if (!me.B("isLeader") || cfg.N("queueId") <= 0 || cfg.B("isCustomGame") || lobby.S("partyId") == "" ||
            me.S("puuid") == "")
            return null;
        var ids = lobby.Rows("members")
                      .Select(m => m.S("puuid"))
                      .OrderBy(id => id, StringComparer.Ordinal)
                      .ToArray();
        if (!ids.Contains(me.S("puuid")) || ids.Contains("") || ids.Distinct().Count() != ids.Length)
            return null;
        return lobby.S("partyId") + "|" + cfg.N("queueId") + "|" + me.S("puuid") + "|" +
               String.Join(",", ids);
    }
    public string Tick(IClient client, string phase, D lobby, long now, int seconds, Func<bool> active,
                       Action<string> log, Action<string> trace = null)
    {
        if (seconds < 0 || seconds >= 3600)
            return null;
        string last = previous;
        previous = phase;
        if (last == "ChampSelect" && phase != "ChampSelect")
        {
            if (armed && unclearAt >= 0 && now - unclearAt > 2500)
                return Cancel(log, "Neustart abgebrochen · Draftdaten unklar");
            if (armed && (phase == "Lobby" || phase == "Matchmaking"))
            {
                returnPhase = phase;
                attempts = 0;
                checkUntil = now + 2500;
            }
            armed = false;
        }
        bool writing = false;
        try
        {
            if (returnPhase != null)
            {
                if (phase != returnPhase || !active() || now > checkUntil)
                    return Cancel(log, "Neustart abgebrochen");
                var current = lobby ?? client.Call(Lobby) as D;
                if (current == null)
                    return Retry(now, log);
                if (Fingerprint(current) != group)
                    return Cancel(log, "Neustart abgebrochen · Gruppe geändert");
                var dodge = (client.Call("/lol-gameflow/v1/session") as D).Obj("gameDodge");
                if (dodge == null)
                    return Retry(now, log);
                if (dodge.S("state") != "StrangerDodged" || dodge.S("phase") != "ChampSelect")
                    return Cancel(log, "Neustart abgebrochen · Dodge unbestätigt");
                if (trace != null)
                    trace("confirmed stranger dodge, same party");
                if (phase == "Matchmaking")
                {
                    if (seconds == 0)
                    {
                        returnPhase = null;
                        log("Spielsuche läuft bereits");
                        return null;
                    }
                    if (!active() ||
                        client.Call("/lol-gameflow/v1/gameflow-phase") as string != "Matchmaking" ||
                        !active())
                        return Cancel(log, "Neustart abgebrochen");
                    writing = true;
                    client.Call(Search, "DELETE");
                    writing = false;
                    stopping = true;
                    stopUntil = now + 5000;
                }
                log("Dodge erkannt · " + seconds + " s");
                returnPhase = null;
                attempts = 0;
                due = now + seconds * 1000L;
                checkUntil = due + 2500;
            }
            if (due < 0)
            {
                if (phase != "ChampSelect" && (lobby != null || last != phase))
                    group = Fingerprint(lobby);
                return null;
            }
            if (stopping && phase == "Matchmaking" && now < stopUntil)
                return "Spielsuche";
            stopping = false;
            if (phase != "Lobby" || !active())
                return Cancel(log, "Neustart abgebrochen");
            if (lobby != null && Fingerprint(lobby) != group)
                return Cancel(log, "Neustart abgebrochen · Gruppe geändert");
            if (now < due)
                return "Neue Suche in · " + TimeSpan.FromMilliseconds(due - now + 999).ToString(@"mm\:ss");
            if (attempts == 0)
                checkUntil = now + 2500;
            if (now > checkUntil)
                return Cancel(log, "Neustart abgebrochen · Lobby unklar");
            var verified = client.Call(Lobby) as D;
            if (verified == null)
                return Retry(now, log);
            if (Fingerprint(verified) != group)
                return Cancel(log, "Neustart abgebrochen · Gruppe geändert");
            if (!verified.B("canStartActivity") ||
                client.Call("/lol-gameflow/v1/gameflow-phase") as string != "Lobby" || !active())
                return Cancel(log, "Neustart abgebrochen");
            due = -1;
            writing = true;
            client.Call(Search, "POST");
            writing = false;
            log("Spielsuche gestartet");
        }
        catch (Exception ex)
        {
            if (trace != null)
                trace("requeue " + (writing ? "write " : "read ") + Worker.Problem(ex));
            if (!writing && (ex is TimeoutException || ex is IOException || ex is System.Net.WebException))
                return Retry(now, log);
            return Cancel(log, "Neustart fehlgeschlagen");
        }
        return null;
    }
}
