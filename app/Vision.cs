using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NowLoot;

record Cell(Rectangle Box, string Name, double Error, double Gap, int? Amount = null, bool Approximate = false);
sealed partial class Vision
{
    readonly int[] pixels;
    readonly int width, height;
    public Vision(Bitmap image)
    {
        width = image.Width; height = image.Height;
        pixels = new int[width * height];
        var data = image.LockBits(new(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
        finally { image.UnlockBits(data); }
    }
    bool Blue(int i)
    {
        int p = pixels[i], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        return r < 55 && g < 55 && b >= 14 && b >= r + 10 && b >= g + 9;
    }
    // An occupied slot has a dark blue inner corner next to two contrasting edges.
    internal IEnumerable<Rectangle> Boxes()
    {
        int limit = Math.Min(110, Math.Min(width, height) / 3);
        var seen = new List<Point>();
        for (int y = 3; y < height - 22; y++) for (int x = 3; x < width - 22; x++)
        {
            int i = y * width + x;
            if (!Blue(i) || Blue(i - 3) || Blue(i - 3 * width) || !Blue(i + 2 * width + 2)) continue;
            int a = 0, b = 0;
            for (int n = 0; n < 12; n++)
            {
                if (Blue(i + n + width) && !Blue(i + n - 3 * width)) a++;
                if (Blue(i + n * width + 1) && !Blue(i + n * width - 3)) b++;
            }
            if (a < 7 || b < 7 || seen.Any(p => Math.Abs(x - p.X) < 7 && Math.Abs(y - p.Y) < 7)) continue;
            seen.Add(new(x, y));
            if (seen.Count > 400) yield break;
            int size = 0, best = 0;
            for (int s = 22; s <= limit && x + s + 3 < width && y + s + 3 < height; s++)
            {
                int score = 0;
                for (int n = 2; n < s - 2; n += 2)
                {
                    int right = i + n * width + s, bottom = i + s * width + n;
                    if (Blue(right - 2) && !Blue(right + 2)) score += 2;
                    if (Blue(bottom - width * 2) && !Blue(bottom + width * 2)) score++;
                    if (Blue(i + n * width + 2) && !Blue(i + n * width - 3)) score++;
                }
                score = score * 100 / s;
                if (score > best) { best = score; size = s; }
            }
            if (best >= 45) yield return new(x, y, size, size);
        }
    }
    // Quantized local colour averages. Exclude stack digits and the lower label area.
    public byte[] Signature(Rectangle box)
    {
        var result = new List<byte>(240);
        const int grid = 12;
        for (int y = 0; y < 8; y++) for (int x = 0; x < grid; x++)
        {
            if (y < 3 && x < 5) continue;
            int red = 0, green = 0, blue = 0, n = 0;
            for (int j = box.Y + y * box.Height / grid; j < box.Y + (y + 1) * box.Height / grid; j++)
                for (int k = box.X + x * box.Width / grid; k < box.X + (x + 1) * box.Width / grid; k++)
                {
                    int p = pixels[j * width + k], alpha = (int)((uint)p >> 24);
                    red += ((p >> 16) & 255) * alpha; green += ((p >> 8) & 255) * alpha; blue += (p & 255) * alpha + 25 * (255 - alpha); n++;
                }
            result.Add((byte)(red / n / 2040)); result.Add((byte)(green / n / 2040)); result.Add((byte)(blue / n / 2040));
        }
        return result.ToArray();
    }
    public static readonly Lazy<Dictionary<string, byte[]>> Templates = new(() => Logic.Rows("icons.tsv").ToDictionary(x => x[0], x => Convert.FromBase64String(x[1])));
    public static readonly Lazy<Dictionary<string, byte[]>> StashTemplates = new(() => Logic.Rows("icons-all.tsv").ToDictionary(x => x[0], x => Convert.FromBase64String(x[1])));
    public Cell Classify(Rectangle rect, Dictionary<string, byte[]> templates)
    {
        var values = new Dictionary<string, double>();
        foreach (double factor in new[] { 1.0, .94, 1.06, .88, 1.12 })
        {
            int side = (int)Math.Round(rect.Width * factor);
            int offset = (rect.Width - side) / 2;
            var area = new Rectangle(rect.X + offset, rect.Y + offset, side, side);
            if (area.Left < 0 || area.Top < 0 || area.Right > width || area.Bottom > height) continue;
            var input = Signature(area);
            foreach (var (name, reference) in templates)
            {
                int diff = 0;
                for (int n = 0; n < input.Length; n++) diff += Math.Abs(reference[n] - input[n]);
                double error = 8.0 * diff / input.Length;
                if (!values.TryGetValue(name, out var old) || old > error) values[name] = error;
            }
        }
        var best = values.OrderBy(x => x.Value).Take(2).ToArray();
        if (best.Length < 2) return new(rect, "", 999, 0);
        return new(rect, best[0].Key, best[0].Value, best[1].Value - best[0].Value);
    }
    public List<Cell> Scan(Dictionary<string, byte[]> templates, bool debug = false)
    {
        var found = new List<Cell>();
        foreach (var rect in Boxes())
        {
            var cell = Classify(rect, templates);
            if (debug || cell.Error <= 28) found.Add(cell);
        }
        if (debug) return found;
        // Resolve shared currency artwork only on a verified three-tier currency grid.
        var groups = found.Where(c => c.Name.Split('|').Length == 3 && c.Name.Contains("Orb") && c.Gap > 5).ToList();
        if (groups.Count > 0)
        {
            var origin = groups.Min(c => c.Box.Left);
            var first = groups.Where(c => Math.Abs(c.Box.Left - origin) < c.Box.Width * .15).ToArray();
            if (first.Select(c => c.Name).Distinct().Count() >= 3)
            {
                var step = first.Average(c => c.Box.Width) * 1.17;
                foreach (var c in groups)
                {
                    var pos = (c.Box.Left - origin) / step;
                    int rank = (int)Math.Round(pos);
                    if (rank is >= 0 and <= 2 && Math.Abs(pos - rank) < .12)
                        found[found.IndexOf(c)] = c with { Name = c.Name.Split('|')[rank] };
                }
            }
        }
        // Adjacent tiers in specialised stash tabs independently corroborate the family.
        var supported = new HashSet<Rectangle>();
        foreach (var c in found.Where(c => c.Error < 21 && c.Box.Width >= 34))
        {
            if (!c.Name.Contains("Essence") && !c.Name.EndsWith("Rune")) continue;
            var family = Regex.Replace(c.Name, "^(Lesser |Greater |Perfect )", "");
            int Rank(string n) => n.StartsWith("Lesser ") ? 0 : n.StartsWith("Greater ") ? 2 : n.StartsWith("Perfect ") ? 3 : 1;
            if (found.Any(o => o != c && o.Error < 21 && o.Name.EndsWith(family) && Rank(o.Name) != Rank(c.Name)
                && Math.Abs(o.Box.Top - c.Box.Top) < c.Box.Width * .12
                && Math.Abs((o.Box.X - c.Box.X) / (double)c.Box.Width - 1.2 * (Rank(o.Name) - Rank(c.Name))) < .29
                && Math.Max(c.Gap, o.Gap) >= 1.45))
                supported.Add(c.Box);
        }
        var result = new List<Cell>();
        foreach (var candidate in found.Where(x => x.Gap >= 1.5 ||
                     x.Name.StartsWith("Diluted Liquid ", StringComparison.Ordinal) && x.Gap >= 1.25 ||
                     supported.Contains(x.Box)).OrderBy(x => x.Error))
        {
            var c = candidate with { Amount = Count(candidate.Box) };
            if (!Reliable(c) && !supported.Contains(c.Box)) continue;
            if (result.Any(r => Math.Abs(r.Box.X - c.Box.X) < r.Box.Width * .5 && Math.Abs(r.Box.Y - c.Box.Y) < r.Box.Height * .5)) continue;
            result.Add(c);
        }
        // Artwork and stack numbers can obscure a slot's top-left corner.
        // Use the top edge of another occupied slot on the same row to retry.
        foreach (var candidate in found.Where(c => c.Box.Width >= 45 && c.Error < 24).OrderBy(c => c.Error))
        {
            if (result.Any(r => r.Box.Contains(candidate.Box.X + candidate.Box.Width / 2, candidate.Box.Y + candidate.Box.Height / 2)))
                continue;
            var neighbour = result.Where(r => r.Name != "" && Math.Abs(r.Box.Y - candidate.Box.Y) <= r.Box.Height * .22 &&
                Math.Abs(r.Box.Width - candidate.Box.Width) <= r.Box.Width * .25)
                .OrderBy(r => Math.Abs(r.Box.Y - candidate.Box.Y)).FirstOrDefault();
            if (neighbour == null) continue;
            Cell? best = null;
            for (int dx = -(int)(neighbour.Box.Width * .3); dx <= 4; dx += 2)
            {
                var box = new Rectangle(candidate.Box.X + dx, neighbour.Box.Y, neighbour.Box.Width, neighbour.Box.Height);
                if (box.Left < 0 || box.Top < 0 || box.Right > width || box.Bottom > height) continue;
                if (result.Any(r => Rectangle.Intersect(r.Box, box) is { Width: > 25, Height: > 25 })) continue;
                var match = Classify(box, templates);
                if (match.Error >= 13 || match.Gap < 3 || match.Name.Contains('|')) continue;
                var amount = Count(box);
                if (amount == null) continue;
                if (best == null || match.Error < best.Error) best = match with { Amount = amount };
            }
            if (best != null) result.Add(best);
        }
        // A row of equally spaced occupied squares identifies the special currency
        // tab's miscellaneous section, even when the artwork is ambiguous.
        var possible = found.Where(c => c.Box.Width >= 45 && c.Error < 28 &&
            Count(c.Box) != null && !result.Any(r => r.Box.Contains(c.Box.X + c.Box.Width / 2, c.Box.Y + c.Box.Height / 2)))
            .OrderBy(c => c.Box.Top).ToList();
        foreach (var cell in possible)
        {
            var peers = possible.Concat(result).Where(other =>
                Math.Abs(other.Box.Top - cell.Box.Top) < cell.Box.Height * .15 &&
                Math.Abs(other.Box.Width - cell.Box.Width) < cell.Box.Width * .15).ToList();
            if (peers.Count < 2 && (cell.Error >= 16 || cell.Box.Width < 50)) continue;
            if (result.Any(r => r.Box.Contains(cell.Box.X + cell.Box.Width / 2, cell.Box.Y + cell.Box.Height / 2))) continue;
            result.Add(cell with { Name = "", Amount = Count(cell.Box) });
        }
        foreach (var cell in found.Where(c => c.Box.Width >= 50 && c.Error < 9 &&
                     c.Name.Contains("Rune", StringComparison.Ordinal) && c.Amount == null).OrderBy(c => c.Error))
        {
            if (result.Any(r => r.Box.Contains(cell.Box.X + cell.Box.Width / 2, cell.Box.Y + cell.Box.Height / 2))) continue;
            if (cell.Gap >= 1.9 && !cell.Name.Contains('|')) result.Add(cell);
            else if (cell.Name.Contains("Rune of", StringComparison.Ordinal)) result.Add(cell with { Name = "" });
        }
        return result;
    }
    public static bool Reliable(Cell cell) => cell.Error < 22 && (cell.Gap >= 3 || cell.Amount != null && cell.Error < 16 && cell.Gap >= 1.5 ||
        cell.Amount != null && cell.Name.StartsWith("Diluted Liquid ", StringComparison.Ordinal) && cell.Error < 11 && cell.Gap >= 1.25) && !cell.Name.Contains('|');
}
