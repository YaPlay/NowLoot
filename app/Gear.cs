using System.Drawing;
namespace NowLoot;

sealed partial class Vision
{
    public (double X, double Y, double Step)? GoldGrid()
    {
        bool Gold(int i) { int p = pixels[i]; return ((p >> 16) & 255) > 110 && ((p >> 8) & 255) > 68 && (p & 255) < 90; }
        var runs = new List<(int X, int Y, int Size)>();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int start = x;
                while (x < width && Gold(y * width + x)) x++;
                if (x - start is >= 32 and <= 115) runs.Add((start, y, x - start));
            }
        }
        var points = runs.Where(r => r.Y + 24 < height && Enumerable.Range(2, 20).Count(k => Gold((r.Y + k) * width + r.X) || Gold((r.Y + k) * width + r.X + 1)) >= 15).Take(300).ToList();
        foreach (var a in points)
        {
            var col = points.Where(b => Math.Abs(a.X - b.X) < 3 && Math.Abs(a.Size - b.Size) < 4 && b.Y >= a.Y).OrderBy(p => p.Y).ToList();
            if (col.Count < 4) continue;
            var far = col.Last();
            int rows = (int)Math.Round((far.Y - a.Y) / (a.Size * 1.08));
            if (rows is < 3 or > 9) continue;
            var step = (far.Y - a.Y) / (double)rows;
            if (step < a.Size || step > a.Size * 1.18) continue;
            if (points.Count(p => Math.Abs(p.Y - a.Y) <= 2 && Math.Abs(p.X - a.X - step) < 3) == 0) continue;
            if (col.Count(p => Math.Abs((p.Y - a.Y) / step - Math.Round((p.Y - a.Y) / step)) < .05) < 4) continue;
            return (a.X - step * .04, a.Y - step * .04, step);
        }
        return null;
    }
    public byte[] GearPrint(Rectangle box)
    {
        var print = new List<byte>();
        for (int y = 0; y < 12; y++) for (int x = 0; x < 10; x++)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int j = box.Y + y * box.Height / 12; j < box.Y + (y + 1) * box.Height / 12; j++)
                for (int i = box.X + x * box.Width / 10; i < box.X + (x + 1) * box.Width / 10; i++)
                {
                    int p = pixels[j * width + i], a = (int)((uint)p >> 24);
                    int red = (p >> 16) & 255, green = (p >> 8) & 255, blue = p & 255;
                    // The red item background is absent from the catalogue icon.
                    if (red is >= 24 and < 94 && green < 15 && blue < 15 && red > 3 * Math.Max(green, blue))
                    {
                        red = green = 0;
                        blue = 30;
                    }
                    r += red * a; g += green * a; b += blue * a + 30 * (255 - a); n++;
                }
            print.Add((byte)(r / n / 2040)); print.Add((byte)(g / n / 2040)); print.Add((byte)(b / n / 2040));
        }
        return print.ToArray();
    }
    public IEnumerable<Cell> Gear((double X, double Y, double Step) grid, Dictionary<string, byte[]> gear, int rows = 10)
    {
        foreach (var group in gear.GroupBy(t => t.Key.Split('|')[0]))
        {
            var w = group.Key.StartsWith("s") ? 1 : 2;
            int h = int.Parse(group.Key.TrimStart('s'));
            for (int y = 0; y <= rows - h; y++) for (int x = 0; x <= 12 - w; x++)
            {
                var box = new Rectangle((int)Math.Round(grid.X + x * grid.Step), (int)Math.Round(grid.Y + y * grid.Step), (int)Math.Round(w * grid.Step), (int)Math.Round(h * grid.Step));
                if (box.Left < 0 || box.Top < 0 || box.Bottom > height || box.Right > width) continue;
                var input = GearPrint(box);
                if (input.Average(v => (int)v) < 1.5) continue;
                var ranks = group.Select(t =>
                {
                    int diff = 0; for (int i = 0; i < input.Length; i++) diff += Math.Abs(t.Value[i] - input[i]);
                    return (name: t.Key[(group.Key.Length + 1)..], err: diff * 8d / input.Length);
                }).OrderBy(p => p.err).Take(2).ToArray();
                if (ranks.Length == 2 && ranks[0].err < 24) yield return new(box, ranks[0].name, ranks[0].err, ranks[1].err - ranks[0].err, 1);
            }
        }

    }
    static readonly Lazy<Dictionary<string, byte[]>> Equipment = new(() => Logic.Rows("gear.tsv").ToDictionary(row => row[0], row => Convert.FromBase64String(row[1])));
    public List<Cell> ReadEquipment((double X, double Y, double Step) grid, int rows = 10)
    {
        var hits = new List<Cell>();
        foreach (var c in Gear(grid, Equipment.Value, rows).Where(c => (c.Error < 14 && c.Gap > 4 || rows == 10 && c.Error < 18 && c.Gap > 9 && c.Box.Width > grid.Step * 1.1 || rows == 11 && c.Box.Width == c.Box.Height && c.Box.Width < grid.Step * 1.1 && c.Error < 23 && c.Gap > 8 && (c.Name.EndsWith(" Amulet") || c.Name.EndsWith(" Ring")) || c.Box.Width == c.Box.Height && c.Box.Width < grid.Step * 1.1 && c.Error < 20 && c.Gap > 6 && c.Name.EndsWith(" Ring") || c.Error < 6 && c.Gap > 1.5 && c.Gap > c.Error * .38) && !c.Name.StartsWith("INCOMPLETE")).OrderBy(c => c.Error))
        {
            if (!hits.Any(h => Rectangle.Intersect(h.Box, c.Box) is { Width: > 4, Height: > 4 })) hits.Add(c);
        }
        return hits;
    }
    public IEnumerable<Rectangle> UnidentifiedSlots((double X, double Y, double Step) grid, List<Cell> known)
    {
        int side = (int)Math.Floor(grid.Step);
        for (int row = 0; row < 11; row++) for (int column = 0; column < 12; column++)
        {
            var box = new Rectangle((int)(grid.X + column * grid.Step), (int)(grid.Y + row * grid.Step), side, side);
            if (box.Left < 0 || box.Top < 0 || box.Right > width || box.Bottom > height ||
                known.Any(cell => cell.Box.Contains(box.X + side / 2, box.Y + side / 2))) continue;
            int blue = 0;
            for (int y = box.Top + 3; y < box.Bottom - 3; y += 3)
                for (int x = box.Left + 3; x < box.Right - 3; x += 3)
                    if (Blue(y * width + x)) blue++;
            if (blue > side * side / 50) yield return box;
        }
    }
    public List<Cell> ReadAltar((double X, double Y, double Step) grid, Dictionary<(int Row, int Col), (Cell Cell, double[] Shape)>? previous = null)
    {
        var hits = ReadEquipment(grid);
        var side = (int)Math.Round(grid.Step * .94);
        if (side < 25) return hits;
        for (int row = 0; row < 10; row++) for (int col = 0; col < 12; col++)
        {
            var b = new Rectangle((int)Math.Round(grid.X + grid.Step * (col + .03)), (int)Math.Round(grid.Y + grid.Step * (row + .03)), side, side);
            if (b.X < 0 || b.Y < 0 || b.Right > width || b.Bottom > height || hits.Any(h => h.Box.Contains(b.X + side / 2, b.Y + side / 2))) continue;
            int white = 0;
            for (int j = side / 15; j < side / 4; j++) for (int i = side / 15; i < side / 4; i++) if (White(b.X + i, b.Y + j)) white++;
            if (white < side * side * .002)
            {
                if (!DeferredSlot(b) && !OccupiedCorner(b)) continue;
                var dim = MatchDeferred(b);
                var count = Count(b, 70);
                if (count != null && previous != null && previous.TryGetValue((row, col), out var saved) &&
                    ShapeAgreement(OfferShape(b), saved.Shape) > .82)
                {
                    hits.Add(saved.Cell with { Box = b, Amount = count, Approximate = true });
                    continue;
                }
                if (count != null && dim.Error < .37 && dim.Gap > .05 && !dim.Name.Contains('|'))
                    hits.Add(dim with { Amount = count });
                else if (count != null || OccupiedCorner(b)) hits.Add(new(b, "", 999, 0));
                continue;
            }
            var hit = Classify(b, Templates.Value);
            int? n = Count(b) ?? Count(new Rectangle(b.X - 1, b.Y - 1, side + 2, side + 2));
            if (hit.Name.StartsWith("Omen of ") && hit.Error < 26 && hit.Gap > 1.85 ||
               hit.Error < 26 && hit.Gap > 5.8 && (n != null || hit.Name == "Orb of Annulment" || hit.Name.StartsWith("Chaos Orb|") || hit.Name == "Divine Orb" || hit.Name == "Vaal Orb" || hit.Name.StartsWith("Exalted Orb|")))
            {
                var name = hit.Name;
                if (name.Contains('|') && !name.StartsWith("Chaos Orb|") && !name.StartsWith("Exalted Orb|")) continue;
                hits.Add(hit with { Name = name.Split('|')[0], Amount = n, Approximate = name.Contains('|') });
            }
            else if (n != null || DeferredSlot(b)) hits.Add(new(b, "", 999, 0));
        }
        return hits;
    }
}
