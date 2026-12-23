using System.Windows.Controls;
namespace NowLoot;

partial class Panel
{
    int period;
    string filter = "";
    Run? editing;
    void Log(Pick p, decimal value)
    {
        s.Started ??= DateTime.Now; s.Income += value;
        s.Bag.Add($"{p.Name} × {p.Count} (+{N(value)} ex)");
        Save(); Draw();
    }
    void Loot()
    {
        var now = DateTime.Now;
        var all = s.Runs.Where(r => r.League == s.League).OrderByDescending(r => r.End).ToList();
        var runs = all.Where(r => r.End <= now && (period switch { 0 => r.Session == s.Session, 1 => r.End >= now.AddHours(-1), 2 => r.End >= now.AddHours(-3), _ => true })).ToList();
        var choices = new[] { L("Сессия", "Session"), "1 h", "3 h", L("Всё", "All") };
        Add(Row(Row(choices.Select((c, i) => Btn(c, () => { period = i; Draw(); }, period == i)).ToArray()), Btn(L("Новая сессия", "New session"), () => { s.Session = DateTime.Now; period = 0; Save(); Draw(); })));
        Add(Box(Text(L("Чистая прибыль    ", "Net profit    ") + Money(runs.Sum(x => x.Profit)) + " " + Unit, 23, Gold),
            Text($"{L("Доход", "Income")}  {Money(runs.Sum(x => x.Income))}     −     {L("Расход", "Costs")}  {Money(runs.Sum(x => x.Cost))}", 15, Muted),
            Text($"{runs.Count} {L("карт", "maps")}     ·     {Money(Logic.Hour(runs))} / h     ·     {Money(runs.Count > 0 ? runs.Average(r => r.Profit) : null)} / {L("карта", "map")}", 16, Mint)));
        var r = editing;
        var name = Edit(r?.Name ?? "", 185);
        var time = Edit((r?.End ?? now).ToString("yyyy-MM-dd HH:mm"), 171);
        var mins = Edit(r == null ? (s.Started == null ? "" : N(Math.Max(.01m, (decimal)(now - s.Started.Value).TotalMinutes))) : N(r.Minutes), 77);
        var income = Edit(N(r?.Income ?? s.Income), 116); var cost = Edit(N(r?.Cost ?? 0), 114);
        var notes = Edit(r?.Notes ?? string.Join(", ", s.Bag), 405);
        void Record()
        {
            if (name.Text.Trim() == "" || !DateTime.TryParse(time.Text, out var end) || !Num(mins, out var duration) || duration <= 0 || !Num(income, out var inc) || !Num(cost, out var spent)) { Invalid(); return; }
            var entry = new Run(s.League, r?.Session ?? s.Session, name.Text.Trim(), end, duration, inc, spent, notes.Text);
            if (r == null) { s.Runs.Add(entry); s.Started = null; s.Bag.Clear(); s.Income = 0; }
            else s.Runs[s.Runs.IndexOf(r)] = entry;
            editing = null; Save(); Draw();
        }
        var actions = Row(notes, Btn(L("Сохранить", "Save"), Record, true));
        if (r != null) actions.Children.Add(Btn(L("Отмена", "Cancel"), () => { editing = null; Draw(); }));
        else if (s.Started == null) actions.Children.Add(Btn(L("Старт", "Start"), () => { s.Started = DateTime.Now; Save(); Draw(); }));
        Add(Text(r == null ? L("Закрыть карту", "Finish map") : L("Изменить карту", "Edit map"), 18, Gold),
            Row(Stack(Text(L("Карта", "Map"), 13, Muted), name), Stack(Text(L("Завершение", "End"), 13, Muted), time), Stack(Text(L("Минуты", "Minutes"), 13, Muted), mins)),
            Row(Text(L("Добыча · Exalted", "Loot · Exalted")), income, Text(L("Затраты · Exalted", "Cost · Exalted")), cost),
            Text(L("Состав добычи и заметки", "Loot and notes"), 13, Muted), actions);
        var search = Edit(filter, 200);
        Add(Row(Text(L("История", "History"), 18), search, Btn(L("Фильтр", "Filter"), () => { filter = search.Text; Draw(); })));
        var shown = runs.Where(x => (x.Name + " " + x.Notes + " " + x.End).Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
        if (shown.Count > 0) Add(Box(Text(L("Последние карты", "Recent maps") + " · " + Unit, 15, Gold), Plot(shown.Take(7).Reverse().Select(x => (x.End.ToString("HH:mm"), x.Profit / market.Rate(Unit))).ToArray())));
        if (all.Count > 0) Add(Box(Text(L("Последние сессии", "Recent sessions") + " · " + Unit, 15, Gold), Plot(all.GroupBy(x => x.Session).Take(7).Reverse().Select(g => (g.Key.ToString("dd.MM HH:mm"), g.Sum(x => x.Profit) / market.Rate(Unit))).ToArray())));
        foreach (var x in shown) Add(Box(Row(Text(x.Name, 17, Gold), Text(Money(x.Profit) + " " + Unit, 17, Mint), Btn(L("Изменить", "Edit"), () => { editing = x; Draw(); })),
            Text($"{x.End:g}   ·   {N(x.Minutes)} min    ·    {Money(x.Income)} − {Money(x.Cost)}", 14, Muted), Text(x.Notes, 14)));
    }
    void Options()
    {
        var keys = Edit(s.Keys, 240);
        var leagueButtons = Row();
        foreach (var league in leagues) leagueButtons.Children.Add(Btn(league.Value, () =>
        {
            if (reading || busy || s.League == league.Value) return;
            if (s.Started != null) { Popup(L("Сначала завершите карту", "Finish your map first")); return; }
            s.League = league.Value; market = new(); editing = null; offers = [[], [], [], [], [], []]; Save(); _ = Refresh(true);
        }, s.League == league.Value));
        Add(Box(Text(L("Лига", "League"), 18, Gold), leagueButtons,
            Row(Text(L("Прозрачность", "Opacity")), Btn("−", () => Adjust(-.05, 0)), Text($"{s.Alpha:P0}"), Btn("+", () => Adjust(.05, 0)),
                Text(L("Масштаб", "Scale")), Btn("−", () => Adjust(0, -.1)), Text($"{s.Zoom:P0}"), Btn("+", () => Adjust(0, .1)))),
            Box(Text("Ctrl + Alt", 18, Gold), Text(L("Буфер  /  OCR  /  Панель  /  Запомнить значок  /  Найти значок  /  Экспедиция  /  Ритуал  /  Тайник", "Clipboard  /  OCR  /  Panel  /  Learn icon  /  Match icon  /  Expedition  /  Ritual  /  Stash"), 14),
                Row(keys, Btn(L("Применить", "Apply"), () =>
                {
                    var k = keys.Text.ToUpperInvariant();
                    if (!Regex.IsMatch(k, "^[A-Z]( [A-Z]){7}$") || k.Split(' ').Distinct().Count() != 8) { Invalid(); return; }
                    notice = ""; s.Keys = k; BindKeys(); Save(); Draw();
                })), Text(L("Одно чтение по нажатию. OCR берёт область 1120 × 800 у курсора. Для значка выберите предмет и наведите курсор на центр иконки.", "One read per press. OCR captures 1120 × 800 around the pointer. Select an item and aim at the icon centre to learn it."), 14, Muted)));
        var local = Edit("", 205); var en = Edit("", 210);
        Add(Box(Text(L("Словарь   /   RU → EN", "Dictionary   /   RU → EN"), 16, Gold), Row(local, en, Btn(L("Сохранить", "Save"), () =>
        {
            if (local.Text.Trim() == "" || market.Find(en.Text) == null) { Invalid(); return; }
            s.Aliases[Logic.Canon(local.Text).ToLowerInvariant()] = en.Text; Save(); Popup("✓ " + en.Text);
        }))), Row(Text("NowLoot  0.2.0"), Btn(L("Проверить обновления", "Check for updates"), () => _ = Updates(true))),
            Text("This product isn't affiliated with or endorsed by Grinding Gear Games in any way.", 13, Muted));
    }
    void Adjust(double a, double z) { s.Alpha = Math.Clamp(s.Alpha + a, .45, 1); s.Zoom = Math.Clamp(s.Zoom + z, .7, 1.5); Save(); Draw(); }
}
