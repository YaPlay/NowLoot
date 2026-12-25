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
            Opacity = 0;
            await Task.Delay(65);
            using var frame = Desktop.CaptureMonitor(area);
            Opacity = s.Alpha;
            var spots = await Analyse(frame, 2, s.Ru);
            if (spots.Count == 0 && !ritualDetected && !merchantDetected) spots = await Analyse(frame, 5, s.Ru);
            if (Environment.GetEnvironmentVariable("NOWLOOT_SCAN_DIAGNOSTICS") is { Length: > 0 } diagnostics)
            {
                try
                {
                    File.AppendAllText(diagnostics, $"{DateTimeOffset.Now:O} ritual={ritualDetected} spots={spots.Count} priced={spots.Count(x => Known(x.Reward) != null && market.Rate(Unit) != null)}{Environment.NewLine}");
                    if (ritualDetected)
                    {
                        foreach (var spot in spots.Where(x => Known(x.Reward) == null || market.Rate(Unit) == null))
                        {
                            var reward = spot.Reward;
                            var reason = reward.Pick.Name == "" ? "unrecognized" :
                                market.Find(reward.Pick.Name) == null ? "not_in_catalog" :
                                !reward.CountKnown ? "unknown_quantity" :
                                market.Price(reward.Pick) == null ? "no_quote" :
                                market.Rate(Unit) == null ? "no_conversion_rate" : "other";
                            File.AppendAllText(diagnostics, $"  x={spot.Box.X} y={spot.Box.Y} reason={reason}{Environment.NewLine}");
                        }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (spots.Count == 0) { notice = L("Цена неизвестна", "Unknown price"); Draw(); return; }
            tab = ritualDetected || spots.Any(x => x.Reward.Pick.Tribute != null) ? 2 : expeditionDetected ? 1 : spots.All(x => !x.Text) ? 5 : 1;
            s.Units[tab] = s.Units[0];
            Present(tab, spots);
            ShowLabels(area, spots);
            tab = 0;
            Draw();
        }
        catch (Exception ex) { notice = ex.Message; Draw(); }
        finally { Opacity = s.Alpha; reading = false; }
    }
}
