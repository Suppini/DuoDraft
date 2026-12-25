using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Threading;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string, object>;
public partial class Window
{
    readonly System.Windows.Forms.Timer timer =
        new System.Windows.Forms.Timer { Interval = UpdatePolicy.Normal };
    Label updateState, installedVersion, onlineVersion;
    string remoteVersion = "", checkedAt = "";
    internal Func<D> TestManifest;
    Button installButton;
    bool checking, installing, checkingBackground, manualQueued;
    UpdatePolicy schedule = new UpdatePolicy();
    ComboBox channel;
    int feed;
    void OnUpdatePage()
    {
        if (!checking && schedule.CanOpen(DateTime.UtcNow))
            CheckUpdate(true);
    }
    void ChangeChannel()
    {
        if (loading || installing || channel.SelectedIndex < 0)
            return;
        feed++;
        available = null;
        installButton.Visible = false;
        remoteVersion = checkedAt = "";
        AutoSave();
        schedule = new UpdatePolicy();
        RenderUpdates();
        CheckUpdate(false);
    }
    D available;
    void BuildUpdates()
    {
        var bar = CardAt(updatesPage, 0, 0, 720, 172);
        LabelAt(bar, "Updateprüfung", 24, 10, 384, 42, Mint, 14, true);
        updateState = LabelAt(bar, "", 412, 10, 284, 42, Muted, 10);
        updateState.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        installedVersion = LabelAt(bar, "", 24, 52, 425, 34, Ink, 11);
        onlineVersion = LabelAt(bar, "", 24, 86, 425, 34, Ink, 11);
        onlineVersion.Name = "OnlineVersion";
        installedVersion.Name = "InstalledVersion";
        update = Btn(bar, "Jetzt prüfen", 476, 64, 220, () => CheckUpdate(false));
        installButton = Btn(this, "Aktualisieren", 800, height - 55, 170, InstallOffered);
        installButton.Visible = false;
        LabelAt(bar, "Updatekanal", 24, 114, 188, 42, Ink, 10);
        channel = List(bar, 215, 120, 244, new[] { "Stabil", "Beta" }, initial.BetaUpdates ? 1 : 0);
        channel.Name = "UpdateChannel";
        channel.SelectedIndexChanged += (o, e) => ChangeChannel();
        timer.Tick += (o, e) => CheckUpdate(true);
    }
    void StartUpdateChecks()
    {
        timer.Start();
        CheckUpdate(true);
    }
    internal void Offer(D m)
    {
        var v = new Version(m.S("version"));
        if (v > new Version(Updates.Current) &&
            !System.Text.RegularExpressions.Regex.IsMatch(m.S("sha256"), @"\A[a-fA-F0-9]{64}\z"))
            throw new IOException();
        available = v > new Version(Updates.Current) ? m : null;
        bool newer = available != null;
        remoteVersion = v.ToString();
        checkedAt = DateTime.Now.ToString("HH:mm:ss");
        RenderUpdates();
        updateState.ForeColor = newer ? Mint : Muted;

        installButton.Visible = newer;
        installButton.BackColor = Mint;
        installButton.ForeColor = Contrast(Mint);
    }
    void CheckUpdate(bool automatic)
    {
        if (installing || testing && TestManifest == null)
            return;
        if (checking)
        {
            if (!automatic && checkingBackground)
                manualQueued = true;
            return;
        }
        if (automatic && DraftBusy(worker.Phase))
        {
            timer.Interval = UpdatePolicy.Deferred;
            return;
        }
        bool beta = channel.SelectedIndex == 1;
        int ticket = feed;
        bool resolveHead = !automatic;
        checkingBackground = automatic;
        var testSource = TestManifest;
        diagnostics.Add("update check automatic=" + automatic);
        checking = true;
        RenderUpdates();
        new Thread(
            () =>
            {
                D m = null;
                try
                {
                    m = testSource != null ? testSource() : Updates.Latest(resolveHead);
                }
                catch (Exception ex)
                {
                    diagnostics.Error("manifest", ex);
                }
                Ui(() =>
                   {
                       checking = false;
                       update.Text = T("Jetzt prüfen");
                       if (ticket != feed)
                       {
                           manualQueued = false;
                           CheckUpdate(false);
                           return;
                       }
                       bool success = false;
                       try
                       {
                           m = UpdatePolicy.Choose(m, beta);
                           // A cached branch response must not supersede a newer revision we just verified.
                           if (m.S("revision") == "" &&
                               (new Version(m.S("version")) < new Version(Updates.Current) ||
                                available != null && available.S("revision") != "" &&
                                    new Version(m.S("version")) <= new Version(available.S("version"))))
                           {
                               RenderUpdates();
                               diagnostics.Add("stale branch response ignored");
                           }
                           else
                               Offer(m);
                           success = true;
                           diagnostics.Add("update available=" + (available != null));
                       }
                       catch
                       {
                           remoteVersion = "";
                           checkedAt = "offline";
                           RenderUpdates();
                           if (!automatic)
                               Log("Updateprüfung fehlgeschlagen · bitte später erneut versuchen.");
                       }
                       timer.Stop();
                       timer.Interval = schedule.Finish(success, DateTime.UtcNow);
                       timer.Start();
                       if (manualQueued)
                       {
                           manualQueued = false;
                           CheckUpdate(false);
                       }
                   });
            }) { IsBackground = true }
            .Start();
    }
    internal static bool DraftBusy(string p)
    {
        return p == "ChampSelect" || p == "ReadyCheck";
    }
    void InstallOffered()
    {
        if (checking || installing || available == null)
            return;
        if (DraftBusy(worker.Phase))
        {
            Log("Installation nach Matchannahme und Draft möglich.");
            return;
        }
        FinishSearch();
        var m = available;
        installing = true;
        channel.Enabled = false;
        start.Enabled = false;
        installButton.Text = T("Lädt …");
        new Thread(() =>
                   {
                       byte[] data = null;
                       try
                       {
                           data = Updates.Download(m);
                       }
                       catch (Exception ex)
                       {
                           diagnostics.Error("download", ex);
                       }
                       Ui(() =>
                          {
                              try
                              {
                                  if (DraftBusy(worker.Phase))
                                  {
                                      Log("Draft begonnen · Installation verschoben.");
                                      return;
                                  }
                                  if (data == null || !Updates.Valid(data, m.S("sha256")))
                                  {
                                      Log("Download oder Prüfsumme fehlerhaft · erneut prüfen.");
                                      return;
                                  }
                                  FinishSearch();
                                  Persist(Snapshot());
                                  File.Copy(file, file + ".before-update", true);
                                  Pause();
                                  Updates.Cleanup();
                                  Updates.Install(data, m.S("sha256"));
                                  Close();
                              }
                              catch (Exception ex)
                              {
                                  diagnostics.Error("install", ex);
                                  Log("Update fehlgeschlagen · Schreibrechte und Verbindung prüfen.");
                              }
                              finally
                              {
                                  if (!IsDisposed)
                                  {
                                      installing = false;
                                      channel.Enabled = true;
                                      start.Enabled = true;
                                      installButton.Text = T("Aktualisieren");
                                  }
                              }
                          });
                   }) { IsBackground = true }
            .Start();
    }
}
