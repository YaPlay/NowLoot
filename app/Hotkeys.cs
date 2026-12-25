using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace NowLoot;

record Shortcut(uint Modifiers, uint Code)
{
    public string Label => ((Modifiers & 2) != 0 ? "Ctrl+" : "") + ((Modifiers & 1) != 0 ? "Alt+" : "") +
        ((Modifiers & 4) != 0 ? "Shift+" : "") + ((Modifiers & 8) != 0 ? "Win+" : "") + KeyInterop.KeyFromVirtualKey((int)Code);
}
partial class Panel
{
    readonly Dictionary<int, Shortcut> registered = [];
    string ShortcutLabel(int id) => s.Shortcuts.TryGetValue(id, out var key) ? key.Label : L("Выкл.", "Off");
    void ReleaseKeys()
    {
        foreach (var id in registered.Keys) Desktop.UnregisterHotKey(hwnd, id);
        registered.Clear();
    }
    void RegisterKeys()
    {
        foreach (var (id, key) in s.Shortcuts.Where(x => x.Key is 2 or 3))
            if (!registered.ContainsKey(id) && Desktop.RegisterHotKey(hwnd, id, key.Modifiers | 0x4000, key.Code))
                registered[id] = key;
    }
    void ShortcutEditor()
    {
        var labels = new Dictionary<int, string> { [2] = L("Оценка предметов", "Price check"), [3] = L("Открыть/скрыть окно", "Toggle window") };
        var draft = new Dictionary<int, Shortcut>(s.Shortcuts);
        var rows = Stack();
        var feedback = Text("", 14, Gold);
        void Render()
        {
            rows.Children.Clear();
            foreach (var id in labels.Keys)
            {
                var field = Edit(draft.TryGetValue(id, out var current) ? current.Label : L("Выкл.", "Off"), 155);
                field.IsReadOnly = true;
                field.GotKeyboardFocus += (_, _) => ReleaseKeys();
                void Disable() { draft.Remove(id); field.Text = L("Выкл.", "Off"); }
                field.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None) return;
                    e.Handled = true;
                    if (e.Key is Key.Delete or Key.Back) { Disable(); return; }
                    var key = e.Key == Key.System ? e.SystemKey : e.Key;
                    var mods = Keyboard.Modifiers;
                    if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
                    int code = KeyInterop.VirtualKeyFromKey(key);
                    if (code <= 0) return;
                    uint flags = (mods.HasFlag(ModifierKeys.Control) ? 2u : 0u) | (mods.HasFlag(ModifierKeys.Alt) ? 1u : 0u) | (mods.HasFlag(ModifierKeys.Shift) ? 4u : 0u) | (mods.HasFlag(ModifierKeys.Windows) ? 8u : 0u);
                    draft[id] = new(flags, (uint)code);
                    field.Text = draft[id].Label;
                };
                rows.Children.Add(Row(Text(labels[id]), field, Btn(L("Отключить", "Disable"), Disable)));
            }
        }
        Render();
        Add(Box(Text(L("Горячие клавиши", "Hotkeys"), 18, Gold),
            Text(L("Выберите поле и нажмите нужные клавиши. Delete отключает сочетание.", "Focus a field and press the desired keys. Delete disables the shortcut."), 14, Muted),
            rows, feedback, Row(Btn(L("Сохранить", "Save"), () =>
            {
                if (draft.Values.Distinct().Count() != draft.Count)
                {
                    feedback.Text = L("Одно сочетание назначено дважды.", "Duplicate shortcut."); return;
                }
                ReleaseKeys();
                var previous = s.Shortcuts;
                s.Shortcuts = new(draft);
                RegisterKeys();
                if (registered.Count != draft.Count)
                {
                    var busy = string.Join(", ", draft.Where(x => !registered.ContainsKey(x.Key)).Select(x => x.Value.Label));
                    ReleaseKeys(); s.Shortcuts = previous; RegisterKeys();
                    feedback.Text = L("Недоступно в Windows · ", "Unavailable in Windows · ") + busy; return;
                }
                Save(); Draw();
            }), Btn(L("Стандартные", "Defaults"), () => { draft = new State().Shortcuts; Render(); }))));
    }
}
