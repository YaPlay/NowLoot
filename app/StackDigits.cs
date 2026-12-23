using System.Drawing;
namespace NowLoot;

sealed partial class Vision
{
    // Compact binary glyph features at the standard inventory scale.
    static readonly string[] Glyphs ={
        "...###../.######./##....##/##....##/##....##/##....##/##....##/##....##/##....##/##....##/.##..##./..####..",
        "..##/####/####/..##/..##/..##/..##/..##/..##/..##/..##/..##",
        "..####../###.###./##...##./.....##./.....##./....###./....##../...##.../...#..../..#...../.##...../########",
        ".####.../######../##...##./.....##./....##../...##.../...###../.....##./.....###/.....###/.....##./....##../..###.../###.....",
        ".....##../....###../....###../...####../...#.##../..##.##../..#..##../.#...##../###..###./#########/.....##../.....##../.....##../.....##..",
        "#####./######/##..../#...../##..../#####./...###/....##/....##/....##/....##/...##./.###../##....",
        "..######/..##..../.##...../##....../##....../#######./##....##/##....##/##....##/##....##/###...##/.##...#./..####..",
        ".######/#######/.....##/.....##/....##./....##./...##../...##../..##.../..##.../..##.../.##..../.##..../.#.....",
        "..#####./.##...##/.##...##/.###..##/..#####./...###../...####./..#.###./.##...##/.##...##/###...##/.##...#./..####..",
        "..####../.##.###./##...##./##...###/##....##/##....##/##....##/###..###/.#######/......##/.....##./.....##./######../.####..."
    };
    static readonly string[][] DigitRows = Glyphs.Select(x => x.Split('/')).ToArray();
    bool White(int x, int y)
    {
        int p = pixels[y * width + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        return r > 150 && g > 150 && b > 150 && Math.Abs(r - b) < 55;
    }
    public int? Count(Rectangle rect)
    {
        if (rect.Width < 34) return null;
        foreach (var scale in new[] { rect.Width / 66d, Math.Round(rect.Width / 66d, 1), rect.Width / 63d, rect.Width / 69d, rect.Width / 61d, rect.Width / 72d })
        {
            var value = ReadDigits(rect, scale);
            if (value != null) return value;
        }
        return null;
    }
    int? ReadDigits(Rectangle rect, double scale)
    {
        int X(int n) => rect.X + (int)Math.Round(n * scale);
        int Y(int n) => rect.Y + (int)Math.Round(n * scale);
        int next = 7, number = 0;
        for (int index = 0; index < 5; index++)
        {
            double best = .43;
            int digit = -1, advance = 0;
            for (int x = next - (index == 0 ? 3 : 1); x <= next + (index == 0 ? 4 : 3); x++)
                for (int y = 4; y <= 9; y++)
                    for (int d = 0; d <= 9; d++)
                    {
                        var rows = DigitRows[d];
                        int w = rows[0].Length, mis = 0, ink = 0;
                        for (int j = -1; j <= rows.Length; j++)
                            for (int i = -1; i <= w; i++)
                            {
                                bool expected = j >= 0 && j < rows.Length && i >= 0 && i < rows[j].Length && rows[j][i] == '#';
                                bool actual = White(X(x + i), Y(y + j));
                                if (expected != actual) mis++;
                                if (expected || actual) ink++;
                            }
                        double score = (double)mis / Math.Max(1, ink);
                        if (score < best) { best = score; digit = d; advance = x + w + 1; }
                    }
            if (digit < 0)
            {
                int residue = 0;
                for (int x = next; x < next + 7; x++) for (int y = 6; y < 18; y++) if (White(X(x), Y(y))) residue++;
                if (residue > 14) return null;
                break;
            }
            if (index == 0 && digit == 0) return null;
            number = number * 10 + digit;
            next = advance;
        }
        return number > 0 ? number : null;
    }
}
