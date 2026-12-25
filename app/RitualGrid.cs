using System.Drawing;

namespace NowLoot;

sealed partial class Vision
{
    // Fit the 12-column altar using the favours heading and the tribute balance.
    // The balance is not the price of a reward.
    public static (double X, double Y, double Step)? Altar(Desktop.Line[] lines, double scale)
    {
        var heading = lines.FirstOrDefault(l => Regex.IsMatch(l.Text, @"(?i)^\s*(favou?rs|подношения|милости|дары|награды|благосклонность)\W*$"));
        if (heading == null) return null;
        var center = heading.Box.X + heading.Box.Width / 2d;
        var balance = lines.FirstOrDefault(l => l.Box.Top > heading.Box.Bottom && l.Box.Top - heading.Box.Bottom < heading.Box.Height * 7 &&
            Math.Abs(l.Box.X + l.Box.Width / 2 - center) < heading.Box.Width && Regex.IsMatch(l.Text, @"(?i)tribute|дани|дань"));
        if (balance == null) return null;
        var y = (heading.Box.Y + heading.Box.Height / 2d) / scale;
        var step = ((balance.Box.Y + balance.Box.Height / 2d) / scale - y) / 1.45;
        return step is >= 18 and < 120 ? (center / scale - 6 * step, y + 2.22 * step, step) : null;
    }
    public static (double X, double Y, double Step)? AltarFromBalance(Desktop.Line[] lines, double scale)
    {
        var balance = lines.FirstOrDefault(line =>
            Regex.IsMatch(line.Text, @"(?i)^\W*\d[\d\s,.]*(?:дани|tribute)\W*$") &&
            line.Box.Height / scale >= 17 && line.Box.Width > line.Box.Height * 3);
        if (balance == null) return null;
        double step = balance.Box.Height / scale * 1.65;
        double center = (balance.Box.Left + balance.Box.Width * .4) / scale;
        double top = (balance.Box.Top + balance.Box.Height / 2d) / scale + step * .68;
        return step is >= 26 and <= 100 ? (center - 6 * step, top, step) : null;
    }
    public List<Cell> AltarCells((double X, double Y, double Step) grid)
    {
        var cells = new List<Cell>();
        int s = (int)Math.Round(grid.Step);
        var used = new bool[12, 10];
        for (int y = 0; y < 10; y++) for (int x = 0; x < 12; x++)
        {
            int left = (int)Math.Round(grid.X + x * grid.Step), top = (int)Math.Round(grid.Y + y * grid.Step);
            if (left < 0 || top < 0 || left + s >= width || top + s >= height) continue;
            var rect = new Rectangle(left, top, s, s);
            int ink = 0, blue = 0;
            for (int v = 3; v < s - 3; v++) for (int h = 3; h < s - 3; h++)
            {
                var i = (top + v) * width + left + h;
                if (Blue(i)) blue++;
                var p = pixels[i];
                if (((p >> 16) & 255) > 55 || ((p >> 8) & 255) > 55) ink++;
            }
            if (blue + ink < (s - 6) * (s - 6) * .28 || ink < 6) continue;
            used[x, y] = true;
            var candidate = Classify(rect, Templates.Value);
            if (Reliable(candidate) && candidate.Error < 15 && candidate.Gap > 5)
            {
                cells.Add(candidate with { Amount = Count(rect) });
                continue;
            }
            // Indicate unidentified equipment only once per connected group.
            if (x > 0 && used[x - 1, y] || y > 0 && used[x, y - 1]) continue;
            cells.Add(new(rect, "", 999, 0));
        }
        return cells;
    }
}
