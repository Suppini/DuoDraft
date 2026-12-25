using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Worker
{
    string postMatch = "";
    bool played;
    long nextRoomCheck, roomDeadline;
    void PostGame(Settings c, string phase, long now, bool live)
    {
        if (phase == "InProgress")
        {
            played = true;
            return;
        }
        if (phase == "WaitingForStats" || phase == "PreEndOfGame" || phase == "Reconnect" ||
            phase == "GameStart")
            return;
        if (phase != "EndOfGame" || !live || !c.EndChat || !played || String.IsNullOrEmpty(postMatch))
        {
            played = false;
            postMatch = "";
            roomDeadline = nextRoomCheck = 0;
            return;
        }
        if (now < nextRoomCheck)
            return;
        if (roomDeadline == 0)
            roomDeadline = now + 20000;
        if (now >= roomDeadline)
        {
            Log("Kein eindeutiger Ergebnis-Chat");
            postMatch = "";
            return;
        }
        nextRoomCheck = now + 1000;
        Job job;
        try
        {
            var stats = client.Call("/lol-end-of-game/v1/eog-stats-block") as D;
            if (stats.S("gameId") != postMatch)
                return;
            job = Engine.EndChatJob(c, postMatch, stats, client.Call("/lol-chat/v1/conversations"));
        }
        catch
        {
            return;
        }
        if (job == null)
            return;
        postMatch = ""; // Never retry an uncertain POST, including after a pause.
        Send(job, c, DelaySlot.Immediate, now, live);
    }
    void DraftChat(Settings c, D s, long now, bool live)
    {
        if (c.Chat && !e.Practice && sentGame != e.Game && !e.Done.Contains("chat") && now >= chatAt)
        {
            chatAt = now + 500;
            try
            {
                var j = Engine.ChatJob(c, s, client.Call("/lol-chat/v1/conversations"));
                if (j != null)
                {
                    Send(j, c, DelaySlot.Immediate, now, live);
                    if (live && e.Done.Contains("chat"))
                        sentGame = e.Game;
                }
            }
            catch
            {
                chatAt = now + 3000;
            }
        }
    }
}
