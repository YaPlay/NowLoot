using NowLoot;
var rareItem = Logic.Parse("Редкость: Редкий\nКлинок\nУровень предмета: 82\nКачество: +20%\nОсквернено");
Check(rareItem is { Rare: true, Level: 82, Quality: 20, Corrupted: true }, "RU properties");
Check(Logic.Canon("Большая руна железа") == "Greater Iron Rune", "Rune tier");
Check(Logic.Island("Origin of the Fall...")?.StartsWith("Olroth") == true, "Island clue");
void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
var m = new Market { Items = [new(1, "Divine Orb", null, 300), new(2, "Chaos Orb", null, 10), new(3, "Iron Rune", null, 2)] };
var ru = Logic.Parse("Класс предмета: Валюта\nРедкость: Валюта\nБожественная сфера\n--------\nРазмер стопки: 3/10");
Check(m.Price(ru) / m.Rate("Chaos") == 90, "RU stack and conversion");
Check(m.Price(Logic.Parse("Rarity: Rare\nIron Rune")) == null, "rare");
Check(m.Price(new("unknown")) == null && m.Rate("Vaal") == null, "missing");
Check(m.Expected(new(new("Iron Rune", 3), 50, 1)) == 2, "EV");
Check(Logic.Parse("2x Руна железа\nTribute: 160").Tribute == 160, "tribute");
Check(Logic.Hour([new("", default, "", default, 15, 12, 2, "")]) == 40, "profit");
Check(m.Day(m.Items[0], default, "Exalted") == null, "gap");
if (args.Contains("--live"))
{
    var l = (await Market.Leagues()).First(x => x.IsCurrent);
    m = await Market.Load(l.Value, new());
    Console.WriteLine($"{m.League} {m.Items.Count} items {m.Direct.Count} pairs {m.Price(ru)} ex");
    Check(m.Price(ru) > 0 && m.Days[m.Find("Divine Orb")!.ItemId].Count >= 6, "live");
    Check(m.Find(Logic.Canon("Решительность Олрота")) != null && m.Find(Logic.Canon("Руна железа")) != null, "RU names");
}

if (args.Contains("--preview")) File.WriteAllText(".local/preview.json", JsonSerializer.Serialize(m));
Check(Logic.Names.Count >= 1300 && Logic.Names.All(x => Logic.Canon(Logic.Display(x.Value, true)) == x.Value), "Russian catalogue round trip");
Check(Logic.Rows("icons.tsv").Count(x => Convert.FromBase64String(x[1]).Length == 243) >= 360, "icon features");
Check(Logic.Rows("islands.tsv").All(x => Logic.Island(x[1])?.Contains(x[0]) == true && Logic.Island(x[3], true)?.Contains(x[2]) == true), "all island rumours");
Check(Logic.Island("Решительность Олрота") == null, "unique name is not an island");
Check(Logic.Tribute("Стоимость: 1 880 дани") == 1880 && Logic.Tribute("Tribute: 2,440") == 2440, "tribute grouping");
var demo = new Market { Items = [new(1, "Divine Orb", null, 300), new(2, "Chaos Orb", null, 10), new(3, "Iron Rune", null, 2)] };
var labels = Logic.ReadLines("1 880 Tribute\n2х Сфера хаоса\nСтоимость: 1 250 дани\nlx Iron Rune\nБожественная сфера", demo, p => p).Select(x => x.Pick).ToArray();
Check(labels.Length == 3 && labels[0] is { Count: 2, Tribute: 1250 } && labels[1].Tribute == null && labels[2].Tribute == null, "separate altar balance and item tribute");
Check(Logic.Score(demo, new(labels[0]), true) == 16 && Logic.Score(demo, new(labels[2]), true) == null, "ritual ranking");
Check(Logic.Remnants("Монстры иммунны к урону от холода").All(Logic.Danger), "remnant warning");
if (args.Contains("--live"))
{
    var active = m.Items.Where(i => i.CurrentPrice > 0 && i.Name != "INCOMPLETE").ToList();
    var missing = active.Where(i => !Logic.Names.ContainsKey(Logic.Normalize(Logic.Display(i.Name ?? i.Text, true)))).ToList();
    Console.WriteLine($"Localized names {active.Count - missing.Count}/{active.Count}. Exceptions: {string.Join(", ", missing.Select(x => x.Text))}");
}
Check(Logic.Score(demo,new(new("Divine Orb"),CountKnown:false),false)==null,"unreadable count excluded");
Check(Logic.ReadLines("lx Iron Rune\n6x Chaos Orb",demo,p=>p).Sum(x=>x.Pick.Count)==7,"OCR stack multiplicity");
Check(Logic.ReadLines("Сфера хаоса\nРазмер стопки: 12/20",demo,p=>p).Single().Pick.Count==12,"tooltip stack");
Check(Logic.RitualTooltip("8/20\nРазмер стопки:\nновым случайным свойством\n0 дани\n14 дани")==new Pick("Chaos Orb",8,14),"RU favour and zero balance");
Check(Logic.RitualTooltip("8/20\nРазмер стопки:\nновым случайным свойством\n85 дани\n14 дани")==null,"ambiguous tribute");
Check(Logic.Rows("gear.tsv").All(row=>Convert.FromBase64String(row[1]).Length==360)&&Logic.Rows("gear.tsv").Count()>=200,"multi-cell unique profiles");
var expedition = new Market { Items = [new(1, "Crackling Flux", null, 12), new(2, "Lesser Storm Rune", null, 3), new(3, "Lesser Resolve Rune", null, 7), new(4, "Arcanist's Etcher", null, 2), new(5, "Chaos Orb", null, 0)], Direct = new() { [5] = 2 } };
var rewards = Logic.ReadLines("Искрящий расплав (1)\nМалая руна шторма (1)\nМалая руна решительности (1)\nРезец чародея (2)", expedition, p => p).Select(x => x.Pick).ToArray();
Check(rewards.Length == 4 && rewards[3].Count == 2 && expedition.Price(rewards[3]) / expedition.Rate("Chaos") == 2, "RU Expedition counts and conversion");
Check(Logic.ReadLines("Crackling Flux (1)\n2x Arcanist's Etcher", expedition, p => p).Sum(x => x.Pick.Count) == 3, "EN Expedition counts");
Check(expedition.Price(new("Chaos Orb", 2)) == 4 && expedition.Price(new("unlisted")) == null, "current trade fallback and missing data");
Check(Logic.ReadLines("Сфера хаоса (З)", expedition, p => p).Single().Pick.Count == 3, "OCR Cyrillic З as stack digit");
Check(Logic.Rows("icons-all.tsv").Count() >= 900 && Logic.Rows("icons-all.tsv").All(x => Convert.FromBase64String(x[1]).Length == 243), "full PoE2Scout icon profiles");
