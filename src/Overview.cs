using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class ThemeList : ComboBox
{
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 15 || !IsHandleCreated || Width < 30 || Height < 10 || SystemInformation.HighContrast)
            return;
        using (var g = CreateGraphics()) using (var fill = new SolidBrush(BackColor)) using (
            var pen = new Pen(ForeColor, 1.6f))
        {
            int w = SystemInformation.VerticalScrollBarWidth;
            g.FillRectangle(fill, Width - w - 1, 1, w, Height - 2);
            int x = Width - w / 2 - 1, y = Height / 2;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawLines(pen, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
        }
    }
}
public partial class Window
{
    internal string OverviewText()
    {
        var c = worker.Live ? worker.Config : Snapshot();
        Func<bool, string> mark = on => on ? "✓  " : "–  ";
        Func<string[], string> names = a => String.Join("  →  ", a.Where(v => !String.IsNullOrWhiteSpace(v)));
        Func<int, string> spell = n => T(Engine.SpellNames[Math.Max(0, Array.IndexOf(Engine.SpellIds, n))]);
        return String.Join("\r\n\r\n", new[] {
            T("Profil") + "   " + titles[selected] + "   ·   " + T(worker.Live ? "AKTIV" : "PAUSIERT"),
            mark(c.Accept) + "Auto-Accept",
            T("Picks") + "   " + names(c.Picks) + "\r\n" + mark(c.Hover) + T("Hover") + "      " +
                mark(c.Pick) + T("Lock-in"),
            T("Bans") + "   " + names(c.Bans) + "   " +
                (names(c.Bans) == "" ? T("Aus") : T(c.Ban ? "Auto-Ban" : "Ban-Hover")),
            "D   " + spell(c.Spell1) + "       F   " + spell(c.Spell2),
            MessageText(SwapInfo(c))
                .Replace(" · " + T("Eingehende Anfragen"), "\r\n" + T("Eingehende Anfragen")),
            mark(c.Chat) + T("Draft-Chat") + "      " + mark(c.EndChat) + T("Nach dem Spiel")
        });
    }
    void Overview()
    {
        FinishSearch();
        using (var f =
                   new Form { Text = T("Übersicht"), Font = Font, BackColor = Card,
                              ClientSize = new Size(620, 435), StartPosition = FormStartPosition.CenterParent,
                              FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
                              MinimizeBox = false })
        {
            var area = Add(f, new Panel { AutoScroll = true }, 20, 18, 580, 338);
            var text = LabelAt(area, "", 0, 0, 550, 30, Ink, 11);
            text.AutoSize = true;
            text.MaximumSize = new Size(550, 0);
            text.UseMnemonic = false;
            text.Text = OverviewText();
            f.CancelButton = Btn(f, "OK", 418, 371, 180, f.Close);
            f.ShowDialog(this);
        }
    }
}
