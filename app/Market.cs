global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using System.Text.Json;
global using System.Text.RegularExpressions;
using System.Net.Http;

namespace NowLoot;

public record Item(int ItemId, string Text, string? Name, decimal? CurrentPrice);
public record League(string Value, bool IsCurrent, string BaseCurrencyApiId);
public record Pick(string Name, int Count = 1, int? Tribute = null, bool Rare = false, int? Level = null, int? Quality = null, bool Corrupted = false);
public record Reward(Pick Pick, decimal Chance = 100, decimal Cost = 0);
public record Run(string League, DateTime Session, string Name, DateTime End, decimal Minutes, decimal Income, decimal Cost, string Notes)
{
    public decimal Profit => Income - Cost;
}
public static class Logic
{
    public static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Божественная сфера"] = "Divine Orb",
        ["Сфера хаоса"] = "Chaos Orb",
        ["Сфера возвышения"] = "Exalted Orb",
        ["Сфера алхимии"] = "Orb of Alchemy",
        ["Сфера удачи"] = "Orb of Chance",
        ["Сфера отмены"] = "Orb of Annulment",
        ["Сфера царей"] = "Regal Orb",
        ["Сфера превращения"] = "Orb of Transmutation",
        ["Сфера усиления"] = "Orb of Augmentation",
        ["Сфера ваал"] = "Vaal Orb",
        ["Зеркало Каландры"] = "Mirror of Kalandra",
        ["Свиток мудрости"] = "Scroll of Wisdom",
        ["Руна ледника"] = "Glacial Rune",
        ["Руна пустыни"] = "Desert Rune",
        ["Руна шторма"] = "Storm Rune",
        ["Руна тела"] = "Body Rune",
        ["Руна разума"] = "Mind Rune",
        ["Руна перерождения"] = "Rebirth Rune",
        ["Руна вдохновения"] = "Inspiration Rune",
        ["Руна камня"] = "Stone Rune",
        ["Руна железа"] = "Iron Rune",
        ["Руна меткости графини Сеске"] = "Countess Seske's Rune of Archery",
        ["Решительность Олрота"] = "Olroth's Resolve",
        ["Охотник за головами"] = "Headhunter",
        ["Журнал экспедиции"] = "Expedition Logbook",
        ["Сфера искусника"] = "Artificer's Orb"
    };
    public static string Canon(string name)
    {
        name = name.Trim().Replace('’', '\'');
        foreach (var (ru, en) in new[] { ("Большая ", "Greater "), ("Малая ", "Lesser "), ("Совершенная ", "Perfect ") })
            if (name.StartsWith(ru, StringComparison.OrdinalIgnoreCase) && Names.TryGetValue(name[ru.Length..], out var basic)) return en + basic;
        return Names.GetValueOrDefault(name, name);
    }
    public static Pick Parse(string raw)
    {
        var lines = raw.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var i = Array.FindIndex(lines, l => Regex.IsMatch(l, @"^(Rarity|Редкость)\s*:", RegexOptions.IgnoreCase));
        var rare = i >= 0 && Regex.IsMatch(lines[i], @"Rare\b|Редк(ий|ая|ое|ие)\b", RegexOptions.IgnoreCase);
        var name = lines.ElementAtOrDefault(i + 1) ?? "";
        var m = Regex.Match(raw, @"(?i)(?:stack size|размер стопки|в стопке|размер пачки|количество)\s*:\s*([\d ., ]+)\s*/");
        var prefix = Regex.Match(name, @"^(\d+)\s*[xх×]\s*(.+)$");
        if (prefix.Success) name = prefix.Groups[2].Value;
        var count = m.Success ? Regex.Replace(m.Groups[1].Value, @"\D", "") : prefix.Groups[1].Value;
        var t = Regex.Match(raw, @"(?i)(?:tribute|дань|дани)\s*:?\s*(\d+)|(\d+)\s*(?:tribute|дани)");
        int? Property(string label)
        {
            var match = Regex.Match(raw, @"(?im)^(?:" + label + @")\s*:\s*\+?(\d+)");
            return int.TryParse(match.Groups[1].Value, out var number) ? number : null;
        }
        return new(Canon(name), int.TryParse(count, out var n) && n > 0 ? n : 1,
            int.TryParse(t.Groups[1].Value + t.Groups[2].Value, out var v) ? v : null, rare,
            Property("Item Level|Уровень предмета"), Property("Quality|Качество"),
            Regex.IsMatch(raw, @"(?im)^(Corrupted|Оскверн[её]н[а-я]*)\s*$"));
    }
    public static string? Island(string text)
    {
        foreach (var (pattern, result) in new[]{
            ("Origin of the Fall|Olroth|Олрот|Исток падения","Olroth · Obscure Island"),
            ("Stardrinker|Uhtred|Утред|Звездопийца","Uhtred · Secluded Temple"),
            ("Last to Fall|Vorana|Ворана","Vorana · Mournful Cliffside"),
            ("End of the Circle|Medved|Медвед|Конец круга","Medved · Sprawling Jungle")})
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)) return result;
        return null;
    }
    public static decimal? Hour(IEnumerable<Run> runs) => runs.Sum(x => x.Minutes) is > 0 and var mins ? runs.Sum(x => x.Profit) * 60 / mins : null;
}
public static class Disk
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NowLoot", "data");
    public static T? Read<T>(string file)
    {
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Root, file))); } catch (Exception e) when (e is IOException or JsonException) { return default; }
    }
    public static void Write(string file, object data)
    {
        Directory.CreateDirectory(Root);
        var path = Path.Combine(Root, file);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(data));
        if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
        else File.Move(path + ".tmp", path);
    }
}
public class Market
{
    public static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 16000000 };
    static Market() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("NowLoot/0.1.0");
    public const string Url = "https://api.poe2scout.com/poe2/Leagues";
    public DateTime Updated { get; set; }
    public string League { get; set; } = "";
    public List<Item> Items { get; set; } = [];
    public Dictionary<int, decimal> Direct { get; set; } = [];
    public Dictionary<int, Dictionary<DateOnly, decimal>> Days { get; set; } = [];
    public static string[] Units = ["Exalted", "Divine", "Chaos", "Vaal"];
    public Item? Find(string name)
    {
        var hits = Items.Where(x => string.Equals(x.Text, name, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return hits.Length == 1 ? hits[0] : null;
    }
    public decimal? Rate(string unit) => unit == "Exalted" ? 1 : Positive(Find(unit + " Orb")?.CurrentPrice);
    static decimal? Positive(decimal? x) => x > 0 ? x : null;
    public decimal? Price(Pick p) => p.Rare ? null : Positive(Find(p.Name)?.CurrentPrice) * p.Count;
    public decimal? Expected(Reward r) => Price(r.Pick) * r.Chance / 100 - r.Cost;
    public decimal? Day(Item? item, DateOnly date, string unit)
    {
        decimal? At(Item? x) => x == null ? null : x.Text == "Exalted Orb" ? 1 : Positive(Days.GetValueOrDefault(x.ItemId)?.GetValueOrDefault(date));
        return At(item) / (unit == "Exalted" ? 1 : At(Find(unit + " Orb")));
    }
    static DateTime retry;
    static async Task<JsonElement> Get(string path)
    {
        if (DateTime.UtcNow < retry) throw new Exception("PoE2Scout · " + retry.ToLocalTime().ToString("HH:mm:ss"));
        await Task.Delay(550);
        using var r = await Http.GetAsync(Url + path);
        if ((int)r.StatusCode == 429) retry = r.Headers.RetryAfter?.Date?.UtcDateTime ?? DateTime.UtcNow + (r.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(5));
        r.EnsureSuccessStatusCode();
        return JsonSerializer.Deserialize<JsonElement>(await r.Content.ReadAsByteArrayAsync());
    }
    public static async Task<League[]> Leagues() => (await Get("")).Deserialize<League[]>()!.Where(l => l.BaseCurrencyApiId == "exalted" && (l.IsCurrent || l.Value is "Standard" or "Hardcore")).ToArray();
    public static async Task<Market> Load(string league, Market old)
    {
        string root = "/" + Uri.EscapeDataString(league) + "/";
        var m = new Market { League = league, Items = (await Get(root + "Items")).Deserialize<List<Item>>()! };
        if (m.Find("Exalted Orb")?.CurrentPrice != 1) throw new InvalidDataException("PoE2Scout · Exalted");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (old.League == league) foreach (var (id, h) in old.Days) m.Days[id] = h.Where(v => v.Key >= today.AddDays(-6)).ToDictionary();
        foreach (var row in (await Get(root + "Items/PriceHistory")).GetProperty("ItemHistories").EnumerateArray())
        {
            var id = row.GetProperty("ItemId").GetInt32();
            if (!m.Days.ContainsKey(id)) m.Days[id] = [];
            foreach (var point in row.GetProperty("History").EnumerateArray().OrderBy(x => x.GetProperty("Time").GetDateTime()))
            {
                var d = DateOnly.FromDateTime(point.GetProperty("Time").GetDateTime());
                if (d >= today.AddDays(-6) && point.GetProperty("Price") is { ValueKind: JsonValueKind.Number } quote && quote.TryGetDecimal(out var price) && price > 0) m.Days[id][d] = price;
            }
        }
        foreach (var unit in Units.Skip(1))
        {
            if (m.Find(unit + " Orb") is not Item item) continue;
            var stats = await Get(root + $"Items/{item.ItemId}/DailyStatsHistory?dayCount=7");
            m.Days[item.ItemId] = [];
            foreach (var p in stats.GetProperty("DailyStats").EnumerateArray())
                if (p.GetProperty("Close") is { ValueKind: JsonValueKind.Number } c && c.GetDecimal() > 0) m.Days[item.ItemId][p.GetProperty("Time").Deserialize<DateOnly>()] = c.GetDecimal();
        }
        foreach (var pair in (await Get(root + "SnapshotPairs")).EnumerateArray())
        {
            var a = pair.GetProperty("CurrencyOne"); var b = pair.GetProperty("CurrencyTwo");
            bool first = a.GetProperty("Text").GetString() == "Exalted Orb";
            if (!first && b.GetProperty("Text").GetString() != "Exalted Orb") continue;
            var x = pair.GetProperty("CurrencyOneData").GetProperty("VolumeTraded").GetDecimal();
            var y = pair.GetProperty("CurrencyTwoData").GetProperty("VolumeTraded").GetDecimal();
            if (x > 0 && y > 0) m.Direct[(first ? b : a).GetProperty("ItemId").GetInt32()] = first ? x / y : y / x;
        }
        m.Updated = DateTime.UtcNow;
        return m;
    }
}

