using System.Reflection;
namespace NowLoot;

public static partial class Logic
{
    public static IEnumerable<string[]> Rows(string name)
    {
        using var input = new StreamReader(typeof(Logic).Assembly.GetManifestResourceStream(name)!);
        while (input.ReadLine() is string line) if (line.Length > 0) yield return line.Split('\t');
    }
    public static string Normalize(string text) => Regex.Replace(text.Replace('\u00a0', ' ').Replace('\u202f', ' ').Replace('’', '\'').Replace('ё', 'е').Replace('Ё', 'Е').Replace("\r", ""), @"[ \t]+", " ").Trim();
    static readonly Dictionary<string, string> English = Rows("ru.tsv").ToDictionary(x => x[0], x => x[1], StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string, string> Names = English.GroupBy(x => Normalize(x.Value), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.OrdinalIgnoreCase);
    static readonly string[][] islands = Rows("islands.tsv").ToArray();
    public static string Display(string name, bool ru) => ru ? English.GetValueOrDefault(name, name) : name;
    public static string Canon(string name)
    {
        name = Normalize(name);
        if (Names.TryGetValue(name, out var en)) return en;
        // OCR sometimes mixes Cyrillic and Latin letters of the same shape.
        if (Regex.IsMatch(name, "[а-яА-Я]"))
        {
            const string latin = "ABCEHKMOPTXYaceopxy", ru = "АВСЕНКМОРТХУасеорху";
            var fixedName = new string(name.Select(c => latin.IndexOf(c) is >= 0 and var n ? ru[n] : c).ToArray());
            if (Names.TryGetValue(fixedName, out en)) return en;
        }
        return name;
    }
    public static string? Island(string text, bool russian = false)
    {
        var key = Normalize(text);
        foreach (var i in islands)
        {
            if (!new[] { i[1], i[3] }.Any(x => key.Contains(Normalize(x).TrimEnd('.', '!'), StringComparison.OrdinalIgnoreCase))) continue;
            var boss = i[0] switch
            {
                "Obscure Island" => russian ? "Олрот" : "Olroth",
                "Mournful Cliffside" => russian ? "Ворана" : "Vorana",
                "Secluded Temple" => russian ? "Утред" : "Uhtred",
                "Sprawling Jungle" => russian ? "Медведь" : "Medved",
                "Castaway" => russian ? "Торрек" : "Torrek",
                "The Jade Isles" => russian ? "Маноки" : "Manoki",
                _ => ""
            };
            return (boss == "" ? "" : boss + " · ") + i[russian ? 2 : 0];
        }
        return null;
    }
    public static int? Tribute(string raw)
    {
        var m = Regex.Match(raw, @"(?i)(?:\btribute\b|дань|дани)\h*:?\h*(?<v>\d{1,3}(?:[ ,.\u00a0]\d{3})+|\d+)|(?<v>\d{1,3}(?:[ ,.\u00a0]\d{3})+|\d+)\h*(?:tribute\b|дани\b|дань\b)".Replace(@"\h", @"[ \t]"));
        return int.TryParse(Regex.Replace(m.Groups["v"].Value, @"\D", ""), out var v) && v > 0 ? v : null;
    }
    public static string[] Remnants(string text) => text.Split('\n', StringSplitOptions.TrimEntries)
        .Where(l => Regex.IsMatch(l, @"(?i)remnant|ремнант|реликт|руническ|runic|иммунн|immune to|монстр|monsters|выпадающ|quantity of|rarity of"))
        .Distinct().Take(8).ToArray();
    public static bool Danger(string line) => Regex.IsMatch(line, @"(?i)иммунн|immune|cannot|не могут|невозмож");
    public static IEnumerable<(Pick Pick, int Line)> ReadLines(string raw, Market market, Func<Pick, Pick> local)
    {
        var lines = Normalize(raw).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var text = lines[i].Trim();
            if (text.Length == 0 || text.Length > 240) continue;
            int? tribute = Tribute(text);
            text = Regex.Replace(text, @"(?i)\s+(?:\d[\d ,\.]*\s*(?:дани|дань|tribute)|(?:дань|tribute)\s*:?\s*\d[\d ,.]*).*$", "").Trim();
            // Keep only the quantity immediately before a known reward. Ignore other overlays' prices.
            text = Regex.Replace(text, @"(?i)^(?:[litі]|[иІ])\s*[хx×]\s+", "1x ");
            var m = Regex.Match(text, @"(?i)(?:^|\s)(\d{1,5})\s*[хx×]\s*(.+)$");
            if (m.Success) text = m.Groups[1].Value + "x " + m.Groups[2].Value;
            var suffix = Regex.Match(text, @"^(.+?)\s*\(\s*([\dЗз]{1,5})\s*\)(?:\s*[,.;]?\s*\d+[.,]\d+\s*[a-zа-я]{1,5}|\s*[,.;])?$", RegexOptions.IgnoreCase);
            var p = local(Parse(text));
            if (suffix.Success && int.TryParse(suffix.Groups[2].Value.Replace('З', '3').Replace('з', '3'), out int count) && count > 0)
                p = local(new Pick(Canon(suffix.Groups[1].Value), count));
            if (market.Find(p.Name) is not Item item) continue;
            if (i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"(?i)(?:stack size|размер стопки)\s*:?\s*\d+\s*/"))
            {
                var m2 = Regex.Match(lines[i + 1], @"(\d+)\s*/");
                if (int.TryParse(m2.Groups[1].Value, out var qty) && qty > 0) p = p with { Count = qty };
            }
            if (i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"(?i)^\s*(?:стоимость|cost|цена|tribute\s*:|дань\s*:)")) tribute ??= Tribute(lines[i + 1]);
            yield return (p with { Name = item.Text, Tribute = tribute }, i);
        }
    }
    public static Pick? RitualTooltip(string text)
    {
        var m = Regex.Match(text, @"(?i)\b(\d{1,2})\s*/\s*20\b");
        if (!m.Success || !Regex.IsMatch(text, @"(?i)размер стопки|stack size") ||
            !Regex.IsMatch(text, @"(?i)новым случайным свойством|new random modifier")) return null;
        int count = int.Parse(m.Groups[1].Value);
        var costs = text.Split('\n').Select(Tribute).Where(x => x > 0).Distinct().ToArray();
        if (count is < 1 or > 20 || costs.Length != 1 || Regex.IsMatch(text, @"(?i)большая сфера|совершенная сфера|greater chaos|perfect chaos")) return null;
        return new Pick("Chaos Orb", count, costs[0]);
    }
    public static decimal? Score(Market m, Reward r, bool perThousand) => !r.CountKnown ? null : perThousand
        ? r.Pick.Tribute > 0 ? m.Price(r.Pick) * 1000 / r.Pick.Tribute : null : m.Expected(r);
}
