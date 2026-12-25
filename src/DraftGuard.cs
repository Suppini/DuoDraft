using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using D = System.Collections.Generic.Dictionary<string, object>;

// Never infer an action or a player from a missing id. Re-evaluate the next snapshot.
internal static class DraftGuard
{
    static readonly string[] Stages = { "PLANNING", "BAN_PICK",     "BAN",
                                        "PICK",     "FINALIZATION", "GAME_STARTING" };
    internal static bool Valid(D session)
    {
        if (session == null || session.N("localPlayerCellId") < 0 ||
            !Stages.Contains(session.Obj("timer").S("phase"), StringComparer.OrdinalIgnoreCase))
            return false;
        long game;
        if (!long.TryParse(session.S("gameId"), out game) || game < 0)
            return false;
        object value;
        if (!session.TryGetValue("myTeam", out value) || !(value is IList))
            return false;
        var cells = new HashSet<int>();
        foreach (var row in (IList)value)
        {
            int id = (row as D).N("cellId");
            if (id < 0 || !cells.Add(id))
                return false;
        }
        if (!cells.Contains(session.N("localPlayerCellId")))
            return false;
        if (!session.TryGetValue("actions", out value) || !(value is IList))
            return false;
        var seen = new HashSet<int>();
        foreach (var group in (IList)value)
        {
            if (!(group is IList))
                return false;
            foreach (var row in (IList)group)
            {
                var a = row as D;
                if (a == null || a.N("id") < 0 || !seen.Add(a.N("id")) || String.IsNullOrEmpty(a.S("type")))
                    return false;
                foreach (var flag in new[] { "completed", "isInProgress" })
                    if (a.ContainsKey(flag) && !(a[flag] is bool))
                        return false;
                if ((a.S("type") == "pick" || a.S("type") == "ban") && a.N("actorCellId") < 0)
                    return false;
            }
        }
        foreach (string key in new[] { "positionSwaps", "pickOrderSwaps", "trades" })
        {
            if (!session.TryGetValue(key, out value) || value == null)
                continue;
            if (!(value is IList))
                return false;
            foreach (var item in (IList)value)
                if (!(item is D))
                    return false;
        }
        return true;
    }
}
