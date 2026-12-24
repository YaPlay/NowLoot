using System.Windows.Media.Imaging;
namespace NowLoot;

partial class Panel
{
    // Explicit, offline smoke test. The input folder is never read in normal use.
    async Task TestSamples()
    {
        using var log = File.CreateText("samples.log");
        foreach (var file in Directory.GetFiles("samples", "*.png").Order())
        {
            string name = Path.GetFileNameWithoutExtension(file);
            tab = name.EndsWith("-merchant") ? 2 : name.Split('-')[0] switch { "ritual" => 2, "expedition" => 1, "stash" => 5, _ => 0 };
            if (tab == 0) continue;
            s.Ru = true; pick = new(""); island = clue = ""; remnantLines = [];
            using var image = new System.Drawing.Bitmap(file);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var spots = await Analyse(image, tab, !name.Contains("-en-"));
            if (name == "expedition-ru-real")
            {
                var automatic = await Analyse(image, 2, true);
                if (!expeditionDetected || automatic.Count != 4 || spots.Count != 4 ||
                    !spots.Any(x => x.Reward.Pick is { Name: "Arcanist's Etcher", Count: 2 }))
                    throw new InvalidOperationException("Russian Expedition screenshot regression");
                ShowLabels(new(-20000, -20000, image.Width, image.Height), spots);
                layer!.UpdateLayout();
                var canvas = (System.Windows.Controls.Canvas)layer.Content;
                if (canvas.Children.Count != 4 || canvas.Children.Cast<System.Windows.FrameworkElement>().Zip(spots).Any(pair =>
                    System.Windows.Controls.Canvas.GetLeft(pair.First) * System.Windows.Media.VisualTreeHelper.GetDpi(layer).DpiScaleX < pair.Second.Box.Right))
                    throw new InvalidOperationException("Expedition labels overlap the reward names");
                ClearLabels();
            }
            if (name == "expedition-ru-orbs" && (spots.Count != 6 ||
                !spots.Any(x => x.Reward.Pick is { Name: "Greater Chaos Orb", Count: 3 } && Known(x.Reward) > 0)))
                throw new InvalidOperationException("Missing price for three Greater Chaos Orbs");
            if (name == "expedition-ru-services" && (spots.Count != 10 || spots.Count(x => Known(x.Reward) > 0) != 1))
                throw new InvalidOperationException("Expedition item and service rows");
            if (name == "stash-ru-merchant" && (spots.Count != 7 || spots.Count(x => Known(x.Reward) > 0) < 6))
                throw new InvalidOperationException("Vendor unique items");
            Present(tab, spots);
            log.WriteLine($"{name}  {clock.ElapsedMilliseconds} ms  {spots.Count} rewards");
            foreach (var spot in spots)
                log.WriteLine($"{spot.Box.X},{spot.Box.Y} {spot.Reward.Pick.Name} x{(spot.Reward.CountKnown ? spot.Reward.Pick.Count : (int?)null)} {Known(spot.Reward)} {spot.Reward.Pick.Tribute}");
            Height = 1000; Draw(); UpdateLayout();
            var shot = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            shot.Render(this);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using var output = File.Create(name + "-result.png"); png.Save(output);
        }
    }
}
