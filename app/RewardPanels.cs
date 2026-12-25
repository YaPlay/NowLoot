using System.Drawing;

namespace NowLoot;

partial class Panel
{
    static bool RecipeEffect(string text) => Regex.IsMatch(text,
        @"(?i)^\s*(?:уровень\s+умения|умения|умение|поддержка|skill\s+level|skill|support)\s*(?:\d+\s*)?:|вер[ив]зи[ея]|verisium\s+pile|питание\s+вер");

    List<Spot> RecipeRows(Desktop.Line[] lines, double scale)
    {
        var known = new Dictionary<int, Pick>();
        var raw = string.Join("\n", lines.Select(line => line.Text.TrimEnd(' ', ',', '.', ';')));
        foreach (var (reward, index) in Logic.ReadLines(raw, market, Local)) known[index] = reward;
        var effects = Enumerable.Range(0, lines.Length).Where(i => RecipeEffect(lines[i].Text)).ToList();
        var anchors = effects.Concat(known.Keys).Distinct().ToList();
        if (anchors.Count < 2) return [];
        // Reward names share a right edge. The separate hover tooltip does not.
        var anchor = anchors.OrderByDescending(i => anchors.Count(j =>
            Math.Abs(lines[j].Box.Right - lines[i].Box.Right) < 28 * scale)).First();
        int edge = lines[anchor].Box.Right;
        if (anchors.Count(i => Math.Abs(lines[i].Box.Right - edge) < 28 * scale) < 2) return [];
        var partial = Enumerable.Range(0, lines.Length).Where(i => !known.ContainsKey(i) &&
            known.Values.Any(p => {
                return new[] { Logic.Display(p.Name, true), Logic.Display(p.Name, false) }.Any(title =>
                    title.Length > 4 && lines[i].Text.StartsWith(title + " ", StringComparison.OrdinalIgnoreCase));
            }));
        var unknownRows = Enumerable.Range(0, lines.Length).Where(i =>
            Regex.IsMatch(lines[i].Text, @"^.{3,}\(\s*\d{1,5}\s*\)\s*$"));
        var picks = effects.Where(i => Math.Abs(lines[i].Box.Right - edge) < 28 * scale)
            .Concat(known.Keys).Concat(partial).Concat(unknownRows)
            .Where(i => lines[i].Box.Left < edge && Math.Abs(lines[i].Box.Right - edge) < 100 * scale)
            .Distinct().OrderBy(i => lines[i].Box.Top);
        return picks.Select(i =>
        {
            var b = lines[i].Box;
            var p = known.GetValueOrDefault(i) ?? new Pick(lines[i].Text.Trim());
            return new Spot(new Reward(p, CountKnown: known.ContainsKey(i) || RecipeEffect(lines[i].Text)), new Rectangle((int)(b.X / scale), (int)(b.Y / scale),
                (int)(b.Width / scale), (int)(b.Height / scale)), true);
        }).ToList();
    }

    List<Spot> MerchantRows(Vision vision, Desktop.Line header, double scale)
    {
        var center = (header.Box.Left + header.Box.Width / 2d) / scale;
        var baseline = header.Box.Bottom / scale;
        var boxes = vision.Boxes().Where(b => b.Top > baseline && b.Top < baseline + 500 &&
            b.X < center && b.X > center - 750).ToList();
        List<Cell> best = [];
        (double X, double Y, double Step) bestGrid = default;
        foreach (var a in boxes.Where(b => b.Width >= 32 && b.Top < baseline + 190))
        {
            foreach (var b in boxes.Where(b => Math.Abs(a.Left - b.Left) < 5 && b.Top > a.Top))
            {
                var step = (b.Top - a.Top) / Math.Max(1, Math.Round((b.Top - a.Top) / (a.Width * 1.07)));
                if (step < 34 || step > 100 || Math.Abs(a.Left + 6 * step - center) > 35) continue;
                double top = a.Top;
                while (top - step >= baseline + step * .55) top -= step;
                var match = vision.ReadEquipment((a.Left - 1, top - 1, step), 11);
                if (match.Count > best.Count) { best = match; bestGrid = (a.Left - 1, top - 1, step); }
                if (best.Count >= 7) break;
            }
            if (best.Count >= 7) break;
        }
        var spots = best.Select(c => new Spot(new Reward(new Pick(c.Name), Icon: true), c.Box, false)).ToList();
        if (best.Count >= 2)
            spots.AddRange(vision.UnidentifiedSlots(bestGrid, best).Select(box => new Spot(new Reward(new Pick(""), Icon: true), box, false)));
        return spots;
    }
}
