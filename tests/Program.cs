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
