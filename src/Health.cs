using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal enum ProfileIssue { None, Duplicate, Folder, Chat, Spells, Champion }

internal static class ProfileCheck
{
    internal static ProfileIssue Inspect(Settings c, string[] inputs, string[] roster)
    {
        var filled = inputs.Select(Finder.Key).Where(k => k.Length > 0).ToArray();
        if (filled.Distinct().Count() != filled.Length) return ProfileIssue.Duplicate;
        if (String.IsNullOrWhiteSpace(c.Folder)) return ProfileIssue.Folder;
        if (c.Chat && String.IsNullOrWhiteSpace(c.Message) ||
            c.EndChat && String.IsNullOrWhiteSpace(c.EndMessage)) return ProfileIssue.Chat;
        if (c.Spell1 > 0 && c.Spell1 == c.Spell2) return ProfileIssue.Spells;
        if (inputs.Any(name => name.Length > 0 && !roster.Contains(name))) return ProfileIssue.Champion;
        return ProfileIssue.None;
    }

    internal static string Message(ProfileIssue issue)
    {
        switch (issue)
        {
            case ProfileIssue.Duplicate: return "Jeder Champion darf nur einmal ausgewählt werden.";
            case ProfileIssue.Folder: return "Bitte einen lokalen League-Ordner wählen.";
            case ProfileIssue.Chat: return "Bitte einen Chattext eintragen.";
            case ProfileIssue.Spells: return "Bitte zwei verschiedene Spells wählen.";
            case ProfileIssue.Champion: return "Champion aus der Liste wählen.";
            default: return "OK";
        }
    }
}

public partial class Window
{
    ProfileIssue InspectEditor(Settings c)
    {
        return ProfileCheck.Inspect(c, Slots().Select(b => b.Text.Trim()).ToArray(), roster);
    }

    bool bundledRoster = true;
    internal string[] HealthValues()
    {
        return new[] {
            T(worker.Connected ? "Verbunden" : "Nicht verbunden"),
            roster.Length + (bundledRoster ? " · " + T("Mitgeliefert") : ""),
            T(ProfileCheck.Message(InspectEditor(Snapshot()))),
            T(initial.Recovery ?? "OK"),
            checking ? T("Prüfung läuft") : checkedAt == "" ? T("Noch nicht geprüft") :
                checkedAt == "offline" ? T("Updateprüfung fehlgeschlagen") : checkedAt + "   v" + remoteVersion,
            worker.LastInterruption ?? "—"
        };
    }

    internal Form HealthDialog()
    {
        var f = new Form { Text = T("Systemdiagnose"), Font = Font, BackColor = Bg,
            ClientSize = new Size(680, 456), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var labels = new[] { "League Client", "Championliste", "Profil im Editor",
            "Einstellungen beim Start", "Updateprüfung", "Letzte Unterbrechung" };
        var values = new Label[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            var row = CardAt(f, 18, 16 + i * 57, 644, 54);
            LabelAt(row, T(labels[i]), 14, 0, 248, 54, Muted, 10);
            values[i] = LabelAt(row, "", 266, 0, 364, 54, Ink, 10, true);
            values[i].Name = "Health" + i;
        }
        var result = LabelAt(f, "", 18, 355, 644, 32, Mint, 10);
        Btn(f, T("Diagnosebericht exportieren"), 18, 394, 406, () => ExportLog(f, result));
        f.CancelButton = Btn(f, "OK", 444, 394, 218, f.Close);
        Action refresh = () => {
            var data = HealthValues();
            for (int i = 0; i < data.Length; i++)
                if (values[i].Text != data[i]) values[i].Text = data[i];
            values[0].ForeColor = worker.Connected ? Mint : Ink;
            values[2].ForeColor = data[2] == "OK" ? Mint : Lilac;
        };
        var pulse = new Timer { Interval = 1500 };
        pulse.Tick += (s, e) => refresh();
        f.Disposed += (s, e) => pulse.Dispose();
        refresh();
        pulse.Start();
        return f;
    }

    void ShowHealth()
    {
        FinishSearch();
        using (var f = HealthDialog()) f.ShowDialog(this);
    }
}
