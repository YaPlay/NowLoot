using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Bitmap = System.Drawing.Bitmap;
using RectI = System.Drawing.Rectangle;

namespace NowLoot;

record Spot(Reward Reward, RectI Box, bool Text);
partial class Panel
{
    Window? layer;
    int generation;
    string[] remnantLines = [];
    void ClearLabels() { layer?.Close(); layer = null; }
    string TitleOf(string name) => Logic.Display(name, s.Ru);
    string Brief(decimal? value) => value switch { null => "?", >= 10000 => Math.Round(value.Value / 1000, 1) + "k", >= 100 => Math.Round(value.Value).ToString(), >= .01m => value.Value.ToString("0.##"), _ => N(value) };
    async Task Scan(int target)
    {
        if (reading) return;
        reading = true;
        var id = ++generation;
        var bounds = Desktop.ScreenBounds;
        try
        {
            ClearLabels(); tip?.Close(); inputOpen = false; correcting = null;
            if (market.Items.Count == 0) { tab = target; notice = L("Дождитесь загрузки цен и нажмите вкладку снова.", "Wait for prices and press the tab again."); Draw(); return; }
            Opacity = 0;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Task.Delay(60);
            using var frame = Desktop.CaptureMonitor(bounds);
            Opacity = s.Alpha; if (id != generation) return; tab = target;
            offers[target].Clear(); clue = island = ""; remnantLines = [];
            notice = L("Распознаю награды…", "Reading rewards…"); Draw();
            var spots = await Analyse(frame, target, s.Ru);
            if (generation != id || tab != target) return;
            Present(target, spots);
            Draw();
            if (spots.Count != 0) ShowLabels(bounds, spots);
            else if (target != 2 && (!IsVisible || WindowState == WindowState.Minimized)) Popup(notice);
        }
        catch (Exception e) { notice = e.Message; Draw(); if (target != 2) Popup(e.Message); }
        finally { Opacity = s.Alpha; reading = false; }
    }
    bool ritualDetected, expeditionDetected, merchantDetected;
    Dictionary<(int Row, int Col), (Cell Cell, double[] Shape)> observedRitualOffers = [];
    List<Spot> ReadRitual(Vision vision, (double X, double Y, double Step) grid)
    {
        var cells = vision.ReadAltar(grid, observedRitualOffers);
        var observed = new Dictionary<(int, int), (Cell, double[])>();
        var spots = new List<Spot>();
        foreach (var cell in cells)
        {
            var item = market.Find(cell.Name);
            if (!cell.Approximate && item != null && cell.Box.Width < grid.Step && cell.Box.Height < grid.Step)
            {
                int row = (int)Math.Round((cell.Box.Y - grid.Y) / grid.Step);
                int column = (int)Math.Round((cell.Box.X - grid.X) / grid.Step);
                observed[(row, column)] = (cell, vision.OfferShape(cell.Box));
            }
            spots.Add(new(new(new(item?.Text ?? cell.Name, cell.Amount ?? 1), Icon: true,
                CountKnown: cell.Amount != null, Approximate: cell.Approximate), cell.Box, false));
        }
        if (observed.Count > 0) observedRitualOffers = observed;
        return spots;
    }
    async Task<List<Spot>> Analyse(Bitmap frame, int target, bool ru)
    {
        var spots = new List<Spot>();
        ritualDetected = merchantDetected = false; expeditionDetected = target == 1;
        if (target == 1 || target == 2)
        {
            double factor = Math.Min(frame.Width < 750 ? 3 : frame.Width < 1500 ? 1.5 : 1, (double)Windows.Media.Ocr.OcrEngine.MaxImageDimension / Math.Max(frame.Width, frame.Height));
            using var scaled = factor == 1 ? null : new Bitmap(frame, (int)(frame.Width * factor), (int)(frame.Height * factor));
            var lines = await Desktop.Lines(scaled ?? frame, ru);
            var primary = string.Join("\n", lines.Select(l => l.Text)); if (Vision.Altar(lines, factor) == null && Logic.Island(primary) == null && !Logic.ReadLines(primary, market, Local).Any())
            {
                try
                {
                    var other = await Desktop.Lines(scaled ?? frame, !ru);
                    if (Logic.Island(string.Join("\n", other.Select(l => l.Text))) != null || Vision.Altar(other, factor) != null || Logic.ReadLines(string.Join("\n", other.Select(l => l.Text)), market, Local).Any())
                        lines = other;
                }
                catch (Exception error) when (error.Message.StartsWith("Windows OCR")) { }
            }
            var text = string.Join("\n", lines.Select(l => l.Text));
            expeditionDetected |= !ritualDetected && Regex.IsMatch(text, @"(?i)рунотворческ|rune\s*shape\s+combin|runesha[p]?e|(?:расплав|rune|flux|etcher|резец)[^\n]*\(\s*\d+\s*\)");
            if (target == 2)
            {
                var altar = Vision.Altar(lines, factor);
                var partial = altar == null ? Vision.AltarFromBalance(lines, factor) : null;
                var ritual = await Task.Run(() =>
                {
                    var vision = new Vision(frame);
                    var grid = altar is { } estimate ? vision.FitAltar(estimate) :
                        (partial is { } seed ? vision.FitAltar(seed, requireVisibleSeams: true) : null) ?? vision.GoldGrid();
                    return grid is { } layout ? ReadRitual(vision, layout) : null;
                });
                if (altar != null || ritual is { Count: > 0 })
                {
                    ritualDetected = true;
                    return ritual ?? [];
                }
            }
            var recipes = RecipeRows(lines, factor);
            if (recipes.Count > 0)
            {
                expeditionDetected = true;
                return recipes;
            }
            var merchant = lines.FirstOrDefault(line => Regex.IsMatch(line.Text, @"(?i)[кх]упить.{0,5}продать|buys*/s*sell"));
            if (merchant != null)
            {
                merchantDetected = true;
                return await Task.Run(() => MerchantRows(new Vision(frame), merchant, factor));
            }
            if (target == 2 && Logic.RitualTooltip(text) is Pick tooltip)
            {
                var priceLine = lines.LastOrDefault(l => Logic.Tribute(l.Text) == tooltip.Tribute);
                if (priceLine != null)
                {
                    var b = priceLine.Box;
                    spots.Add(new(new(tooltip), new((int)(b.X / factor), (int)(b.Y / factor), (int)(b.Width / factor), (int)(b.Height / factor)), true));
                    return spots;
                }
            }
            if (target == 1)
            {
                remnantLines = Logic.Remnants(text);
                island = Logic.Island(text, ru) ?? "";
                if (island != "") return spots;
            }
            foreach (var (p, i) in Logic.ReadLines(text, market, Local).Take(90))
            {
                if (i >= lines.Length) continue;
                var box = lines[i].Box;
                spots.Add(new(new(p), new((int)(box.X / factor), (int)(box.Y / factor), (int)(box.Width / factor), (int)(box.Height / factor)), true));
            }
            if (spots.Count > 0 || (target == 1 && remnantLines.Length > 0)) return spots;
        }
        var cells = await Task.Run(() => new Vision(frame).Scan(Vision.StashTemplates.Value));
        foreach (var cell in cells.Take(140))
        {
            var r = new Reward(new(cell.Name, cell.Amount ?? 1), Icon: true, CountKnown: cell.Amount != null);
            spots.Add(new(r, cell.Box, false));
        }
        return spots;
    }
    void Present(int target, List<Spot> spots)
    {
        offers[target] = spots.Select(x => x.Reward).ToList();
        if (spots.Count > 0) pick = spots[0].Reward.Pick;
        else if (island.StartsWith("Olroth") || island.StartsWith("Олрот")) pick = new("Olroth's Resolve");
        else pick = new("");
        notice = spots.Count > 0 && spots.All(x => x.Reward.Pick.Name == "") ? L("По силуэту цена неизвестна. Наведите на вещь и нажмите ", "Unknown equipment. Hover and press ") + ShortcutLabel(2) : spots.Count > 0 ? L("Проверьте совпадения. «?» означает, что количество или цена неизвестны.", "Check matches. A ? indicates missing quantity or price.") :
            island != "" ? L("Введите возможную награду и её шанс.", "Enter a possible drop and its probability.") :
            L("Цена неизвестна. Наведите на предмет и нажмите ", "Unknown price. Hover over an item and press ") + ShortcutLabel(2);
    }
    decimal? Known(Reward r) => r.CountKnown ? market.Expected(r) : null;
    void ShowLabels(RectI bounds, List<Spot> spots)
    {
        ClearLabels();
        var canvas = new Canvas { IsHitTestVisible = false };
        var win = layer = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            ResizeMode = ResizeMode.NoResize,
            Width = 1,
            Height = 1,
            Background = Brushes.Transparent,
            Content = canvas,
            ShowActivated = false,
            Topmost = true,
            ShowInTaskbar = false,
            IsHitTestVisible = false
        };
        win.SourceInitialized += (_, _) => Desktop.PassThrough(new WindowInteropHelper(win).Handle);
        win.Show();
        var handle = new WindowInteropHelper(win).Handle;
        Desktop.SetWindowPos(handle, -1, bounds.X, bounds.Y, bounds.Width, bounds.Height, 16);
        var scale = VisualTreeHelper.GetDpi(win).DpiScaleX;
        bool ratio = tab == 2 && perThousand; var best = spots.Max(x => Logic.Score(market, x.Reward, ratio));
        string unit = Unit switch { "Exalted" => "ex", "Divine" => "div", "Chaos" => "c", _ => "vaal" };
        void Label(string value, double x, double y, bool highlighted, double size, RectI? avoid = null, double? maxWidth = null)
        {
            var tag = new Border
            {
                Background = B(highlighted ? Gold : "#EE10151C"),
                BorderBrush = B(highlighted ? "#FFF0AF" : "#A8716249"),
                BorderThickness = new(1),
                CornerRadius = new(4),
                Padding = new(4, 1, 4, 1),
                Child = new TextBlock { Text = value, FontSize = size / scale, FontWeight = FontWeights.Bold, Foreground = B(highlighted ? Dark : Light) }
            };
            if (maxWidth is double width)
            {
                tag.MaxWidth = width / scale;
                var content = tag.Child;
                tag.Child = null;
                tag.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = content };
            }
            tag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (avoid is RectI title)
            {
                var tagWidth = tag.DesiredSize.Width * scale;
                x = title.Right + 8;
                if (x + tagWidth > bounds.Width) x = title.Left - tagWidth - 8;
                if (x < 0) { x = title.Left; y = title.Bottom + 2; }
            }
            Canvas.SetLeft(tag, Math.Clamp(x / scale, 0, Math.Max(0, bounds.Width / scale - tag.DesiredSize.Width)));
            Canvas.SetTop(tag, Math.Clamp(y / scale, 0, Math.Max(0, bounds.Height / scale - tag.DesiredSize.Height)));
            canvas.Children.Add(tag);
        }
        foreach (var spot in spots)
        {
            var b = spot.Box;
            var price = Logic.Score(market, spot.Reward, ratio);
            var value = price / market.Rate(Unit);
            string txt = value == null ? L("Нет данных", "No data") : Brief(value) + " " + unit;
            if (spot.Reward.Approximate) txt = "≈" + txt;
            if (spot.Text) Label(txt, b.Right + 8, b.Y - 2, price != null && price == best, Math.Clamp(b.Height, 12, 20), b);
            else if (!spot.Text) Label(txt, b.X, b.Bottom - Math.Clamp(b.Height * .32, 16, 24), price != null && price == best, Math.Clamp(b.Width * .18, 10, 13), maxWidth: b.Width);
        }
        var known = spots.Where(x => Logic.Score(market, x.Reward, ratio) != null).ToList(); if (ratio) unit += "/1k";
        var summary = tab == 5 ? L("Тайник · частичная сумма ", "Stash · partial total ") + Money(known.Count > 0 ? known.Sum(x => Known(x.Reward)) : null) :
            L("Лучшая награда ", "Best reward ") + Money(best);
        if (!ritualDetected && !merchantDetected && tab != 1) Label($"NowLoot   ·   {summary} {Unit}    {known.Count}/{spots.Count}    ·    {Stamp}", 24, 18, false, 16);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(9) };
        timer.Tick += (_, _) => { timer.Stop(); if (layer == win) ClearLabels(); }; timer.Start();
    }
}
