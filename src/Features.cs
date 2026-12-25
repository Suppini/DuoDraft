using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Settings
{
    public string Secondary = "", Message = "", EndMessage = "";
    public string[] OtherPicks = { "", "", "" };
    public int Spell1, Spell2;
    public bool Chat, EndChat;
}
public partial class Engine
{
    D[] party = new D[0];
    bool partyKnown;
    internal bool KnownSolo
    {
        get {
            return partyKnown && !HasPartner;
        }
    }
    readonly Dictionary<string, string> resolved = new Dictionary<string, string>();
    public bool HasPartner
    {
        get {
            return party.Length > 0;
        }
    }
    public string[] PartyNames
    {
        get {
            return partyKnown ? party
                                    .Select(m =>
                                            {
                                                string name;
                                                return resolved.TryGetValue(Key(m), out name)
                                                           ? name
                                                           : DisplayName(m);
                                            })
                                    .ToArray()
                              : null;
        }
    }
    public string PartnerName
    {
        get {
            return String.Join(", ", PartyNames ?? new string[0]);
        }
    }
    static string Key(D m)
    {
        return FriendId(m) + "/" + Sid(m);
    }
    static string Sid(D d)
    {
        long n;
        return long.TryParse(d.S("summonerId"), out n) && n > 0 ? n.ToString() : "";
    }
    public static string DisplayName(D d)
    {
        string name = d.S("gameName"), tag = d.S("tagLine");
        if (tag == "")
            tag = d.S("gameTag");
        if (name == "")
            name = d.S("summonerName");
        if (name == "")
            name = d.S("displayName");
        return name != "" && tag != "" && !name.Contains("#") ? name + "#" + tag : name;
    }
    // 1 = consistent match, 0 = distinct, -1 = missing or contradictory evidence.
    static int CompareMember(D a, D b)
    {
        string p = FriendId(a), q = FriendId(b), x = Sid(a), y = Sid(b);
        bool pu = p != "" && q != "", su = x != "" && y != "";
        if (pu && su && (p == q) != (x == y))
            return -1;
        if (pu)
            return p == q ? 1 : 0;
        if (su)
            return x == y ? 1 : 0;
        return -1;
    }
    public void ResolveName(IClient client)
    {
        foreach (var m in party)
        {
            string key = Key(m), id = FriendId(m);
            if (resolved.ContainsKey(key) || DisplayName(m).Contains("#"))
                continue;
            try
            {
                var d = client.Call(id != "" ? "/lol-summoner/v2/summoners/puuid/" + Uri.EscapeDataString(id)
                                             : "/lol-summoner/v1/summoners/" + Sid(m)) as D;
                var name = DisplayName(d);
                if (name != "" && CompareMember(d, m) == 1)
                    resolved[key] = name;
            }
            catch
            {
            }
        }
    }
    public void Party(D lobby)
    {
        party = new D[0];
        partyKnown = false;
        if (lobby == null)
        {
            resolved.Clear();
            return;
        }
        var members = lobby.Rows("members").ToArray();
        if (members.Length < 1 || members.Length > 5 ||
            members.Length != Data.Items(lobby["members"]).Count())
            return;
        var self = lobby.Obj("localMember");
        var mine = members.Where(m => CompareMember(m, self) == 1).ToArray();
        if (mine.Length != 1)
            return;
        for (int i = 0; i < members.Length; i++)
        {
            var m = members[i];
            if (Key(m) == "/" || m != mine[0] && CompareMember(m, self) == 1)
                return;
            for (int j = 0; j < i; j++)
                if (CompareMember(m, members[j]) != 0)
                    return;
        }
        party = members.Where(m => m != mine[0]).ToArray();
        partyKnown = true;
        foreach (string key in resolved.Keys.Where(k => !party.Any(m => Key(m) == k)).ToArray())
            resolved.Remove(key);
    }
    public bool Trusted(D sender, Settings c)
    {
        return c.AcceptFriends && party.Count(m => CompareMember(m, sender) == 1) == 1;
    }
    // Only an unambiguous draft row may represent a premade. Decline outsiders
    // only when all premades are accounted for in the current team.
    int PartyDecision(D sender, D[] team, int me)
    {
        if (!partyKnown || me < 0 || team.Any(t => t.N("cellId") < 0) ||
            team.Select(t => t.N("cellId")).Distinct().Count() != team.Length)
            return -1;
        if (team.Any(t => t != sender && ((FriendId(sender) != "" && FriendId(sender) == FriendId(t)) ||
                                          (Sid(sender) != "" && Sid(sender) == Sid(t)))))
            return -1;
        // Anonymous slots can only be excluded after every lobby partner has
        // a distinct, positive match elsewhere. Never infer a partner by elimination.
        bool hidden = Key(sender) == "/";
        var mapped = new HashSet<int>();
        bool complete = true, match = false;
        foreach (var member in party)
        {
            int relation = CompareMember(sender, member);
            if (relation < 0 && !hidden)
                return -1;
            var rows = team.Where(t => CompareMember(t, member) == 1).ToArray();
            if (rows.Length > 1 || rows.Any(t => t.N("cellId") == me))
                return -1;
            if (rows.Length == 0)
                complete = false;
            else if (!mapped.Add(rows[0].N("cellId")))
                return -1;
            if (relation == 1)
                match = true;
        }
        return match ? 1 : complete ? 0 : -1;
    }
    public static readonly int[] SpellIds = { 0, 4, 14, 7, 3, 21, 6, 12, 1, 11 };
    public static readonly string[] SpellNames = { "Unverändert", "Flash", "Ignite",   "Heal",    "Exhaust",
                                                   "Barrier",     "Ghost", "Teleport", "Cleanse", "Smite" };
    public static Job Spells(Settings c, D own)
    {
        if (own == null || c.Spell1 == 0 && c.Spell2 == 0)
            return null;
        int a = c.Spell1 == 0 ? own.N("spell1Id") : c.Spell1,
            b = c.Spell2 == 0 ? own.N("spell2Id") : c.Spell2;
        if (a < 1 || b < 1 || a == b || a == own.N("spell1Id") && b == own.N("spell2Id"))
            return null;
        return new Job(ActionKind.Spells, "spells", "Summoner Spells", Session + "/my-selection",
                       new JavaScriptSerializer().Serialize(new { spell1Id = a, spell2Id = b }));
    }
    public static Job EndChatJob(Settings c, string match, D stats, object rooms)
    {
        if (!c.EndChat || String.IsNullOrWhiteSpace(c.EndMessage) || c.EndMessage.Length > 200)
            return null;
        if (String.IsNullOrEmpty(match) || match == "0" || stats.S("gameId") != match || stats.B("invalid"))
            return null;
        string id = stats.S("multiUserChatId");
        if (String.IsNullOrWhiteSpace(id) || id.StartsWith("@"))
            return null;
        var candidates =
            Data.Rows(rooms)
                .Where(r =>
                       {
                           string jid = r.S("id");
                           return jid.Contains("@") && !jid.EndsWith("@") && !jid.Contains("/") &&
                                  (id.Contains("@") ? jid == id : jid.Split(new char[] { '@' })[0] == id);
                       })
                .ToArray();
        if (candidates.Length != 1)
            return null;
        return new Job(ActionKind.ResultChat, "endchat", "Spielende-Chat",
                       "/lol-chat/v1/conversations/" + Uri.EscapeDataString(candidates[0].S("id")) +
                           "/messages",
                       new JavaScriptSerializer().Serialize(new { body = c.EndMessage, type = "chat" }));
    }
    public static Job ChatJob(Settings c, D s, object rooms)
    {
        if (!c.Chat || String.IsNullOrWhiteSpace(c.Message) || c.Message.Length > 200)
            return null;
        var id = s.Obj("chatDetails").S("multiUserChatId");
        var candidates =
            Data.Rows(rooms)
                .Where(r => r.S("type").Equals("championSelect", StringComparison.OrdinalIgnoreCase) &&
                            r.S("id") != "" &&
                            (id == "" ||
                             r.S("id").Split(new char[] { '@' })[0] == id.Split(new char[] { '@' })[0]))
                .ToArray();
        if (candidates.Length != 1)
            return null;
        var room = candidates[0].S("id");
        if (!room.Contains("@") || room.Contains("/"))
            return null;
        return new Job(ActionKind.DraftChat, "chat", "Draft-Chat",
                       "/lol-chat/v1/conversations/" + Uri.EscapeDataString(room) + "/messages",
                       new JavaScriptSerializer().Serialize(new { body = c.Message, type = "chat" }));
    }
}
