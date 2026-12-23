using System.Windows;
using System.Windows.Controls;
using System.Globalization;
namespace NowLoot;

partial class Panel
{
    string clue = "";
    string island = "";
    Pick Local(Pick p) => p with { Name = s.Aliases.GetValueOrDefault(p.Name.ToLowerInvariant(), p.Name) };
    void Accept(string raw, bool ocr = false)
    {
        if (string.IsNullOrWhiteSpace(raw)) { Popup(L("Нет текста", "No text")); return; }
        if (raw.Length > 32000) { Popup(L("Слишком длинный текст", "Text too long")); return; }
        if (tab >= 3) tab = 0;
        notice = "";
        var lines = raw.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var candidates = lines.Select(x => Local(Logic.Parse(x))).Where(x => market.Find(x.Name) != null).ToList();
        var parsed = Local(Logic.Parse(raw));
        bool header = Regex.IsMatch(raw, @"(?im)^(Редкость|Rarity)\s*:");
        if (ocr && !header && candidates.Count > 0) parsed = candidates[0] with { Tribute = parsed.Tribute, Count = Math.Max(parsed.Count, candidates[0].Count) };
        if (tab == 1)
        {
            island = Logic.Island(raw) ?? ""; if (header) island = "";
            clue = string.Join(" · ", lines.Where(x => Regex.IsMatch(x, "(?i)remnant|ремнант|остаток|реликт|руническ")).Take(3));
            if (island.StartsWith("Olroth") && !header && candidates.Count == 0) parsed = new("Olroth's Resolve");
        }
        pick = parsed with { Name = parsed.Name[..Math.Min(parsed.Name.Length, 110)] };
        if (ocr && candidates.Count > 1 && !header && tab > 0 && (tab != 1 || island == ""))
            foreach (var p in candidates.Take(30)) offers[tab].Add(new(p));
        else if (tab > 0 && (tab == 2 || island == "") && market.Find(pick.Name) != null && !pick.Rare) offers[tab].Add(new(pick));

        Draw();
        Popup($"{pick.Name}  × {pick.Count}", tab == 1 && island != "" ? island + " · ?" : Money(market.Price(pick)) + " " + Unit);
    }
    static bool Num(TextBox b, out decimal value) => decimal.TryParse(b.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0 && value <= 1000000000;
    void Invalid() => Popup(L("Проверьте введённые данные", "Check your input"));
    void Prices()
    {
        var query = Edit(pick.Name, 255); var qty = Edit(pick.Count.ToString(), 62);
        var tribute = Edit(pick.Tribute?.ToString() ?? "", 86);
        var chance = Edit(island == "" ? "100" : "", 74); var cost = Edit("0", 94);
        var suggestions = Row();
        query.TextChanged += (_, _) =>
        {
            suggestions.Children.Clear();
            if (query.Text.Length < 2) return;
            foreach (var item in market.Items.Where(i => i.Text.Contains(Logic.Canon(query.Text), StringComparison.OrdinalIgnoreCase)).Take(4))
                suggestions.Children.Add(Btn(item.Text, () => { query.Text = item.Text; suggestions.Children.Clear(); }));
        };
        void Apply()
        {
            if (!int.TryParse(qty.Text, out var n) || n < 1 || query.Text.Trim() == "" || !int.TryParse(tribute.Text == "" ? "0" : tribute.Text, out var t) || t < 0) { Invalid(); return; }
            var name = Logic.Canon(query.Text);
            pick = Local((name == pick.Name ? pick : new Pick(name)) with { Count = n, Tribute = t == 0 ? null : t });
            if (tab == 1)
            {
                if (!Num(chance, out var p) || p > 100 || !Num(cost, out var c) || market.Rate(Unit) is not decimal rate) { Invalid(); return; }
                offers[1].Add(new(pick, p, c * rate));
            }
            if (tab == 2) offers[2].Add(new(pick));
            Draw();
        }
        query.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Apply(); };
        Add(Text($"{Key(0)}  ·  " + L("из буфера", "clipboard") + $"        {Key(1)}  ·  OCR  {(s.Ru ? "RU" : "EN")}        {Key(2)}  ·  " + L("панель", "panel"), 14, Muted));
        if (tab == 1)
        {
            Add(Text(L("Слух об острове или ремнант", "Island rumour or remnant"), 18, Gold));
            var input = Edit(clue, 340);
            Add(Row(input, Btn(L("Распознать", "Identify"), () => Accept(input.Text))));
            if (island != "") Add(Text(island + "  ·  " + L("возможная добыча, шанс неизвестен", "possible drop, unknown odds"), 15, Mint));
            Add(Text(L("Укажите награду, шанс (%) и затраты в ", "Enter reward, chance (%) and cost in ") + Unit +
                L(". Для гарантированной награды — 100%.", ". Use 100% for guaranteed loot."), 14, Muted), Row(Text("%"), chance, Text("− " + Unit), cost));
        }
        var line = Row(query, Text("×"), qty);
        if (tab == 2) { line.Children.Add(Text("Tribute")); line.Children.Add(tribute); }
        line.Children.Add(Btn(tab == 0 ? L("Оценить", "Check") : L("+ В список", "+ Add"), Apply, true));
        Add(line, suggestions);
        var ex = market.Price(pick);
        var item = pick.Rare ? null : market.Find(pick.Name);
        if (tab == 0)
        {
            var card = Stack(Text(item?.Text ?? pick.Name, 20), Text(Money(ex) + "  " + Unit, 32, Gold),
                Text($"{pick.Count} × {Money(ex / pick.Count)}  {Unit}    ·    PoE2Scout", 15, Muted));
            if (item != null && market.Direct.TryGetValue(item.ItemId, out var direct))
                card.Children.Add(Text(L("Прямая пара с Exalted по объёмам сделок", "Direct Exalted pair by traded volumes") + "   " + Money(direct * pick.Count) + " " + Unit, 15, Mint));
            var properties = new List<string>();
            if (pick.Level is int level) properties.Add(L("Уровень ", "Item level ") + level);
            if (pick.Quality is int quality) properties.Add(L("Качество ", "Quality ") + quality + "%");
            if (pick.Corrupted) properties.Add(L("Осквернено", "Corrupted"));
            if (properties.Count > 0) card.Children.Add(Text(string.Join("   ·   ", properties), 14, Muted));
            if (pick.Rare) card.Children.Add(Text(L("Редкий предмет. Оценка свойств недоступна.", "Rare item. Modifier pricing unavailable."), 15, Gold));
            if (ex != null) card.Children.Add(Row(Btn(L("+ В добычу", "+ Log loot"), () => Log(pick, ex.Value)), Text(L("В сумке   ", "Bag   ") + Money(s.Income) + " " + Unit, 14, Muted)));
            Add(Box(card));
            var dates = Enumerable.Range(-6, 7).Select(i => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(i)).ToArray();
            Add(Box(Text(L("7 дней", "7 days") + "    /    " + Unit + L(" за шт.    ·    UTC", " each    ·    UTC"), 16, Gold),
                Plot(dates.Select(d => (d.ToString("dd.MM"), market.Day(item, d, Unit))).ToArray()), Text(L("— нет наблюдения или курса", "— missing observation or rate"), 13, Muted)));
        }
        else
        {
            var list = offers[tab];
            bool ratio = tab == 2 && list.Count > 0 && list.All(x => x.Pick.Tribute > 0);
            decimal? Score(Reward r) => market.Expected(r) / (ratio ? (decimal)r.Pick.Tribute!.Value / 1000 : 1);
            Add(Row(Text(ratio ? L("За 1 000 Tribute", "Per 1,000 Tribute") : tab == 1 ? L("Ожидаемая прибыль", "Expected profit") : L("Стоимость стопки", "Stack value"), 18, Gold),
                Btn(L("Очистить", "Clear"), () => { list.Clear(); island = clue = ""; Draw(); })));
            if (list.Count == 0) Add(Text(L("Добавьте награды для сравнения.", "Add rewards to compare."), 15, Muted));
            var best = list.Max(Score);
            foreach (var r in list.OrderByDescending(Score))
            {
                var value = market.Price(r.Pick);
                var top = Score(r) != null && Score(r) == best;
                var desc = tab == 1 ? $"{N(r.Chance)}%   − {Money(r.Cost)} {Unit}" : $"{r.Pick.Tribute?.ToString() ?? "—"} Tribute";
                Add(Box(Row(Text((top ? "◆  " : "") + r.Pick.Name + "  × " + r.Pick.Count, 17, top ? Gold : Light), Text(Money(Score(r)) + " " + Unit, 19, top ? Mint : Light)),
                    Row(Text(Money(value) + " " + Unit + "    ·    " + desc, 14, Muted), Btn("↗", () => { pick = r.Pick; tab = 0; Draw(); }), Btn("×", () => { list.Remove(r); Draw(); }))));
            }
        }
    }
    UIElement Plot((string Label, decimal? Amount)[] data)
    {
        var peak = data.Select(x => Math.Abs(x.Amount ?? 0)).DefaultIfEmpty().Max();
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        foreach (var (label, value) in data)
        {
            var bar = new Border { Height = peak == 0 ? 1 : Math.Max(1, 62 * (double)(Math.Abs(value ?? 0) / peak)), VerticalAlignment = VerticalAlignment.Bottom, Background = B(value == null ? Muted : value < 0 ? "#F18878" : Gold), CornerRadius = new(3), Margin = new(1, 0, 12, 0) };
            grid.Children.Add(Stack(Text(value == null ? "—" : N(value), 13), new Border { Height = 65, Child = bar }, Text(label, 13, Muted)));
        }
        return grid;
    }
}

