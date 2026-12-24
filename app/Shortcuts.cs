using System.Windows;
using System.Windows.Threading;
namespace NowLoot;

partial class Panel
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string? type, string title);
    readonly DispatcherTimer retryKeys = new() { Interval = TimeSpan.FromMilliseconds(250) };
    bool AllowedForeground()
    {
        var foreground = GetForegroundWindow();
        return foreground != 0 && (foreground == hwnd || foreground == FindWindow(null, "Path of Exile 2"));
    }
    bool EditingShortcut => GetForegroundWindow() == hwnd && tab == 4 &&
        System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox;
    void BindKeys()
    {
        void TryBind()
        {
            if (!AllowedForeground() || EditingShortcut) { ReleaseKeys(); return; }
            RegisterKeys();
        }
        retryKeys.Tick += (_, _) => TryBind();
        Closed += (_, _) => { retryKeys.Stop(); ReleaseKeys(); };
        retryKeys.Start();
        TryBind();
    }
    async Task CheckPrice()
    {
        if (reading) return;
        reading = true;
        try
        {
            ClearLabels(); tip?.Close();
            var game = FindWindow(null, "Path of Exile 2");
            var area = game != 0 && GetForegroundWindow() == game
                ? System.Windows.Forms.Screen.FromHandle(game).Bounds : Desktop.ScreenBounds;
            var pointer = Desktop.Position;
            Opacity = 0;
            await Task.Delay(65);
            using var frame = Desktop.CaptureMonitor(area);
            Opacity = s.Alpha;
            var spots = await Analyse(frame, 2, s.Ru);
            if (spots.Count == 0 && !ritualDetected && !merchantDetected) spots = await Analyse(frame, 5, s.Ru);
            if (spots.Count == 0) { Popup(L("Цена неизвестна", "Unknown price")); return; }
            var focus = spots.OrderBy(x => Math.Abs(x.Box.X + area.X - pointer.X) + Math.Abs(x.Box.Y + area.Y - pointer.Y)).First();
            var r = focus.Reward;
            if (ritualDetected || expeditionDetected || merchantDetected || r.Pick.Tribute != null || spots.Count > 1)
            {
                tab = ritualDetected || spots.Any(x => x.Reward.Pick.Tribute != null) ? 2 : expeditionDetected ? 1 : spots.All(x => !x.Text) ? 5 : 1;
                Present(tab, spots); Draw(); ShowLabels(area, spots); return;
            }
            else { tab = 0; pick = r.Pick; notice = ""; Draw(); }
            var value = r.CountKnown ? Money(Known(r)) : Money(market.Price(r.Pick)) + L(" за шт.", " each");
            Popup((r.Pick.Name == "" ? L("Неизвестный предмет", "Unknown item") : TitleOf(r.Pick.Name)) + " × " + (r.CountKnown ? r.Pick.Count.ToString() : "?"), value + " " + Unit + (r.Pick.Tribute is int t ? " · " + t + L(" дани", " Tribute") : ""));
        }
        catch (Exception ex) { Popup(ex.Message); }
        finally { Opacity = s.Alpha; reading = false; }
    }
}
