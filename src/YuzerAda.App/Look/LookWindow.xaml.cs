using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using YuzerAda.App.Themes;
using YuzerAda.Core.Look;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Look;

/// <summary>Renkleri, yazı tipini ve adanın düzenini değiştirir. Her değişiklik hemen uygulanır ve kaydedilir.</summary>
public partial class LookWindow : Window
{
    private sealed record FontChoice(string Name, string Source, FontFamily Family);

    /// <summary>Bir renk satırının ekrandaki parçaları; renk başka yoldan değişince güncellenir.</summary>
    private sealed record ColorRow(Func<string?> Get, Action<string?> Set, Button Current, TextBox Hex, StackPanel Mixer, Slider Hue, Slider Saturation, Slider Brightness);

    private static readonly string[] IslandColors = ["#000000", "#0B1730", "#0E1F18", "#2A1220", "#1B1230", "#26282D", "#F6F3EC", "#EAF2FA"];
    private static readonly string[] AccentColors = ["#7AA2FF", "#5CC8FF", "#5EE0B0", "#FFD166", "#FF9E6D", "#FF7A90", "#C39BFF", "#FFFFFF"];
    private static readonly string[] WidgetColors = ["#101F3D", "#142A20", "#33182A", "#241A3D", "#2E3036", "#FBF9F4", "#F4F9FE"];

    private static readonly (IslandTab Tab, string Name)[] TabNames =
    [
        (IslandTab.Home, "Ana"), (IslandTab.Notifications, "Bildirimler"), (IslandTab.Shelf, "Raf"), (IslandTab.Clipboard, "Pano"),
        (IslandTab.Apps, "Uygulamalar"), (IslandTab.Widgets, "Widget'lar"), (IslandTab.Tools, "Araçlar"), (IslandTab.Control, "Denetim"),
    ];

    private readonly LookSettings _look;
    private readonly Action _apply;
    private readonly Action _save;
    private readonly DispatcherTimer _applyTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly List<ColorRow> _colors = [];
    private readonly List<(Slider Slider, Func<double> Get)> _sliders = [];
    private readonly List<(CheckBox Box, Func<bool> Get)> _checks = [];
    private readonly List<FontChoice> _fonts;
    private bool _loading;

    /// <param name="look">Ayarlardaki görünüm; yerinde değiştirilir.</param>
    /// <param name="apply">Görünümü adaya ve widget'lara uygular.</param>
    public LookWindow(LookSettings look, Action apply, Action save)
    {
        (_look, _apply, _save) = (look, apply, save);
        InitializeComponent();
        // Kaydırıcı sürüklenirken onlarca değişiklik gelir; hepsi değil, sonuncusu uygulanır.
        _applyTimer.Tick += (_, _) =>
        {
            _applyTimer.Stop();
            _apply();
        };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _save();
        };
        Closed += (_, _) =>
        {
            if (_applyTimer.IsEnabled) _apply();
            _applyTimer.Stop();
            _saveTimer.Stop();
            _save();
        };

        AddColor("Ada zemini", IslandColors, () => _look.Colors.Island, c => _look.Colors = _look.Colors with { Island = c! });
        AddColor("Vurgu", AccentColors, () => _look.Colors.Accent, c => _look.Colors = _look.Colors with { Accent = c! });
        AddColor("Widget zemini", WidgetColors, () => _look.Colors.Widget, c => _look.Colors = _look.Colors with { Widget = c }, "Tema");

        AddSlider("Boyut", 80, 150, 5, () => _look.IslandScale * 100, v => _look.IslandScale = v / 100, v => $"%{v:0}");
        AddSlider("Zemin", 40, 100, 5, () => _look.IslandOpacity * 100, v => _look.IslandOpacity = v / 100, v => $"%{v:0}");
        AddSlider("Köşeler", 0, LookSettings.MaxCorners, 2, () => _look.Corners, v => _look.Corners = v, v => $"{v:0}");

        OnToggle(RainbowBox, v => _look.Rainbow = v);
        _checks.Add((RainbowBox, () => _look.Rainbow));
        AddCheck("Çalan şarkı", () => _look.ShowMedia, v => _look.ShowMedia = v);
        AddCheck("Okunmamış bildirim", () => _look.ShowUnread, v => _look.ShowUnread = v);
        AddCheck("Randevuya kalan", () => _look.ShowMeeting, v => _look.ShowMeeting = v);
        AddCheck("Duran sunucu", () => _look.ShowDown, v => _look.ShowDown = v);

        var language = XmlLanguage.GetLanguage("tr-TR");
        _fonts =
        [
            new FontChoice("Windows yazı tipi (varsayılan)", "", new FontFamily("Segoe UI Variable Text, Segoe UI")),
            .. Fonts.SystemFontFamilies.Select(f => new FontChoice(f.FamilyNames.TryGetValue(language, out var name) ? name : f.Source, f.Source, f))
                .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
        // Listenin kendi içinde kayması pencereyi de listeye kaydırmasın.
        FontList.RequestBringIntoView += (_, e) =>
        {
            if (!FontList.IsKeyboardFocusWithin) e.Handled = true;
        };
        ShowPresets();
        ShowAll();
    }

    /// <summary>Ada görünür kalsın diye ekranın adadan uzak alt köşesine yerleşir.</summary>
    public void PlaceBeside(double islandX)
    {
        var area = SystemParameters.WorkArea;
        Height = Math.Min(Height, area.Height - 32);
        Left = islandX > 0.5 ? area.Left + 16 : area.Right - Width - 16;
        Top = area.Bottom - Height - 16;
    }

    /// <summary>Ayarlardaki değerleri bütün denetimlere yazar.</summary>
    public void ShowAll()
    {
        _loading = true;
        foreach (var row in _colors) Show(row);
        foreach (var (slider, get) in _sliders) slider.Value = get();
        foreach (var (box, get) in _checks) box.IsChecked = get();
        TintBox.IsChecked = _look.Colors.TintWidgets;
        FontBox.Clear();
        ShowFonts();
        ShowTabs();
        _loading = false;
    }

    private void Changed()
    {
        if (_loading) return;
        if (!_applyTimer.IsEnabled) _applyTimer.Start();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ---- Hazır görünümler ----

    private void ShowPresets()
    {
        Presets.Children.Clear();
        foreach (var preset in LookPresets.All) Presets.Children.Add(PresetButton(preset, isOwn: false));
        foreach (var preset in _look.Saved) Presets.Children.Add(PresetButton(preset, isOwn: true));
    }

    private Button PresetButton(SavedLook preset, bool isOwn)
    {
        var island = Rgb.Parse(preset.Colors.Island) ?? Rgb.Black;
        var accent = Rgb.Parse(preset.Colors.Accent) ?? Rgb.White;
        // Adanın küçük bir örneği: zemin ve vurgu noktası.
        var sample = new Border
        {
            Width = 30, Height = 14, CornerRadius = new CornerRadius(7), Background = ThemeManager.Brush(island), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 7, 0),
            Child = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = ThemeManager.Brush(accent), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 0) },
        };
        sample.SetResourceReference(Border.BorderBrushProperty, "MutedBrush");
        var button = new Button
        {
            Style = (Style)FindResource("Cap"),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { sample, new TextBlock { Text = preset.Name, VerticalAlignment = VerticalAlignment.Center } } },
        };
        AutomationProperties.SetName(button, $"Görünüm: {preset.Name}");
        button.Click += (_, _) =>
        {
            _look.Colors = preset.Colors;
            ShowAll();
            Changed();
        };
        if (!isOwn) return button;

        button.ToolTip = "Silmek için sağ tıkla";
        var remove = new MenuItem { Header = "Sil" };
        remove.Click += (_, _) =>
        {
            _look.Saved.Remove(preset);
            ShowPresets();
            Changed();
        };
        button.ContextMenu = new ContextMenu { Items = { remove } };
        return button;
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        NameHint.Visibility = NameBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        SaveNote.Visibility = Visibility.Collapsed;
    }

    private void OnSaveLook(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var saved = _look.Save(name);
        if (saved)
        {
            NameBox.Clear();
            ShowPresets();
            Changed();
        }
        SaveNote.Text = saved ? $"“{name}” saklandı." : name.Length == 0 ? "Önce bir ad yaz." : $"En çok {LookSettings.MaxSaved} görünüm saklanır; birini sağ tıklayıp sil.";
        SaveNote.Visibility = Visibility.Visible;
    }

    // ---- Renkler ----

    /// <param name="empty">Renk seçilmediğinde yazan ad; yoksa renk zorunludur.</param>
    private void AddColor(string title, string[] choices, Func<string?> get, Action<string?> set, string? empty = null)
    {
        var line = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var label = new TextBlock { Text = title, Width = 96, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(label);

        var current = new Button { Style = (Style)FindResource("Swatch"), Width = 40, ToolTip = "Rengi karıştır" };
        AutomationProperties.SetName(current, $"{title}: rengi karıştır");
        var hex = new TextBox { Style = (Style)FindResource("FlatBox"), Width = 62, MaxLength = 7, ToolTip = "Renk kodu, örn. #1F6FD6" };
        AutomationProperties.SetName(hex, $"{title} renk kodu");
        var frame = new Border { Style = (Style)FindResource("BoxFrame"), Child = hex, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(frame, Dock.Right);
        DockPanel.SetDock(current, Dock.Right);
        line.Children.Add(frame);
        line.Children.Add(current);

        var swatches = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var mixer = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(96, 0, 0, 10) };
        Slider hue = Mix("Ton", 360), saturation = Mix("Doygunluk", 100), brightness = Mix("Parlaklık", 100);
        var row = new ColorRow(get, set, current, hex, mixer, hue, saturation, brightness);
        foreach (var slider in new[] { hue, saturation, brightness })
        {
            slider.ValueChanged += (_, _) =>
            {
                if (_loading) return;
                // Siyahta ton, gride doygunluk görünmez; ilk harekette görünür bir renkten başlanır.
                _loading = true;
                if (slider != brightness && brightness.Value == 0) brightness.Value = 35;
                if (slider == hue && saturation.Value == 0) saturation.Value = 60;
                _loading = false;
                Choose(row, Rgb.FromHsv(hue.Value, saturation.Value / 100, brightness.Value / 100).ToString(), keepMixer: true);
            };
        }

        if (empty is not null)
        {
            var none = new Button { Style = (Style)FindResource("LinkButton"), Content = empty, Padding = new Thickness(6, 2, 6, 3), Margin = new Thickness(-6, 0, 4, 0), ToolTip = "Seçili temanın rengini kullan" };
            AutomationProperties.SetName(none, $"{title}: temanın rengi");
            none.Click += (_, _) =>
            {
                Choose(row, null);
                mixer.Visibility = Visibility.Collapsed;
            };
            swatches.Children.Add(none);
        }
        foreach (var choice in choices)
        {
            var swatch = new Button { Style = (Style)FindResource("Swatch"), Background = ThemeManager.Brush(Rgb.Parse(choice)!.Value), ToolTip = choice };
            AutomationProperties.SetName(swatch, $"{title}: {choice}");
            swatch.Click += (_, _) => Choose(row, choice);
            swatches.Children.Add(swatch);
        }
        line.Children.Add(swatches);

        current.Click += (_, _) =>
        {
            mixer.Visibility = mixer.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            // Renk seçilmemişse temanın renginden başlanır.
            if (get() is null && TryFindResource("PanelColor") is Color theme) ShowMix(row, new Rgb(theme.R, theme.G, theme.B));
        };
        hex.TextChanged += (_, _) =>
        {
            // Yarım yazılmış kod uygulanmaz; "#123" üç haneli kod sayılıp yazmayı bölmesin diye altı hane beklenir.
            if (_loading || hex.Text.Trim().TrimStart('#').Length != 6 || Rgb.Parse(hex.Text) is not { } color) return;
            Choose(row, color.ToString(), keepText: true);
        };
        hex.LostKeyboardFocus += (_, _) =>
        {
            if (Rgb.Parse(hex.Text) is { } color && color.ToString() != get()) Choose(row, color.ToString());
            else ShowText(row);
        };
        _colors.Add(row);
        ColorRows.Children.Add(line);
        ColorRows.Children.Add(mixer);

        Slider Mix(string name, double maximum)
        {
            var slider = new Slider { Maximum = maximum, SmallChange = 1, LargeChange = maximum / 12, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(slider, $"{title}: {name}");
            var text = new TextBlock { Text = name, Width = 74, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            mixer.Children.Add(new DockPanel { Margin = new Thickness(0, 2, 0, 2), Children = { text, slider } });
            return slider;
        }
    }

    private void Choose(ColorRow row, string? color, bool keepText = false, bool keepMixer = false)
    {
        row.Set(color);
        var loading = _loading;
        _loading = true;
        Show(row, keepText, keepMixer);
        _loading = loading;
        Changed();
    }

    private void Show(ColorRow row, bool keepText = false, bool keepMixer = false)
    {
        if (Rgb.Parse(row.Get()) is { } color) row.Current.Background = ThemeManager.Brush(color);
        else row.Current.SetResourceReference(BackgroundProperty, "PanelBrush");
        if (!keepText) ShowText(row);
        // Karıştırırken kaydırıcılar geri yazılmaz: siyahta tonun, gride doygunluğun karşılığı yoktur ve sıfırlanırlardı.
        if (!keepMixer) ShowMix(row, Rgb.Parse(row.Get()) ?? Rgb.Black);
    }

    private void ShowMix(ColorRow row, Rgb color)
    {
        var loading = _loading;
        _loading = true;
        var (h, s, v) = color.ToHsv();
        (row.Hue.Value, row.Saturation.Value, row.Brightness.Value) = (h, s * 100, v * 100);
        _loading = loading;
    }

    private static void ShowText(ColorRow row) => row.Hex.Text = row.Get() ?? "";

    private void OnTint(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _look.Colors = _look.Colors with { TintWidgets = TintBox.IsChecked == true };
        Changed();
    }

    // ---- Yazı tipi ----

    private void ShowFonts()
    {
        var loading = _loading;
        _loading = true;
        var text = FontBox.Text.Trim();
        FontList.ItemsSource = text.Length == 0 ? _fonts : _fonts.Where(f => f.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        var selected = _fonts.Find(f => f.Source == _look.Font);
        FontList.SelectedItem = selected;
        if (text.Length == 0 && selected is not null) FontList.ScrollIntoView(selected);
        _loading = loading;
    }

    private void OnFontSearch(object sender, TextChangedEventArgs e)
    {
        FontHint.Visibility = FontBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_loading) ShowFonts();
    }

    private void OnFont(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || FontList.SelectedItem is not FontChoice font) return;
        _look.Font = font.Source;
        Changed();
    }

    // ---- Ada ----

    private void AddSlider(string title, double minimum, double maximum, double step, Func<double> get, Action<double> set, Func<double, string> text)
    {
        var value = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(value, Dock.Right);
        var slider = new Slider
        {
            Minimum = minimum, Maximum = maximum, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 2,
            IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(slider, $"Ada: {title}");
        slider.ValueChanged += (_, _) =>
        {
            value.Text = text(slider.Value);
            if (_loading) return;
            set(slider.Value);
            Changed();
        };
        value.Text = text(slider.Value);
        var label = new TextBlock { Text = title, Width = 96, VerticalAlignment = VerticalAlignment.Center };
        Sliders.Children.Add(new DockPanel { Margin = new Thickness(0, 3, 0, 3), Children = { label, value, slider } });
        _sliders.Add((slider, get));
    }

    private void AddCheck(string title, Func<bool> get, Action<bool> set)
    {
        var box = new CheckBox { Content = title, Width = 190 };
        OnToggle(box, set);
        CompactItems.Children.Add(box);
        _checks.Add((box, get));
    }

    /// <summary>Click değil: ekran okuyucu kutuyu tıklamadan işaretler.</summary>
    private void OnToggle(CheckBox box, Action<bool> set)
    {
        box.Checked += (_, _) => Set(true);
        box.Unchecked += (_, _) => Set(false);

        void Set(bool value)
        {
            if (_loading) return;
            set(value);
            Changed();
        }
    }

    private void ShowTabs()
    {
        TabRows.Children.Clear();
        for (var i = 0; i < _look.Tabs.Count; i++)
        {
            var tab = _look.Tabs[i];
            var name = TabNames.First(t => t.Tab == tab.Tab).Name;
            var isHome = tab.Tab == IslandTab.Home;
            var box = new CheckBox { Content = name, IsChecked = tab.Visible, IsEnabled = !isHome, ToolTip = isHome ? "Ana sekme gizlenemez" : null, VerticalAlignment = VerticalAlignment.Center };
            ToolTipService.SetShowOnDisabled(box, true);
            AutomationProperties.SetName(box, $"Sekme: {name}");
            OnToggle(box, isVisible => tab.Visible = isVisible);
            var down = MoveButton(tab.Tab, name, 1, i < _look.Tabs.Count - 1);
            var up = MoveButton(tab.Tab, name, -1, i > 0);
            TabRows.Children.Add(new DockPanel { Height = 30, Children = { down, up, box } });
        }
    }

    private Button MoveButton(IslandTab tab, string name, int by, bool enabled)
    {
        var button = new Button
        {
            Style = (Style)FindResource("Cap"), Width = 28, Height = 24, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0), IsEnabled = enabled,
            Content = new TextBlock { Text = by < 0 ? "\uE70E" : "\uE70D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10 }, ToolTip = by < 0 ? "Öne al" : "Geriye al",
        };
        AutomationProperties.SetName(button, by < 0 ? $"{name}: öne al" : $"{name}: geriye al");
        DockPanel.SetDock(button, Dock.Right);
        button.Click += (_, _) =>
        {
            if (!_look.Move(tab, by)) return;
            var hadFocus = button.IsKeyboardFocused;
            ShowTabs();
            Changed();
            if (!hadFocus) return;
            // Satırlar yeniden kuruldu; klavyeyle taşıyan aynı düğmeden sürdürsün. Satırda önce geriye, sonra öne düğmesi durur.
            var row = (DockPanel)TabRows.Children[_look.Tabs.FindIndex(t => t.Tab == tab)];
            var (same, other) = by > 0 ? (row.Children[0], row.Children[1]) : (row.Children[1], row.Children[0]);
            (same.IsEnabled ? same : other).Focus();
        };
        return button;
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        _look.Reset();
        ShowAll();
        Changed();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }
}
