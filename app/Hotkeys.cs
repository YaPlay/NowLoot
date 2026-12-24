using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace NowLoot;

record Shortcut(uint Modifiers, uint Code)
{
    public string Label => ((Modifiers & 2) != 0 ? "Ctrl+" : "") + ((Modifiers & 1) != 0 ? "Alt+" : "") +
        ((Modifiers & 4) != 0 ? "Shift+" : "") + KeyInterop.KeyFromVirtualKey((int)Code);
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
        foreach (var (id, key) in s.Shortcuts)
            if (!registered.ContainsKey(id) && Desktop.RegisterHotKey(hwnd, id, key.Modifiers | 0x4000, key.Code))
                registered[id] = key;
    }
    void ShortcutEditor()
    {
        string[] labels = [L("Из буфера","Clipboard"), L("Оценка","Price check"), L("Окно","Toggle window"),
            L("Запомнить значок","Learn icon"), L("Проверить значок","Match icon"),
            L("Экспедиция","Expedition"), L("Ритуал","Ritual"), L("Тайник","Stash")];
        var draft = new Dictionary<int, Shortcut>(s.Shortcuts);
        var rows = Stack();
        var feedback = Text("", 14, Gold);
        void Render()
        {
            rows.Children.Clear();
            for (int i = 1; i <= labels.Length; i++)
            {
                int id = i;
                var field = Edit(draft.TryGetValue(id, out var current) ? current.Label : L("Выкл.", "Off"), 155);
                field.IsReadOnly = true;
                field.GotKeyboardFocus += (_, _) => ReleaseKeys();
                void Disable() { draft.Remove(id); field.Text = L("Выкл.", "Off"); }
                field.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key == Key.Tab) return;
                    e.Handled = true;
                    if (e.Key is Key.Delete or Key.Back) { Disable(); return; }
                    var key = e.Key == Key.System ? e.SystemKey : e.Key;
                    var mods = Keyboard.Modifiers;
                    if (mods == ModifierKeys.None || mods.HasFlag(ModifierKeys.Windows) ||
                       !(key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.F1 and <= Key.F12)) return;
                    uint flags = (mods.HasFlag(ModifierKeys.Control) ? 2u : 0u) | (mods.HasFlag(ModifierKeys.Alt) ? 1u : 0u) | (mods.HasFlag(ModifierKeys.Shift) ? 4u : 0u);
                    draft[id] = new(flags, (uint)KeyInterop.VirtualKeyFromKey(key));
                    field.Text = draft[id].Label;
                };
                rows.Children.Add(Row(Text(labels[id - 1]), field, Btn(L("Отключить", "Disable"), Disable)));
            }
        }
        Render();
        Add(Box(Text(L("Горячие клавиши", "Hotkeys"), 18, Gold),
            Text(L("Выберите поле и нажмите Ctrl, Alt или Shift вместе с буквой, цифрой или F1–F12.", "Focus a field and press Ctrl, Alt or Shift with a letter, digit or F1–F12."), 14, Muted),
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
