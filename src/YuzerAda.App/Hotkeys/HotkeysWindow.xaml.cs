using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Hotkeys;

namespace YuzerAda.App.Hotkeys;

/// <summary>Kısayol bağlanabilen bir eylem. Id boşsa satır bölüm başlığıdır; Default saklanan biçimdedir ("Ctrl+Alt+Space", yoksa "").</summary>
public sealed record HotkeyRow(string Id, string Title, string Default);

/// <summary>
/// Genel kısayolları düzenler. Ada klavye almadığı için ayrı penceredir. Kayıt sürerken kısayollar askıdadır;
/// yoksa basılan birleşim bu pencereye ulaşmadan kendi eylemini çalıştırırdı.
/// </summary>
public partial class HotkeysWindow : Window
{
    private sealed record RowView(HotkeyRow Row, Button Cap, Button Clear, TextBlock Note);

    private readonly Dictionary<string, string> _stored;
    private readonly IReadOnlyList<HotkeyRow> _rows;
    private readonly GlobalHotkeys _hotkeys;
    private readonly Func<IReadOnlyList<string>> _changed;
    private readonly (string Id, string Default)[] _known;
    private readonly List<RowView> _views = [];
    private HashSet<string> _failed;
    private RowView? _recording;
    private bool _swallowRepeats;

    /// <param name="stored">Ayarlardaki kısayollar; yerinde değiştirilir.</param>
    /// <param name="rows">Görünme sırasıyla eylemler ve bölüm başlıkları.</param>
    /// <param name="changed">Ayarları kaydedip kısayolları yeniden uygular; kaydedilemeyenlerin kimliklerini döndürür.</param>
    public HotkeysWindow(Dictionary<string, string> stored, IReadOnlyList<HotkeyRow> rows, GlobalHotkeys hotkeys, Func<IReadOnlyList<string>> changed)
    {
        (_stored, _rows, _hotkeys, _changed) = (stored, rows, hotkeys, changed);
        _known = [.. rows.Where(r => r.Id.Length > 0).Select(r => (r.Id, r.Default))];
        // Pencere açılırken hiçbir şey kaydedilmez; çalışmayan kısayollar yine de baştan işaretlensin diye yoklanır.
        _failed = [.. HotkeyMap.Effective(stored, _known).Where(b => !hotkeys.CanRegister(b.Gesture)).Select(b => b.Id)];
        InitializeComponent();
        foreach (var row in rows) Rows.Children.Add(row.Id.Length == 0 ? Header(row.Title) : Line(row));
        Refresh();
    }

    private static TextBlock Header(string title)
    {
        var header = new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) };
        header.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        return header;
    }

    private Grid Line(HotkeyRow row)
    {
        var title = new TextBlock { Text = row.Title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var cap = new Button { Style = (Style)FindResource("KeyCap") };
        var clear = new Button { Style = (Style)FindResource("CapClear"), Content = "\uE711" };
        var note = new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 2, 0, 0) };
        note.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
        AutomationProperties.SetName(cap, $"{row.Title} kısayolu");
        AutomationProperties.SetName(clear, $"{row.Title} kısayolunu kaldır");

        var view = new RowView(row, cap, clear, note);
        cap.Click += (_, _) => Record(view);
        clear.Click += (_, _) => Assign(view, null);
        _views.Add(view);

        var keys = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 4, 0, 4), Children = { cap, note } };
        Grid.SetColumn(keys, 1);
        Grid.SetColumn(clear, 2);
        return new Grid
        {
            MinHeight = 34,
            ColumnDefinitions = { new(), new() { Width = GridLength.Auto }, new() { Width = new GridLength(28) } },
            Children = { title, keys, clear },
        };
    }

    private void Refresh()
    {
        // Aynı birleşim iki eyleme düşmüşse (elle düzenlenmiş ayar, sonradan eklenen varsayılan) yalnızca ilki çalışır.
        var owners = HotkeyMap.Effective(_stored, _known).ToDictionary(b => b.Gesture, b => b.Id);
        foreach (var view in _views)
        {
            var id = view.Row.Id;
            var gesture = HotkeyMap.Resolve(_stored, id, view.Row.Default);
            var recording = view == _recording;
            var text = recording ? "Tuşlara bas…" : gesture?.Display(GlobalHotkeys.KeyName) ?? "Yok";
            view.Cap.Content = text;
            view.Cap.SetResourceReference(ForegroundProperty, recording ? "AccentBrush" : gesture is null ? "MutedBrush" : "TextBrush");
            // Düğmenin adı sabittir; ekran okuyucu geçerli kısayolu yardım metninden okur.
            AutomationProperties.SetHelpText(view.Cap, text);
            view.Clear.Visibility = gesture is null ? Visibility.Collapsed : Visibility.Visible;
            view.Note.Text = recording || gesture is not { } g ? ""
                : _failed.Contains(id) ? "başka bir program kullanıyor"
                : owners.TryGetValue(g, out var owner) && owner != id ? $"“{TitleOf(owner)}” ile aynı"
                : "";
            view.Note.Visibility = view.Note.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private string TitleOf(string id) => _rows.First(r => r.Id == id).Title;

    private void Say(string text, bool error = true)
    {
        Status.Text = text;
        Status.SetResourceReference(TextBlock.ForegroundProperty, error ? "DangerBrush" : "WarnBrush");
        Status.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (text.Length > 0) UIElementAutomationPeer.FromElement(Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void Record(RowView view)
    {
        if (_recording == view) return; // Çift tıklama kaydı başlatıp hemen bitirmesin.
        _recording = view;
        Say("");
        Refresh();
        // Tuşlar yalnızca etkin pencereye gelir. Düğme ekran okuyucuyla, pencere arkadayken de çalıştırılabilir ve Windows
        // öne gelmeyi reddedebilir; o durumda kısayollar askıya alınmaz, yoksa pencereye dönülene kadar hiçbiri çalışmazdı.
        if (IsActive) _hotkeys.Suspend();
        else Activate();
    }

    /// <summary>Kısayollar yalnızca pencere etkinken ve kayıt sürerken askıdadır; etkinliği yitirince <see cref="Stop"/> geri verir.</summary>
    private void OnActivated(object? sender, EventArgs e)
    {
        if (_recording is not null) _hotkeys.Suspend();
    }

    /// <summary>Her Suspend'in karşılığı burada verilir; pencere kayıt sürerken kapansa bile kısayollar geri gelir.</summary>
    private void Stop()
    {
        if (_recording is null) return;
        _recording = null;
        // Birleşim basılı tutulursa yinelenen Boşluk/Enter odaktaki düğmeye tıklayıp kaydı yeniden başlatırdı.
        _swallowRepeats = true;
        _hotkeys.Resume();
    }

    private void Assign(RowView view, HotkeyGesture? gesture)
    {
        Stop();
        HotkeyMap.Assign(_stored, view.Row.Id, gesture, view.Row.Default);
        Say(gesture?.Warning ?? "", error: false);
        Changed();
    }

    /// <summary>Çağıran önce kaydı durdurur; kısayollar askıdayken uygulansa Windows'a kaydedilmezdi.</summary>
    private void Changed()
    {
        try
        {
            _failed = [.. _changed()];
        }
        catch (Exception e)
        {
            Log.Error("Kısayollar uygulanamadı", e);
            Say("Kısayollar uygulanamadı.");
        }
        Refresh();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        // Basılı tutulan tuşun yinelemeleri yeni bir basış sayılmaz.
        if (e.IsRepeat && (_swallowRepeats || _recording is not null))
        {
            e.Handled = true;
            return;
        }
        _swallowRepeats = false;
        if (_recording is not { } view)
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
            return;
        }

        e.Handled = true;
        var key = RealKey(e);
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;

        var modifiers = Held();
        if (modifiers == HotkeyModifiers.Alt && key is Key.F4)
        {
            e.Handled = false; // Kısayol olamaz; pencereyi kapatmak isteyen kapatabilsin.
            return;
        }
        if (modifiers == HotkeyModifiers.None && key is Key.Escape)
        {
            Stop();
            Say("");
            Refresh();
            return;
        }
        if (modifiers == HotkeyModifiers.None && key is Key.Back or Key.Delete)
        {
            Assign(view, null);
            return;
        }
        Take(view, modifiers, key);
    }

    /// <summary>Windows PrintScreen için "basıldı" iletisi göndermez; tuş yalnızca bırakılırken görülür.</summary>
    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (_recording is not { } view || RealKey(e) != Key.Snapshot) return;
        e.Handled = true;
        Take(view, Held(), Key.Snapshot);
    }

    /// <summary>Alt ile basılan tuş "System", ölü tuş (Türkçe klavyede AltGr+Ş gibi) "DeadCharProcessed" olarak gelir; asıl tuş ayrı alandadır.</summary>
    private static Key RealKey(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key,
    };

    private static HotkeyModifiers Held()
    {
        var held = Keyboard.Modifiers;
        return (held.HasFlag(ModifierKeys.Control) ? HotkeyModifiers.Control : 0)
            | (held.HasFlag(ModifierKeys.Alt) ? HotkeyModifiers.Alt : 0)
            | (held.HasFlag(ModifierKeys.Shift) ? HotkeyModifiers.Shift : 0)
            | (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin) ? HotkeyModifiers.Win : 0);
    }

    private void Take(RowView view, HotkeyModifiers modifiers, Key key)
    {
        var gesture = new HotkeyGesture(modifiers, KeyInterop.VirtualKeyFromKey(key));
        if (!gesture.IsValid) Say("Bu birleşim kullanılamaz. Ctrl, Alt veya Win ile birlikte bir tuşa bas.");
        else if (HotkeyMap.Conflict(_stored, _known, view.Row.Id, gesture) is { } other) Say($"Bu kısayol “{TitleOf(other)}” için kullanılıyor.");
        else if (!_hotkeys.CanRegister(gesture)) Say("Bu kısayolu başka bir program kullanıyor.");
        else Assign(view, gesture);
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        Stop();
        _stored.Clear();
        Say("");
        Changed();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_recording is null) return;
        Stop();
        Say("");
        Refresh();
    }

    private void OnClosed(object? sender, EventArgs e) => Stop();

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
