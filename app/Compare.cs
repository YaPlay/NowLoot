using System.Windows;
using System.Windows.Controls;
namespace NowLoot;

partial class Panel
{
    bool perThousand; bool inputOpen; Reward? correcting;
    void Compare()
    {
        var list = offers[tab];
        bool ratio = tab == 2 && perThousand;
        decimal? Score(Reward r) => r.CountKnown ? Logic.Score(market, r, ratio) : null;
        var best = list.Max(Score);
        var known = list.Where(x => Score(x) != null).ToList();
        string headline = tab switch { 1 => L("Экспедиция · лучшая награда", "Expedition · best reward"), 2 => L("Ритуал · лучший вариант", "Ritual · best option"), _ => L("Тайник · частичная сумма", "Stash · partial total") };
        var total = tab == 5 ? (known.Count == 0 ? null : known.Sum(Known)) : best;
        var tools = Row(Btn(L("▣ Повторить", "▣ Rescan"), () => _ = Scan(tab)), Btn(L("Очистить", "Clear"), () => { ClearLabels(); list.Clear(); correcting = null; inputOpen = false; island = clue = notice = ""; remnantLines = []; Draw(); }));
        tools.Children.Add(Btn(inputOpen ? L("Свернуть", "Collapse") : L("+ Добавить", "+ Add"), () => { inputOpen = !inputOpen; correcting = null; Draw(); })); if (tab == 2) tools.Children.Add(Btn(ratio ? L("За 1 000 дани", "Per 1,000 Tribute") : L("По стоимости", "By value"), () => { ClearLabels(); perThousand = !perThousand; Draw(); }, ratio));
        Add(Box(Row(Text(headline, 18), Text(Money(total) + " " + Unit + (ratio ? " / 1k" : ""), 22, Gold)), Row(Text($"{known.Count} / {list.Count}  " + L("оценено", "priced"), 14, Muted), tools)));
        if (list.Count == 0) return;
        double w = Math.Max(155, Math.Min(344, (ActualWidth > 0 ? ActualWidth : Width) / s.Zoom - 480));
        TextBlock Col(string text, double width, string color = Light) => new() { Width = width, Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = B(color), FontSize = 15, Margin = new(0, 5, 0, 6) };
        Add(Row(Col(L("Предмет", "Item"), w, Muted), Col("×", 48, Muted), Col(tab == 2 ? L("Дань", "Tribute") : tab == 1 ? L("Шанс", "Odds") : L("За шт.", "Each"), 92, Muted), Col(ratio ? "/ 1000" : Unit, 100, Muted)));
        foreach (var r in list.OrderByDescending(Score))
        {
            var value = Score(r);
            bool top = value != null && value == best;
            var title = (r.Approximate ? "≈ " : "") + (top ? "◆  " : "") + (r.Pick.Name == "" ? L("Неизвестный предмет", "Unknown item") : TitleOf(r.Pick.Name));
            if (r.Route != "") title += "  ·  " + r.Route;
            var price = Money(value);
            if (value == null) price = L("Нет данных", "No data"); else price = Brief(value / market.Rate(Unit));
            var col = tab switch { 1 => N(r.Chance) + "%", 2 => r.Pick.Tribute?.ToString() ?? "—", _ => Brief(market.Price(r.Pick) / r.Pick.Count / market.Rate(Unit)) };
            var row = Row(Col(title, w, top ? Gold : Light), Col(r.CountKnown ? r.Pick.Count.ToString() : "?", 48), Col(col, 92, Muted), Col(price, 100, top ? Mint : Light),
                Btn("↗", () => { ClearLabels(); pick = r.Pick; tab = 0; notice = ""; Draw(); }),
                Btn("✎", () => { pick = r.Pick; correcting = r; inputOpen = true; ClearLabels(); Draw(); }), Btn("×", () => { ClearLabels(); list.Remove(r); Draw(); }));
            Add(row);
            if (tab == 1 && r.Cost != 0 || tab == 2 && ratio) Add(Text(L("Стопка ", "Stack ") + (r.CountKnown ? Money(market.Price(r.Pick)) : "?") + " " + Unit + (tab == 1 ? "    − " + Money(r.Cost) + " " + Unit : ""), 13, Muted));
        }
    }
}
