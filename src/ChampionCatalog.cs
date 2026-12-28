using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Worker
{
    public Action<string[]> Roster;
    public Action<string, byte[]> Portrait;
    // Snapshot taken on the UI thread, never read the live image dictionary here.
    internal string[] EmbeddedNames = new string[0];
    volatile int generation;
    // A disconnected client's background thread can only write to its own mailbox.
    sealed class Catalog
    {
        internal volatile Dictionary<string, int> Full, Partial;
        internal volatile bool Delayed;
    }
    Catalog catalog;
    long catalogStart;
    void BeginCatalog(IClient source)
    {
        generation++;
        var ticket = catalog = new Catalog();
        catalogStart = clock.ElapsedMilliseconds;
        e.Names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int token = generation;
        new Thread(
            () =>
            {
                int delay = 1500;
                while (Live && !Stop && token == generation)
                {
                    foreach (string endpoint in new[] { "/lol-game-data/assets/v1/champion-summary.json",
                                                        "/lol-champions/v1/owned-champions-minimal" })
                    {
                        if (!Live || Stop || generation != token)
                            return;
                        bool full = endpoint.EndsWith(".json");
                        if (!full && ticket.Partial != null)
                            continue;
                        try
                        {
                            var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                            foreach (var row in Data.Rows(source.Call(endpoint)))
                                Register(names, row);
                            if (names.Count == 0)
                                continue;
                            if (full)
                            {
                                ticket.Full = names;
                                return;
                            }
                            ticket.Partial = names;
                        }
                        catch (Exception ex)
                        {
                            if (!Live || Stop || generation != token)
                                return;
                            if (Report != null)
                                Report.Error(full ? "catalog" : "catalog fallback", ex);
                        }
                    }
                    ticket.Delayed = true;
                    if (shutdown.Token.WaitHandle.WaitOne(delay))
                        return;
                    delay = Math.Min(30000, delay * 2);
                }
            }) { IsBackground = true }
            .Start();
    }
    void PublishCatalog()
    {
        var full = catalog.Full;
        var available = full ?? catalog.Partial;
        if (available == null || available == e.Names)
            return;
        e.Names = available;
        Trace("catalog " + (full == null ? "partial" : "full") + " count=" + available.Count);
        if (full == null)
            return; // Keep the embedded search list when only owned champions are known.
        if (Roster != null)
            Roster(available.Keys.OrderBy(n => n).ToArray());
        LoadPortraits(client, available);
    }
    void LoadPortraits(IClient local, Dictionary<string, int> names)
    {
        int token = ++generation;
        if (Portrait == null)
            return;
        var embedded = new HashSet<string>(EmbeddedNames, StringComparer.OrdinalIgnoreCase);
        var missing = names.Where(n => !embedded.Contains(n.Key)).ToArray();
        if (missing.Length == 0) return;
        var first = Config.Picks.Concat(Config.Bans).ToArray();
        new Thread(
            () =>
            {
                foreach (var x in missing.OrderByDescending(n => first.Contains(n.Key)).ThenBy(n => n.Key))
                {
                    if (!Live || Stop || generation != token || !Connected)
                        return;
                    try
                    {
                        var bytes = local.Call("/lol-game-data/assets/v1/champion-icons/" + x.Value + ".png")
                                        as byte[];
                        if (bytes != null && bytes.Length > 0 && !Stop && generation == token)
                            Portrait(x.Key, bytes);
                    }
                    catch (Exception ex)
                    {
                        if (ex is TimeoutException || ex is System.Net.WebException || ex is IOException)
                            return;
                    }
                    Thread.Sleep(20);
                }
            }) { IsBackground = true }
            .Start();
    }
}
