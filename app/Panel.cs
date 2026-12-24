using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using System.Globalization;
namespace NowLoot;

class State
{
    public Dictionary<int, Shortcut> Shortcuts { get; set; } = new() { [2] = new(2, 83), [3] = new(2, 70) };
    public bool Ru { get; set; } = true;
    public string League { get; set; } = "";
    public string[] Units { get; set; } = ["Exalted", "Exalted", "Exalted", "Exalted", "Exalted", "Exalted"];
    public double Alpha { get; set; } = .97;
    public double Zoom { get; set; } = 1;
    public int? X { get; set; }
    public int? Y { get; set; }
    public DateTime Session { get; set; } = DateTime.Now;
    public List<Run> Runs { get; set; } = [];
    public Dictionary<string, byte[]> Icons { get; set; } = [];
    public Dictionary<string, string> Aliases { get; set; } = [];
    public List<string> Bag { get; set; } = [];
    public decimal Income { get; set; }
    public DateTime? Started { get; set; }
}
partial class Panel : Window
{
    [STAThread]
    static int Main(string[] args)
    {
        using var mutex = new System.Threading.Mutex(true, @"Local\NowLootDesktop", out var first);
        // This mostly static overlay runs alongside a GPU-heavy game.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Resources = new ResourceDictionary { Source = new Uri("/NowLoot;component/Theme.xaml", UriKind.Relative) };
        if (args.Contains("--smoke")) return Smoke(app);
        if (!first) return 0;
        return app.Run(new Panel());
    }
    readonly State s = Disk.Read<State>("state.json") ?? Disk.Read<State>("state.json.bak") ?? new();
    Market market = Disk.Read<Market>("market.json") ?? new();
    League[] leagues = Disk.Read<League[]>("leagues.json") ?? [];
    IntPtr hwnd;
    int tab;
    bool busy;
    string status = "", notice = "", update = "";
    Pick pick = new("Divine Orb");
    List<Reward>[] offers = [[], [], [], [], [], []];
    string L(string ru, string en) => s.Ru ? ru : en;
    string Unit => s.Units[tab];
    string N(decimal? n) => n == null ? L("Неизвестно", "Unknown") : n != 0 && Math.Abs(n.Value) < .0001m ? n.Value.ToString("G3") : n.Value.ToString("0.####");
    string Money(decimal? ex) => N(ex / market.Rate(Unit));
    static Brush B(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;
    const string Gold = "#F1C47C", Light = "#F4F1EA", Muted = "#A6B1C2", Mint = "#7CDEC3", Dark = "#0E1117", Card = "#191E27";
    static TextBlock Text(string t, double size = 15, string color = Light) => new() { Text = t, FontSize = size, Foreground = B(color), FontWeight = size >= 18 ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new(0, 3, 8, 4), VerticalAlignment = VerticalAlignment.Center };
    static Button Btn(string label, Action click, bool active = false)
    {
        var b = new Button { Content = label, Background = B(active ? Gold : "#272F3C"), Foreground = B(active ? Dark : Light), FontWeight = FontWeights.SemiBold, FontSize = 14 };
        b.Click += (_, _) => click(); return b;
    }
    static TextBox Edit(string text, int width = 155) => new() { Text = text, Width = width, VerticalContentAlignment = VerticalAlignment.Center };
    static WrapPanel Row(params UIElement[] items) { var r = new WrapPanel(); foreach (var i in items) r.Children.Add(i); return r; }
    static StackPanel Stack(params UIElement[] items) { var r = new StackPanel(); foreach (var i in items) r.Children.Add(i); return r; }
    static Border Box(params UIElement[] items) => new() { Child = Stack(items), Background = B(Card), CornerRadius = new(12), Padding = new(18, 13, 18, 14), Margin = new(0, 6, 0, 5), BorderBrush = B("#29313C"), BorderThickness = new(1) };
    StackPanel body = new();
    void Add(params UIElement[] items) { foreach (var i in items) body.Children.Add(i); }
    void Save() { try { Disk.Write("state.json", s); } catch (Exception e) { MessageBox.Show(e.Message, "NowLoot"); } }
    public Panel(bool test = false)
    {
        if (s.Units.Length == 5) s.Units = [.. s.Units, "Exalted"];
        Title = "NowLoot"; Width = 814; Height = 735; MinHeight = 370; MinWidth = 520; FontSize = 16; FontFamily = new("Segoe UI");
        Background = B(Dark); Topmost = true; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResizeWithGrip;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (s.League != market.League) market = new();
        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            if (test) return;
            HwndSource.FromHwnd(hwnd)!.AddHook(Hook);
            BindKeys(); Draw();
            if (s.X is int x && s.Y is int y)
            {
                var a = System.Windows.Forms.Screen.FromPoint(new(x, y)).WorkingArea;
                var p = Desktop.Fit(a, new(x, y), (int)Width, (int)Height);
                Desktop.SetWindowPos(hwnd, 0, p.X, p.Y, 0, 0, 21);
            }
        };
        Loaded += (_, _) => { if (!test) { _ = Refresh(false); _ = Updates(false); } };
        Closing += (_, _) => { if (!test) { var p = PointToScreen(new()); s.X = (int)p.X; s.Y = (int)p.Y; Save(); } };
        Draw();
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x312 && registered.ContainsKey((int)w) && AllowedForeground() && !EditingShortcut) { handled = true; _ = (int)w == 2 ? CheckPrice() : Read((int)w); }
        return 0;
    }
    async Task Refresh(bool manual)
    {
        if (busy) return;
        if (market.Items.Count > 0 && DateTime.UtcNow - market.Updated < TimeSpan.FromMinutes(manual ? 2 : 15))
        {
            status = L("Кэш", "Cache"); Draw(); return;
        }
        busy = true; status = L("Обновление…", "Updating…"); Draw();
        try
        {
            leagues = await Market.Leagues(); Disk.Write("leagues.json", leagues);
            if (s.League == "") s.League = leagues.First().Value;
            var next = await Market.Load(s.League, market);
            Disk.Write("market.json", next); market = next; status = ""; Save();
        }
        catch (Exception e) { status = L("Нет связи · ", "Offline · ") + e.Message; }
        finally { busy = false; Draw(); }
    }
    string Stamp => market.Updated == default ? "—" : market.Updated.ToLocalTime().ToString("dd.MM HH:mm");
    void Draw()
    {
        Opacity = s.Alpha;
        var head = Row(Text("◈", 29, Gold), Text("NowLoot", 26), Text("   /   POE 2      ", 13, Muted), Text(s.League, 15, Gold));
        head.Background = Brushes.Transparent;
        head.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        var bar = new DockPanel();
        var controls = Row(Btn(s.Ru ? "EN" : "RU", () => { s.Ru = !s.Ru; Save(); Draw(); }), Btn("—", () => WindowState = WindowState.Minimized), Btn("×", Close));
        DockPanel.SetDock(controls, Dock.Right); bar.Children.Add(controls); bar.Children.Add(head);
        var tabs = new[] { L("Оценка", "Price check"), L("Экспедиция ▣", "Expedition ▣"), L("Ритуал ▣", "Ritual ▣"), L("Добыча", "Loot & profit"), L("Настройки", "Settings"), L("Тайник ▣", "Stash ▣") };
        var nav = Row(tabs.Select((t, i) => Btn(t, () => { if (i is 1 or 2 or 5) { _ = Scan(i); return; } generation++; ClearLabels(); correcting = null; inputOpen = false; tab = i; notice = ""; Draw(); }, tab == i)).ToArray());
        var top = Stack(bar, nav, Row(Btn(L("Показать цену", "Check price") + " · " + ShortcutLabel(2), () => _ = CheckPrice()), Text(ShortcutLabel(3) + " · " + L("Окно", "Window"), 14, Muted)), Text(L("▣  Один снимок монитора по нажатию · анализ на компьютере", "▣  One monitor capture per press · processed locally"), 12, Muted));
        var dock = new DockPanel { Margin = new(20, 12, 16, 10), LayoutTransform = new ScaleTransform(s.Zoom, s.Zoom) };
        DockPanel.SetDock(top, Dock.Top); dock.Children.Add(top);
        var foot = Row(Btn("↻", () => _ = Refresh(true)), Text($"PoE2Scout   ·   {Stamp}   {status}", 13, Muted), Text(update, 13, Gold));
        DockPanel.SetDock(foot, Dock.Bottom); dock.Children.Add(foot);
        body = new();
        dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = new Border { Child = dock, BorderThickness = new(1), BorderBrush = B("#625037") };
        if (AllowedForeground() && !EditingShortcut && registered.Count != s.Shortcuts.Count) Add(Text(L("Недоступные сочетания · ", "Unavailable shortcuts · ") + string.Join(", ", s.Shortcuts.Where(x => !registered.ContainsKey(x.Key)).Select(x => x.Value.Label)), 15, Gold)); if (notice != "") Add(Text(notice, 14, Gold));
        if (tab != 4) Add(Row(Text(L("Валюта    ", "Display    "), 14, Muted), Row(Market.Units.Select(u => Btn(u, () => { ClearLabels(); s.Units[tab] = u; Save(); Draw(); }, u == Unit)).ToArray())));
        if (tab < 3 || tab == 5) Prices(); else if (tab == 3) Loot(); else Options();
    }
    bool reading;
    async Task Read(int mode)
    {
        if (mode >= 6) { await Scan(mode == 6 ? 1 : mode == 7 ? 2 : 5); return; }
        if (mode == 3) { ClearLabels(); if (IsVisible && WindowState != WindowState.Minimized) Hide(); else { Show(); WindowState = WindowState.Normal; Activate(); } return; }
        if (reading) return; reading = true;
        try
        {
            if (mode == 1) Accept(Clipboard.GetText());
            else
            {
                ClearLabels();
                using var bmp = Desktop.Capture(mode, out var cursor);
                if (mode == 2)
                {
                    var text = await Desktop.Recognize(bmp, s.Ru);
                    if (!Logic.ReadLines(text, market, Local).Any() && Logic.Island(text) == null)
                    {
                        try
                        {
                            var other = await Desktop.Recognize(bmp, !s.Ru);
                            if (Logic.ReadLines(other, market, Local).Any() || Logic.Island(other) != null) text = other;
                        }
                        catch (Exception error) when (error.Message.StartsWith("Windows OCR")) { }
                    }
                    Accept(text, true);
                }
                else
                {
                    using var center = mode == 5 ? bmp.Clone(new System.Drawing.Rectangle(Math.Clamp(cursor.X - 20, 0, bmp.Width - 40), Math.Clamp(cursor.Y - 20, 0, bmp.Height - 40), 40, 40), bmp.PixelFormat) : null;
                    var hash = Desktop.Fingerprint(center ?? bmp);
                    if (mode == 4)
                    {
                        if (pick.Rare || market.Find(pick.Name) == null) throw new Exception(L("Выберите предмет", "Select an item"));
                        s.Icons[pick.Name] = hash; Save(); Popup("✓ " + pick.Name);
                    }
                    else
                    {
                        var match = Desktop.Match(hash, s.Icons);
                        if (match == null)
                        {
                            var cells = await Task.Run(() => new Vision(bmp).Scan(Vision.Templates.Value));
                            var nearest = cells.FirstOrDefault(c => c.Box.Contains(cursor));
                            if (nearest != null)
                            {
                                if (nearest.Amount == null) { Popup(TitleOf(nearest.Name), Money(market.Price(new(nearest.Name))) + " " + Unit + L(" / шт.  × ?", " / ea  × ?")); return; }
                                match = nearest.Amount + "x " + nearest.Name;
                            }
                        }
                        if (match == null) Popup(L("Значок неизвестен", "Unknown icon")); else Accept(match);
                    }
                }
            }
        }
        catch (Exception e) { Popup(e.Message); }
        finally { reading = false; }
    }
    Window? tip;
    void Popup(string title, string sub = "")
    {
        tip?.Close();
        var win = tip = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.Height,
            Width = 340 * s.Zoom,
            Topmost = true,
            ShowActivated = false,
            ShowInTaskbar = false,
            Background = B(Dark),
            Opacity = s.Alpha,
            IsHitTestVisible = false,
            Content = new Border { Padding = new(14), BorderBrush = B(Gold), BorderThickness = new(1), Child = Stack(Text(title, 18 * s.Zoom, Gold), Text(sub, 16 * s.Zoom), Text($"PoE2Scout · {s.League} · {Stamp}", 12, Muted)) }
        };
        win.SourceInitialized += (_, _) => Desktop.PassThrough(new WindowInteropHelper(win).Handle); win.Show();
        var cursor = Desktop.Position; var area = Desktop.Area;
        void Place()
        {
            var dpi = VisualTreeHelper.GetDpi(win).DpiScaleX;
            var p = Desktop.Fit(area, new(cursor.X + 23, cursor.Y + 24), (int)(win.ActualWidth * dpi), (int)(win.ActualHeight * dpi));
            Desktop.SetWindowPos(new WindowInteropHelper(win).Handle, 0, p.X, p.Y, 0, 0, 21);
        }
        Place(); Place();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) => { timer.Stop(); if (win.IsVisible) win.Close(); }; timer.Start();
    }
}
