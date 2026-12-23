using System.Windows;
using System.Windows.Threading;
namespace NowLoot;

partial class Panel
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string? type, string title);
    bool priceBound, panelBound, activeContext;
    readonly DispatcherTimer retryKeys = new() { Interval = TimeSpan.FromMilliseconds(250) };
    void BindKeys()
    {
        void TryBind()
        {
            var foreground = GetForegroundWindow();
            bool allowed = foreground != 0 && (foreground == hwnd || foreground == FindWindow(null, "Path of Exile 2"));
            if (!allowed)
            {
                if (priceBound) Desktop.UnregisterHotKey(hwnd, 2);
                if (panelBound) Desktop.UnregisterHotKey(hwnd, 3);
                priceBound = panelBound = activeContext = false;
                return;
            }
            var old = (priceBound, panelBound);
            bool entering = !activeContext;
            activeContext = true;
            if (!priceBound) priceBound = Desktop.RegisterHotKey(hwnd, 2, 0x4002, 'S');
            if (!panelBound) panelBound = Desktop.RegisterHotKey(hwnd, 3, 0x4002, 'F');

            if ((entering && (!priceBound || !panelBound)) || (!entering && old != (priceBound, panelBound))) Draw();
        }
        retryKeys.Tick += (_, _) => TryBind();
        Closed += (_, _) => retryKeys.Stop();
        retryKeys.Start(); TryBind();
    }
    async Task CheckPrice()
    {
        if (reading) return;
        reading = true;
        try
        {
            ClearLabels(); tip?.Close();
            var area = Desktop.ScreenBounds;
            var pointer = Desktop.Position;
            Opacity = 0;
            await Task.Delay(65);
            using var frame = Desktop.CaptureMonitor(area);
            Opacity = s.Alpha;
            var spots = await Analyse(frame, 2, s.Ru);
            if (spots.Count == 0) spots = await Analyse(frame, 5, s.Ru);
            if (spots.Count == 0) { Popup(L("Цена неизвестна", "Unknown price")); return; }
            var focus = spots.OrderBy(x => Math.Abs(x.Box.X + area.X - pointer.X) + Math.Abs(x.Box.Y + area.Y - pointer.Y)).First();
            var r = focus.Reward;
            if (ritualDetected || r.Pick.Tribute != null || spots.Count > 1)
            {
                tab = ritualDetected || spots.Any(x => x.Reward.Pick.Tribute != null) ? 2 : spots.All(x => !x.Text) ? 5 : 1;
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




