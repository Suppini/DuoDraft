using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Worker
{
    int swapErrors;
    bool invalidDraft;
    long modeCheckAt;
    string unresolvedGame;
    bool soloWithoutRole;
    void Draft(Settings c, long now, bool live)
    {
        reason = "Championauswahl";
        var s = client.Call(Engine.Session) as D;
        if (!DraftGuard.Valid(s))
        {
            pending.Clear();
            queue.Unclear(now, Log);
            if (!invalidDraft)
            {
                Trace("draft schema rejected");
                Log("Draftdaten unklar · bitte manuell spielen");
            }
            invalidDraft = true;
            Status("Draftdaten unklar · bitte manuell spielen");
            return;
        }
        invalidDraft = false;
        if (s != null)
        {
            if (e.Game != s.S("gameId"))
            {
                pending.Clear();
                soloWithoutRole =
                    s.Rows("myTeam").Count() == 1 && s.Rows("myTeam").First().S("assignedPosition") == "";
                if (soloWithoutRole && unresolvedGame == s.S("gameId") && now < modeCheckAt && !Engine.IsPractice(s))
                {
                    Status("Spielmodus wird geprüft …");
                    return;
                }
                var mode = Engine.ResolveMode(s);
                if (mode != Engine.DraftMode.Practice)
                    mode = Engine.ResolveMode(s, client.Call("/lol-gameflow/v1/session") as D);
                if (mode != Engine.DraftMode.Practice && soloWithoutRole)
                {
                    var lobby = client.Call("/lol-lobby/v2/lobby") as D;
                    var lobbyMode = Engine.ResolveMode(lobby);
                    if (mode == Engine.DraftMode.Unknown || lobbyMode == Engine.DraftMode.Practice)
                        mode = lobbyMode;
                    if (mode == Engine.DraftMode.Unknown)
                    {
                        unresolvedGame = s.S("gameId");
                        modeCheckAt = now + 200;
                        queue.ExcludeDraft();
                        if (e.Done.Add("waitingMode"))
                            Trace("practice mode unresolved");
                        Status("Spielmodus wird geprüft …");
                        return;
                    }
                }
                e.Practice = mode == Engine.DraftMode.Practice;
                unresolvedGame = null;
                e.Reset();
                swapErrors = 0;
                e.Game = s.S("gameId");
                Trace("draft practice=" + e.Practice +
                      " premades=" + (e.PartyNames == null ? -1 : e.PartyNames.Length));
                if (e.Practice)
                    Log("Practice Tool · Rollenfilter aus");
                if (c.AcceptFriends && c.Incoming != RequestPolicy.DeclineAll && !e.Practice)
                    Log(e.HasPartner  ? "Gruppe · " + e.PartyNames.Length
                        : e.KnownSolo ? "Solo"
                                      : "Keine Premades erkannt · Swaps manuell");
            }
            if (e.Practice || soloWithoutRole)
                queue.ExcludeDraft();
            else
                queue.Draft();
            Verify(s, now, c);
            var timer = s.Obj("timer").S("phase").ToUpperInvariant();
            var own = s.Rows("myTeam").FirstOrDefault(t => t.N("cellId") == s.N("localPlayerCellId"));
            var profile = c;
            if (!e.Practice)
                postMatch = e.Game;
            bool roleOk = e.RoleMatches(profile, own);
            if (live && !roleOk && c.Swap > 0 && e.Done.Add("swaprole"))
                Log("Ausgehende Anfragen pausiert · Rollenfilter");
            if (roleOk)
                e.Done.Remove("swaprole");
            if (!roleOk)
                Status("Pick/Ban pausiert · Rolle: " +
                       (own.S("assignedPosition") == "" ? "keine" : own.S("assignedPosition")));
            if ((c.AcceptFriends || c.Incoming == RequestPolicy.DeclineAll) && !e.Practice)
            {

                var incoming = e.Incoming(s, c).FirstOrDefault(j => !e.Done.Contains(j.Key));
                if (live && e.UnresolvedRequest && e.Done.Add("unclearSender"))
                    Log("Gruppenzuordnung unklar · Anfrage manuell");
                if (incoming != null)
                {
                    Send(incoming, c, now, live);
                }
            }
            int me = s.N("localPlayerCellId");
            var acts = Engine.Actions(s);
            var ban = acts.FirstOrDefault(a => Engine.ActiveBan(a, me, timer));
            bool myBan = ban != null;
            if (Report != null)
            {
                string draftState =
                    "draft stage=" + (Window.KnownPhase(timer) ? timer : "unknown") +
                    " roleMatches=" + roleOk + " activeBan=" + myBan + " activePick=" +
                    acts.Any(a => a.N("actorCellId") == me && a.S("type") == "pick" && a.B("isInProgress")) +
                    " pendingSwaps=" +
                    new[] { "pickOrderSwaps", "positionSwaps", "trades" }.Sum(
                        key => s.Rows(key).Count(x => x.S("state") == "SENT" || x.S("state") == "RECEIVED"));
                if (lastDraft != draftState)
                {
                    Trace(draftState);
                    lastDraft = draftState;
                }
            }
            if (live && roleOk && e.Done.Add("banprofile"))
                Log(BanInfo(c));
            if (live && myBan && e.Done.Add("banseen"))
                Log("Ban-Phase · " + timer + " · #" + ban.N("id"));
            if (live && !myBan && !e.Done.Contains("banseen") && c.Bans.Any(x => !String.IsNullOrEmpty(x)) &&
                acts.Any(a => a.N("actorCellId") == me && a.S("type") == "pick" && a.B("isInProgress") &&
                              timer != "PLANNING") &&
                e.Done.Add("banmissed"))
            {
                var ownBan = acts.FirstOrDefault(a => a.N("actorCellId") == me && a.S("type") == "ban");
                Log("Keine aktive Ban-Aktion erkannt · " + timer + " · " +
                    (ownBan == null ? "—" : "#" + ownBan.N("id") + " completed=" + ownBan.B("completed")));
            }
            if (timer == "PLANNING" || timer == "BAN_PICK" || timer == "BAN" || myBan)
            {
                reason = "Champions prüfen";
                if (!myBan && roleOk && (c.Hover || c.Pick) && e.Picks.Count == 0)
                    e.Picks = Pool("pickable");
                bool configured = c.Bans.Any(x => !String.IsNullOrWhiteSpace(x));
                if (myBan && configured && roleOk && e.Bans.Count == 0 && !e.MissingBanList)
                    LoadBans();
                if (live && myBan && configured && !roleOk && e.Done.Add("banrole"))
                    Log("Ban pausiert · Rollenfilter");
                if (live && e.Names.Count > 0 && myBan && configured && roleOk && ban.N("championId") <= 0 &&
                    !e.Plan(s, c).Any(x => x.IsBan) && e.Done.Add("banblocked"))
                    Log("Ban übersprungen · Hover, eigene Auswahl oder nicht verfügbar");
                if (e.Practice)
                    Status("Practice Tool  /  " + timer);
                var jobs = e.Plan(s, profile, now).ToArray();
                if (live && roleOk && Config == c && Live && !Stop &&
                    (e.Names.Count > 0 || now - catalogStart > 2000))
                {
                    var pick = acts.FirstOrDefault(a => a.N("actorCellId") == me && a.S("type") == "pick" &&
                                                        a.B("isInProgress") && !a.B("completed"));
                    bool needPick = timer != "PLANNING" && pick != null && c.Pick &&
                                    pick.N("championId") <= 0 &&
                                    c.Picks.Any(n => !String.IsNullOrWhiteSpace(n)) &&
                                    !jobs.Any(j => j.Id == pick.N("id"));
                    bool needBan = myBan && configured && ban.N("championId") <= 0 &&
                                   !jobs.Any(j => j.Id == ban.N("id"));
                    if ((needPick || needBan) && e.Done.Add(needPick ? "warnPick" : "warnBan"))
                    {
                        var message = needPick ? "Bitte manuell picken" : "Bitte manuell bannen";
                        Log(message);
                        if (Warn != null)
                            Warn(message);
                    }
                }
                foreach (var j in jobs)
                    Send(j, c, now, live);
                if (live && roleOk && !e.Practice && profile.Outgoing == SwapMode.GiveLastToDuo &&
                    e.SwapReason != "" && e.Done.Add("reason/" + e.SwapReason))
                    Log(e.SwapReason);
            }
            if (roleOk)
                Send(Engine.Spells(c, own), c, now, live);
            DraftChat(c, s, now, live);
        }
    }
}
