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
            if (name == "expedition-ru-six" && (spots.Count != 6 ||
                spots.Count(x => x.Reward.Pick.Count == 6 && x.Reward.CountKnown) != 3 ||
                spots.Count(x => Known(x.Reward) > 0) < 5))
                throw new InvalidOperationException("Six Expedition rows, including three stacks of six");
            if (name == "expedition-ru-services" && (spots.Count != 10 || spots.Count(x => Known(x.Reward) > 0) != 1))
                throw new InvalidOperationException("Expedition item and service rows");
            if (name == "stash-ru-merchant" && (spots.Count != 7 || spots.Count(x => Known(x.Reward) > 0) < 6))
                throw new InvalidOperationException("Vendor unique items");
            if (name is "ritual-ru-bright" or "ritual-ru-deferred")
            {
                if (!ritualDetected || spots.Count(x => Known(x.Reward) > 0) < 13 ||
                    !spots.Any(x => x.Reward.Pick.Name == "Divine Orb" && x.Reward.Pick.Count == 1))
                    throw new InvalidOperationException("Russian Ritual prices and deferred currency");
                if (name == "ritual-ru-deferred")
                {
                    observedRitualOffers.Clear();
                    var cold = await Analyse(image, 2, true);
                    if (!ritualDetected || !cold.Any(x => x.Reward.Pick.Name == "Divine Orb" && Known(x.Reward) > 0))
                        throw new InvalidOperationException("Deferred Divine Orb without an earlier scan");
                }
            }
            if (name == "ritual-ru-unique" &&
                (!ritualDetected || !spots.Any(x => x.Reward.Pick is { Name: "Exalted Orb", Count: 4 }) ||
                 !spots.Any(x => x.Reward.Pick.Name.StartsWith("Daevata's Wind")) ||
                 !spots.Any(x => x.Reward.Pick.Name.StartsWith("Soul Mantle"))))
                throw new InvalidOperationException("Cropped altar equipment and currency");
            if (name.StartsWith("stash-ru-new-"))
            {
                var fromHotkey = await Analyse(image, 2, true);
                if (ritualDetected || merchantDetected)
                    throw new InvalidOperationException($"Stash was treated as another panel: {name}");
                if (fromHotkey.Count != spots.Count)
                    throw new InvalidOperationException($"Hotkey and stash scans differ: {name}");
                var expected = name switch
                {
                    "stash-ru-new-45bfe6cc" => ("Breach Splinter", 12),
                    "stash-ru-new-87e6f1c8" => ("Verisium", 7068),
                    "stash-ru-new-cab2e4d3" => ("Preserved Jawbone", 4),
                    "stash-ru-new-d2dd3856" => ("Diluted Liquid Ire", 2),
                    _ => ("", 0)
                };
                if (expected.Item1 != "" && !spots.Any(x =>
                        x.Reward.Pick.Name == expected.Item1 &&
                        x.Reward.Pick.Count == expected.Item2 &&
                        Known(x.Reward) > 0))
                    throw new InvalidOperationException($"Missing priced item: {name} · {expected.Item1}");
                if (name == "stash-ru-new-645171e1" &&
                    (spots.Count != 12 ||
                     !spots.Any(x => x.Reward.Pick is { Name: "Omen of Sinistral Exaltation", Count: 27 }) ||
                     !spots.Any(x => x.Reward.Pick.Name == "Omen of Gambling") ||
                     !spots.Any(x => x.Reward.Pick.Name == "Omen of the Blessed")))
                    throw new InvalidOperationException("Ritual stash slots with obscured corners");
                log.WriteLine($"  hotkey={fromHotkey.Count}, normal={spots.Count}");
            }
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
