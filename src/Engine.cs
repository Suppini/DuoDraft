using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;

public static class Data
{
    public static string S(this D d, string k)
    {
        return d != null && d.ContainsKey(k) ? Convert.ToString(d[k]) : "";
    }
    public static int N(this D d, string k)
    {
        int n;
        return int.TryParse(d.S(k), out n) ? n : -1;
    }
    public static bool B(this D d, string k)
    {
        return d.S(k) == "True";
    }
    public static IEnumerable<object> Items(object o)
    {
        return (o as System.Collections.IList ?? new object[0]).Cast<object>();
    }
    public static IEnumerable<D> Rows(object o)
    {
        return Items(o).OfType<D>();
    }
    public static D Obj(this D d, string k)
    {
        return d != null && d.ContainsKey(k) ? d[k] as D : null;
    }
    public static IEnumerable<D> Rows(this D d, string k)
    {
        return Rows(d.ContainsKey(k) ? d[k] : null);
    }
}
public enum ActionKind
{
    Accept,
    Hover,
    Pick,
    BanHover,
    Ban,
    Swap,
    GiveLast,
    Incoming,
    Spells,
    DraftChat,
    ResultChat
}
public class Job
{
    public string Key, Label, Path, Body;
    public int Id = -1, Champ;
    public string Target;
    public bool Retry;
    public int FromSlot = -1, ToSlot = -1;
    public readonly ActionKind Kind;
    internal bool IsBan
    {
        get {
            return Kind == ActionKind.Ban || Kind == ActionKind.BanHover;
        }
    }
    internal bool IsSwap
    {
        get {
            return Kind == ActionKind.Swap || Kind == ActionKind.GiveLast || Kind == ActionKind.Incoming;
        }
    }
    internal DelaySlot Timing
    {
        get {
            switch (Kind)
            {
            case ActionKind.Accept:
                return DelaySlot.Queue;
            case ActionKind.Hover:
                return DelaySlot.Hover;
            case ActionKind.Pick:
                return DelaySlot.Pick;
            case ActionKind.BanHover:
            case ActionKind.Ban:
                return DelaySlot.Ban;
            case ActionKind.Swap:
            case ActionKind.GiveLast:
                return DelaySlot.Swap;
            default:
                return DelaySlot.Immediate;
            }
        }
    }
    public Job(ActionKind kind, string k, string label, string path, string body = null)
    {
        Kind = kind;
        Key = k;
        Label = label;
        Path = path;
        Body = body;
    }
}
public partial class Engine
{
    public const string Session = "/lol-champ-select/v1/session", Ready = "/lol-matchmaking/v1/ready-check";
    public Dictionary<string, int> Names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public bool MissingBanList;
    public HashSet<int> Picks = new HashSet<int>(), Bans = new HashSet<int>();
    public HashSet<string> Done = new HashSet<string>();
    Dictionary<string, long> since = new Dictionary<string, long>();
    public string Game = null;
    readonly Dictionary<string, Job> sent = new Dictionary<string, Job>();
    readonly Dictionary<string, long> sentAt = new Dictionary<string, long>();
    public void Reset()
    {
        sent.Clear();
        sentAt.Clear();
        givenFrom = givenTo = -1;
        Done.Clear();
        since.Clear();
        Picks.Clear();
        Bans.Clear();
        MissingBanList = false;
        Game = null;
    }
    public bool Due(Job j, long now, int delay)
    {
        if (j == null)
            return false;
        if (j.Retry)
            return Done.Add(j.Key + "/2");
        if (Done.Contains(j.Key))
            return false;
        if (!since.ContainsKey(j.Key))
            since[j.Key] = now;
        if (now - since[j.Key] < delay)
            return false;
        Done.Add(j.Key);
        return true;
    }
    public Job Queue(D r)
    {
        if (r.S("state") != "InProgress" || r.S("playerResponse") != "None")
            return null;
        return new Job(ActionKind.Accept, "queue", "Auto-Accept", Ready + "/accept", "{}");
    }
    public int Lookup(string name)
    {
        int n;
        return Names.TryGetValue(name ?? "", out n) ? n : 0;
    }
    public static D[] Actions(D s)
    {
        return Data.Items(s.ContainsKey("actions") ? s["actions"] : null)
            .SelectMany(g => Data.Rows(g))
            .ToArray();
    }
    public bool Practice;
    internal enum DraftMode { Unknown, Normal, Practice }

    internal static DraftMode ResolveMode(params D[] sources)
    {
        bool known = false;
        foreach (var source in sources)
        {
            if (source == null) continue;
            var data = source.Obj("gameData");
            var queue = data.Obj("queue");
            if (PracticeToken(queue.S("type"))) return DraftMode.Practice;
            foreach (var item in new[] { source, data, queue, source.Obj("map"), source.Obj("gameConfig") })
            {
                object raw;
                if (item == null || !item.TryGetValue("gameMode", out raw)) continue;
                var mode = (raw as string ?? "").Trim().ToUpperInvariant();
                if (PracticeToken(mode)) return DraftMode.Practice;
                if (mode != "" && mode != "UNKNOWN" && mode != "NONE" &&
                    mode.All(ch => ch >= 'A' && ch <= 'Z' || ch == '_') &&
                    mode.Any(ch => ch >= 'A' && ch <= 'Z')) known = true;
            }
        }
        return known ? DraftMode.Normal : DraftMode.Unknown;
    }

    static bool PracticeToken(string value)
    {
        return value.Trim().Replace("_", "").Equals("PRACTICETOOL", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsPractice(D flow)
    {
        return ResolveMode(flow) == DraftMode.Practice;
    }

    public static string FriendId(D d)
    {
        string id = d.S("puuid");
        Guid g;
        if (Guid.TryParse(id, out g) && g == Guid.Empty)
            return "";
        return id.Length > 10 ? id : "";
    }
    internal bool UnresolvedRequest;
    public IEnumerable<Job> Incoming(D s, Settings rules = null)
    {
        UnresolvedRequest = false;
        rules = rules ?? new Settings();
        var active = new HashSet<string>();
        var results = new List<Job>();
        foreach (string type in new[] { "pickOrderSwaps", "positionSwaps", "trades" })
        {
            foreach (var sw in s.Rows(type))
            {
                if (sw.S("state") != "RECEIVED" || sw.N("id") < 0 || sw.N("cellId") < 0 ||
                    sw.N("cellId") == s.N("localPlayerCellId"))
                    continue;
                var from = s.Rows("myTeam").Where(t => t.N("cellId") == sw.N("cellId")).ToArray();
                if (from.Length != 1)
                    continue;
                bool rejectAll = rules.Incoming == RequestPolicy.DeclineAll;
                if (!rejectAll && (!rules.AcceptFriends || rules.Incoming == RequestPolicy.Manual))
                    continue;
                int decision =
                    rejectAll ? 0
                              : PartyDecision(from[0], s.Rows("myTeam").ToArray(), s.N("localPlayerCellId"));
                if (decision < 0)
                {
                    UnresolvedRequest = true;
                    continue;
                }
                bool accept = decision == 1;
                if (type == "trades" && rules.Incoming < RequestPolicy.PartyOnly)
                    continue;
                if (!accept && !rejectAll && rules.Incoming != RequestPolicy.PartyOnly)
                    continue;
                string route = type == "trades"           ? "trades"
                               : type == "pickOrderSwaps" ? "pick-order-swaps"
                                                          : "position-swaps";
                string k = "incoming/" + type + "/" + sw.N("id") + "/" + sw.N("cellId");
                active.Add(k);
                results.Add(
                    new Job(ActionKind.Incoming, k,
                            (type == "trades"           ? "Champion"
                             : type == "pickOrderSwaps" ? "Pickplatz"
                                                        : "Rolle") +
                                (accept ? " · Gruppe annehmen" : " · ablehnen"),
                            Session + "/" + route + "/" + sw.N("id") + (accept ? "/accept" : "/decline")));
            }
        }
        Done.RemoveWhere(k => k.StartsWith("incoming/") && !active.Contains(k));
        return results;
    }
    public static bool ActiveBan(D a, int me, string phase)
    {
        if (me < 0 || a.N("actorCellId") != me || a.N("id") < 0 || a.B("completed") ||
            !a.S("type").Equals("ban", StringComparison.OrdinalIgnoreCase))
            return false;
        if (phase == "PLANNING" || phase == "FINALIZATION" || phase == "PICK")
            return false;
        return a.B("isInProgress") || (phase == "BAN" && !a.ContainsKey("isInProgress"));
    }
    internal bool RoleMatches(Settings c, D own)
    {
        return own != null &&
               (Practice || String.IsNullOrEmpty(c.Role) ||
                String.Equals(own.S("assignedPosition"), c.Role, StringComparison.OrdinalIgnoreCase));
    }
    public IEnumerable<Job> Plan(D s, Settings c, long now = 0)
    {
        var phase = s.Obj("timer").S("phase").ToUpperInvariant();
        bool draft = phase == "PLANNING" || phase == "BAN_PICK" || phase == "BAN";
        var me = s.N("localPlayerCellId");
        var team = s.Rows("myTeam").ToArray();
        var own = team.FirstOrDefault(t => t.N("cellId") == me);
        // Check every snapshot before any outgoing action, including retries and duo follow-ups.
        if (me < 0 || !RoleMatches(c, own))
            yield break;
        var acts = Actions(s);
        var used = new HashSet<int>(acts.Where(a => a.B("completed")).Select(a => a.N("championId")));
        foreach (var t in team)
            if (t != own)
                used.Add(t.N("championId"));
        var protect =
            new HashSet<int>(team.Select(t => t.N("championPickIntent")).Concat(c.Picks.Select(Lookup)));
        foreach (var t in team.Where(x => x != own))
            protect.Add(t.N("championId"));
        foreach (var t in acts.Where(x => x.S("type") == "pick" &&
                                          team.Any(m => m.N("cellId") == x.N("actorCellId"))))
            protect.Add(t.N("championId"));
        foreach (var a in acts)
        {
            if (a.N("actorCellId") != me || a.B("completed") || a.N("id") < 0)
                continue;
            bool hover = phase == "PLANNING" && !(Practice && a.B("isInProgress")),
                 ban = a.S("type").Equals("ban", StringComparison.OrdinalIgnoreCase);
            if (ban)
            {
                if (!ActiveBan(a, me, phase) || (!c.Ban && a.N("championId") > 0))
                    continue;
                hover = !c.Ban;
            }
            else
            {
                if (!draft || phase == "BAN" || a.S("type") != "pick")
                    continue;
                if (hover ? (!c.Hover || a.N("championId") > 0) : (!a.B("isInProgress") || !c.Pick))
                    continue;
            }
            var pool = ban ? Bans : Picks;
            var name = (ban ? c.Bans : c.Picks)
                           .FirstOrDefault(n =>
                                           {
                                               int i = Lookup(n);
                                               return i > 0 &&
                                                      (pool.Contains(i) || (ban && MissingBanList) ||
                                                       (Practice && !ban && pool.Count == 0)) &&
                                                      !used.Contains(i) && (!ban || !protect.Contains(i));
                                           });
            if (name == null)
                continue;
            if (ban && a.N("championId") > 0 && a.N("championId") != Lookup(name))
                continue;
            int champ = Lookup(name), id = a.N("id");
            var kind = ban ? (hover ? "Ban-Hover" : "Ban") : hover ? "Hover" : "Pick";
            yield return new Job(ban ? (hover ? ActionKind.BanHover : ActionKind.Ban)
                                     : (hover ? ActionKind.Hover : ActionKind.Pick),
                                 kind + id, kind + " · " + name, Session + "/actions/" + id,
                                 "{\"championId\":" + champ + ",\"completed\":" + (hover ? "false" : "true") +
                                     "}") { Id = id, Champ = champ };
        }
        if (!draft || Practice || c.Swap < 1 || c.Swap > 3)
            yield break;
        var request = Outgoing(s, c.Swap, team, me);
        if (request == null)
            yield break;
        if (Done.Contains(request.Key))
        {
            Job first;
            if (c.RetrySeconds < 2 || Done.Contains(request.Key + "/2") ||
                !sent.TryGetValue(request.Key, out first) ||
                now - sentAt[request.Key] < c.RetrySeconds * 1000L || first.Path != request.Path ||
                first.Target != request.Target || first.FromSlot != request.FromSlot ||
                first.ToSlot != request.ToSlot)
                yield break;
            request.Retry = true;
            request.Label += " · 2/2";
        }
        yield return request;
    }
    int givenFrom = -1, givenTo = -1;
    public void SentSwap(Job job, long now = 0)
    {
        if (job.Retry || (job.Kind != ActionKind.GiveLast && job.Kind != ActionKind.Swap))
            return;
        sent[job.Key] = job;
        sentAt[job.Key] = now;
        if (job.Kind == ActionKind.GiveLast)
        {
            givenFrom = job.FromSlot;
            givenTo = job.ToSlot;
        }
    }
    internal string SwapReason = "";
    Job Outgoing(D s, int mode, D[] team, int me)
    {
        SwapReason = "";
        bool order = (SwapMode)mode != SwapMode.Role;
        var cells = team.Select(t => t.N("cellId")).ToArray();
        if (cells.Contains(-1) || cells.Distinct().Count() != cells.Length || !s.ContainsKey("actions"))
            return null;
        // Each nested action array is a simultaneous pick round. Keep its index.
        var picks =
            Data.Items(s["actions"])
                .SelectMany((round, index) =>
                                Data.Rows(round)
                                    .Where(a => a.S("type") == "pick" && cells.Contains(a.N("actorCellId")))
                                    .Select(a => new { Round = index, Cell = a.N("actorCellId"),
                                                       Locked = a.B("completed") }))
                .ToArray();
        if (picks.Length < 2 || picks.Select(p => p.Cell).Distinct().Count() != picks.Length)
            return null;
        int own = Array.FindIndex(picks, p => p.Cell == me);
        if (own <= 0 || picks[own].Locked)
            return null;
        int target = 0;
        bool offer = false;
        if ((SwapMode)mode == SwapMode.GiveLastToDuo)
        {
            if (party.Length != 1)
            {
                SwapReason = "Duo nicht eindeutig";
                return null;
            }
            if (picks.Length != team.Length)
            {
                SwapReason = "Warte auf Pickreihenfolge";
                return null;
            }
            var mates = team.Where(t => t.N("cellId") != me && PartyDecision(t, team, me) == 1).ToArray();
            if (mates.Length != 1)
            {
                SwapReason = "Duo nicht eindeutig";
                return null;
            }
            int mate = Array.FindIndex(picks, p => p.Cell == mates[0].N("cellId"));
            if (mate < 0)
                return null;
            if (Done.Contains("giveLast"))
            {
                // A successful POST is only a request. Wait for both players to exchange slots.
                if (own == givenFrom && mate == givenTo && !Done.Contains("swap"))
                {
                    target = mate;
                    offer = true;
                }
                else if (own != givenTo || mate != givenFrom)
                    return null;
            }
            else if (picks[own].Round == picks[picks.Length - 1].Round &&
                     picks[mate].Round < picks[own].Round)
            {
                target = mate;
                offer = true;
            }
        }
        if (picks[target].Locked || (order && picks[target].Round >= picks[own].Round))
            return null;
        var swaps = s.Rows(order ? "pickOrderSwaps" : "positionSwaps").ToArray();
        if (swaps.Any(x => x.S("state") == "SENT" || x.S("state") == "RECEIVED"))
            return null;
        var options =
            swaps.Where(t => t.N("cellId") == picks[target].Cell && t.S("state") == "AVAILABLE").ToArray();
        if (options.Length != 1 || options[0].N("id") < 0)
            return null;
        var player = team.Single(t => t.N("cellId") == picks[target].Cell);
        return new Job(offer ? ActionKind.GiveLast : ActionKind.Swap, offer ? "giveLast" : "swap",
                       offer ? "Letzten Pick anbieten"
                             : (order ? "Pickplatz" : "Rolle") + " anfragen · First Pick",
                       Session + (order ? "/pick-order-swaps/" : "/position-swaps/") + options[0].N("id") +
                           "/request") { Target = player.S("puuid") + "|" + player.S("summonerId") + "|" +
                                                    player.S("assignedPosition") + "|" + picks[target].Cell,
                                           FromSlot = own, ToSlot = target };
    }
}
