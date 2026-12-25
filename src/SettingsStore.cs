using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;

internal enum SwapMode
{
    Off,
    FirstPick,
    Role,
    GiveLastToDuo
}
internal enum RequestPolicy
{
    Legacy = -1,
    Manual,
    Party,
    PartyOnly,
    DeclineAll
}
internal enum DelaySlot
{
    Immediate = -1,
    Hover,
    Pick,
    Ban,
    Swap,
    Queue
}
public partial class Settings
{
    internal SwapMode Outgoing
    {
        get {
            return (SwapMode)Swap;
        }
    }
    internal RequestPolicy Incoming
    {
        get {
            return (RequestPolicy)Policy;
        }
    }
    internal string Recovery;
    internal bool PreserveBackup;
    static bool Valid(Settings s)
    {
        return s != null && s.Picks != null && s.Bans != null && s.Delay != null && s.Picks.Length == 3 &&
               s.Bans.Length == 3 && s.Delay.Length == 5 && s.Delay.All(n => n >= 0 && n <= 5000) &&
               s.Swap >= 0 && s.Swap <= 3 && s.Policy >= -1 && s.Policy <= 3 && s.Folder != null &&
               s.Role != null && s.Picks.All(x => x != null) && s.Bans.All(x => x != null);
    }
    static Settings Parse(string path)
    {
        var s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path));
        if (!Valid(s) || (s.Profiles != null &&
                          (s.Titles == null || s.Titles.Count != s.Profiles.Count || s.Profiles.Count < 5 ||
                           s.SelectedProfile < 0 || s.SelectedProfile >= s.Profiles.Count ||
                           s.Titles.Any(String.IsNullOrWhiteSpace) || !s.Profiles.All(Valid))))
            throw new InvalidDataException();
        return s;
    }
    public string Folder = @"C:\Riot Games\League of Legends", Role = "utility";
    public string[] Picks = { "", "", "" }, Bans = { "", "", "" };
    internal readonly object SessionKey = new object();
    public bool Hover = false, Pick = false, Ban = false, Accept = true, TrayOnly = false;
    public int Swap = 0;
    public bool AcceptFriends, BetaUpdates;
    public int[] Delay = { 0, 0, 0, 0, 0 };
    public static Settings Load(string file)
    {
        try
        {
            return Parse(file);
        }
        catch (Exception error)
        {
            bool missing = error is FileNotFoundException || error is DirectoryNotFoundException;
            if (missing && !File.Exists(file + ".bak"))
                return new Settings();
            Settings restored;
            try
            {
                restored = Parse(file + ".bak");
                restored.Recovery = "Sicherung geladen";
            }
            catch
            {
                restored = new Settings { Accept = false };
                restored.Recovery = "Einstellungen ungültig";
            }
            if (!missing)
                try
                {
                    File.Copy(file, file + ".invalid", true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            restored.PreserveBackup = true;
            return restored;
        }
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file + ".tmp", new JavaScriptSerializer().Serialize(this));
        if (File.Exists(file))
        {
            // After recovery, the invalid primary must not replace the only good backup.
            File.Replace(file + ".tmp", file, PreserveBackup ? null : file + ".bak");
        }
        else
            File.Move(file + ".tmp", file);
        PreserveBackup = false;
    }
}
