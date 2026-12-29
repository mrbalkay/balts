using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using YuzerAda.App.Services;
using YuzerAda.Core.Privacy;

namespace YuzerAda.App.Island;

/// <summary>Denetim merkezi: ses, mikrofon, parlaklık ve o an mikrofonu ya da kamerayı kullananlar.</summary>
public partial class ControlTab : UserControl, IIslandTab, ISizedTab
{
    private const double RowHeight = 40;
    private const double Chrome = 76; // Üst şerit ve kenar boşlukları.
    private const double PrivacyHeight = 38;
    private const int MaxDisplays = 4;

    private readonly IslandContext _ctx;
    private readonly SliderRow _volume, _microphone;
    private readonly List<SliderRow> _displays = [];
    private readonly TextBlock _noDisplay = new() { Text = "Bu ekranın parlaklığı bilgisayardan değiştirilemiyor", FontSize = 12, Opacity = 0.6, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };

    public ControlTab(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        _volume = new SliderRow(this, "Ses", ctx.Volume.SetLevel, ctx.Volume.ToggleMute);
        _microphone = new SliderRow(this, "Mikrofon", ctx.Microphone.SetLevel, ctx.Microphone.ToggleMute);
        Layout();
        ctx.Brightness.Changed += OnDisplays;
        Loaded += (_, _) => ctx.Brightness.Read(); // Parlaklık tuşlarla da değişmiş olabilir.
    }

    public event Action? IslandHeightChanged;

    public double IslandHeight => Chrome + RowHeight * (2 + Math.Max(1, _displays.Count)) + PrivacyHeight;

    public void Refresh()
    {
        Show(_volume, _ctx.Volume, "\uE767", "\uE74F", "Hoparlör yok");
        Show(_microphone, _ctx.Microphone, "\uE720", "\uF781", "Mikrofon yok");
        for (var i = 0; i < _displays.Count && i < _ctx.Brightness.Displays.Count; i++) _displays[i].Show(_ctx.Brightness.Displays[i].Level, "\uE706", true, "");
        var (microphone, camera) = (_ctx.Privacy.Microphone, _ctx.Privacy.Camera);
        PrivacyText.Text = PrivacyUse.Text(microphone, camera);
        PrivacyText.Opacity = microphone.Count + camera.Count > 0 ? 1 : 0.6;
        MicrophoneDot.Visibility = microphone.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        CameraDot.Visibility = camera.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void Show(SliderRow row, VolumeService service, string on, string off, string missing) =>
        row.Show(service.IsMuted ? 0 : service.Level, service.IsMuted ? off : on, service.IsAvailable, service.IsAvailable ? service.IsMuted ? "kapalı" : "" : missing);

    private void OnDisplays()
    {
        var displays = _ctx.Brightness.Displays.Take(MaxDisplays).ToList();
        if (displays.Count != _displays.Count)
        {
            _displays.Clear();
            for (var i = 0; i < displays.Count; i++)
            {
                var index = i;
                _displays.Add(new SliderRow(this, displays.Count == 1 ? "Parlaklık" : displays[i].Name, level =>
                {
                    if (index < _ctx.Brightness.Displays.Count) _ctx.Brightness.Set(_ctx.Brightness.Displays[index], level);
                }, null));
            }
            Layout();
            IslandHeightChanged?.Invoke();
        }
        Refresh();
    }

    private void Layout()
    {
        Rows.Children.Clear();
        Rows.Children.Add(_volume.View);
        Rows.Children.Add(_microphone.View);
        foreach (var row in _displays) Rows.Children.Add(row.View);
        if (_displays.Count == 0) Rows.Children.Add(new Border { Height = RowHeight, Child = Detached(_noDisplay) });
    }

    private static TextBlock Detached(TextBlock text)
    {
        if (text.Parent is Border old) old.Child = null;
        return text;
    }

    /// <summary>Simge, ad, çubuk ve yüzde.</summary>
    private sealed class SliderRow
    {
        private readonly Button _icon;
        private readonly LevelBar _bar = new() { Margin = new Thickness(10, 0, 10, 0) };
        private readonly TextBlock _value = new() { Width = 74, FontSize = 12, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

        public SliderRow(FrameworkElement host, string name, Action<double> set, Action? toggle)
        {
            _icon = new Button { Style = (Style)host.FindResource("IconButton"), Width = 32, Margin = new Thickness(0), IsHitTestVisible = toggle is not null, ToolTip = toggle is null ? null : name + ": kapat / aç" };
            AutomationProperties.SetName(_icon, toggle is null ? name : name + " kapat / aç");
            _icon.Click += (_, _) => toggle?.Invoke();
            _bar.Chosen += set;
            var label = new TextBlock { Text = name, Width = 66, FontSize = 12.5, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            DockPanel.SetDock(_icon, Dock.Left);
            DockPanel.SetDock(label, Dock.Left);
            DockPanel.SetDock(_value, Dock.Right);
            View = new DockPanel { Height = RowHeight, Children = { _icon, label, _value, _bar } };
        }

        public DockPanel View { get; }

        /// <param name="note">Doluysa yüzdenin yerine yazılır.</param>
        public void Show(double level, string glyph, bool available, string note)
        {
            _icon.Content = glyph;
            _bar.Visibility = available ? Visibility.Visible : Visibility.Hidden;
            _icon.IsEnabled = available;
            if (_bar.IsDragging) return;
            _bar.Value = level;
            _value.Text = note.Length > 0 ? note : $"%{level * 100:0}";
        }
    }
}
