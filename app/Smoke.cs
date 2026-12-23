using System.Windows;
namespace NowLoot;

partial class Panel
{
    static int Smoke(Application app)
    {
        var window = new Panel(true);
        window.Show();
        window.Dispatcher.InvokeAsync(async () =>
        {
            int result = 1;
            try
            {
                for (int i = 0; i < 5; i++) { window.tab = i; window.Draw(); window.UpdateLayout(); }
                window.tab = 0;
                if (File.Exists("preview.json"))
                {
                    window.market = Disk.Read<Market>(Path.GetFullPath("preview.json"))!;
                    window.s.League = window.market.League;
                    window.Draw(); window.UpdateLayout();
                    var shot = new System.Windows.Media.Imaging.RenderTargetBitmap(746, 735, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    shot.Render(window);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
                    using var output = File.Create("preview.png"); png.Save(output);
                }
                if (Desktop.Fit(new(-3440, 0, 3440, 1440), new(-1, 1420), 320, 120) != new System.Drawing.Point(-320, 1320)) throw new Exception("fit");
                if (!Desktop.RegisterHotKey(window.hwnd, 19, 0x4003, 'Q')) throw new Exception("hotkey");
                Desktop.UnregisterHotKey(window.hwnd, 19);
                using var bmp = new System.Drawing.Bitmap(800, 130);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Black);
                    using var font = new System.Drawing.Font("Segoe UI", 32);
                    g.DrawString("Божественная сфера", font, System.Drawing.Brushes.White, 10, 0);
                    g.DrawString("Divine Orb", font, System.Drawing.Brushes.White, 10, 62);
                }
                var fp = Desktop.Fingerprint(bmp);
                if (Desktop.Match(fp, new() { { "test", fp } }) != "test") throw new Exception("icon");
                var ru = await Desktop.Recognize(bmp, true);
                var en = await Desktop.Recognize(bmp, false);
                if (!ru.Contains("Божественная сфера") || !en.Contains("Divine Orb")) throw new Exception(ru + "\n" + en);
                File.WriteAllText("smoke.log", "OK tabs, hotkey, geometry, fingerprint\n" + ru + "\n" + en);
                result = 0;
            }
            catch (Exception e) { File.WriteAllText("smoke.log", e.ToString()); }
            app.Shutdown(result);
        });
        return app.Run();
    }
}

