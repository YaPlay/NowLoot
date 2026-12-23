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
            tab = name.Split('-')[0] switch { "ritual" => 2, "expedition" => 1, "stash" => 5, _ => 0 };
            if (tab == 0) continue;
            s.Ru = true; pick = new(""); island = clue = ""; remnantLines = [];
            using var image = new System.Drawing.Bitmap(file);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var spots = await Analyse(image, tab, !name.Contains("-en-"));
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

