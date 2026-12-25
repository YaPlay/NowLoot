using System.Drawing;

namespace NowLoot;

sealed partial class Vision
{
    static double[] Shape(byte[] colors)
    {
        var gray = Enumerable.Range(0, colors.Length / 3)
            .Select(i => .30 * colors[3 * i] + .57 * colors[3 * i + 1] + .13 * colors[3 * i + 2]).ToArray();
        double mean = gray.Average();
        double norm = Math.Sqrt(gray.Sum(x => (x - mean) * (x - mean)));
        return gray.Select(x => norm > 0 ? (x - mean) / norm : 0).ToArray();
    }

    static readonly Lazy<Dictionary<string, double[]>> DeferredTemplates = new(() =>
        Templates!.Value.ToDictionary(pair => pair.Key, pair => Shape(pair.Value)));

    Cell MatchDeferred(Rectangle slot)
    {
        var scores = new Dictionary<string, double>();
        foreach (double scale in new[] { .94, 1.0, 1.06 })
        {
            int side = (int)Math.Round(slot.Width * scale);
            int offset = (slot.Width - side) / 2;
            var area = new Rectangle(slot.X + offset, slot.Y + offset, side, side);
            if (area.Left < 0 || area.Top < 0 || area.Right > width || area.Bottom > height) continue;
            var shape = Shape(Signature(area));
            foreach (var (name, reference) in DeferredTemplates.Value)
            {
                double score = 0;
                for (int i = 0; i < shape.Length; i++) score += shape[i] * reference[i];
                if (score > scores.GetValueOrDefault(name)) scores[name] = score;
            }
        }
        var ranked = scores.OrderByDescending(x => x.Value).Take(2).ToArray();
        if (ranked.Length != 2) return new(slot, "", 999, 0);
        return new(slot, ranked[0].Key, 1 - ranked[0].Value, ranked[0].Value - ranked[1].Value, Approximate: true);
    }

    public double[] OfferShape(Rectangle box) => Shape(Signature(box));
    public static double ShapeAgreement(double[] a, double[] b)
    {
        double score = 0;
        for (int i = 0; i < a.Length; i++) score += a[i] * b[i];
        return score;
    }

    bool OccupiedCorner(Rectangle slot)
    {
        int copper = 0;
        for (int y = slot.Top; y < slot.Top + slot.Height / 6; y++)
            for (int x = slot.Left; x < slot.Left + slot.Width / 6; x++)
            {
                int p = pixels[y * width + x], red = (p >> 16) & 255, green = (p >> 8) & 255, blue = p & 255;
                if (red > 105 && red > green * 1.35 && green > blue * 1.15) copper++;
            }
        return copper >= 6;
    }
    bool DeferredSlot(Rectangle box)
    {
        // Deferred items retain their desaturated stack digits in the upper left.
        int ink = 0;
        for (int y = box.Top + 3; y < box.Top + box.Height / 4; y++)
            for (int x = box.Left + 3; x < box.Left + box.Width / 4; x++)
                if (White(x, y, 70)) ink++;
        return ink >= Math.Max(5, box.Width * box.Width * .0015);
    }
}
