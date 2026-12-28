using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using YuzerAda.App.Interop;
using YuzerAda.App.Services;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Palette;

/// <summary>Listede bir satır. Item boşsa yazılan komutun ("10 dk", "ping sunucu") satırıdır.</summary>
internal sealed record PaletteRow(string Glyph, string Title, string Subtitle, string Hotkey, PaletteItem? Item);

/// <summary>
/// Kısayolla açılan arama kutusu: birkaç harf, Enter. Her açılışta yeniden kurulur ve kapanınca geriye bir şey kalmaz;
/// kapalıyken bellek tutmaz.
/// </summary>
public partial class PaletteWindow : Window
{
    private const int MaxRows = 8;
    private const double TopRatio = 0.22;
    private const string TypedGlyph = "\uE768";

    private readonly IReadOnlyList<PaletteItem> _items;
    private readonly IReadOnlyList<string> _recent;
    private readonly Func<string, string> _hotkeyText;
    private readonly Action<PaletteItem> _runItem;
    private readonly Action<PaletteInput> _runInput;
    private PaletteInput _input = new PaletteInput.Search("");
    private MonitorInfo? _monitor;
    private PaletteRow? _pressed;
    private nint _previous;
    private bool _wasActive;
    private bool _closing;

    /// <param name="items">Açılmadan hemen önce derlenmiş katalog (PaletteCatalog.Build).</param>
    /// <param name="recent">Son kullanılanlar; burada yalnızca okunur, kullanımı çağıran kaydeder.</param>
    /// <param name="hotkeyText">Kimliğe bağlı kısayolun yazısı; yoksa boş.</param>
    /// <param name="runItem">Pencere kapandıktan sonra çağrılır.</param>
    /// <param name="runInput">Pencere kapandıktan sonra çağrılır.</param>
    /// <param name="initialText">Kutuya hazır yazılan metin ("not: " gibi); imleç sonunda durur.</param>
    public PaletteWindow(IReadOnlyList<PaletteItem> items, IReadOnlyList<string> recent, Func<string, string> hotkeyText,
        Action<PaletteItem> runItem, Action<PaletteInput> runInput, string initialText = "")
    {
        (_items, _recent, _hotkeyText, _runItem, _runInput) = (items, recent, hotkeyText, runItem, runInput);
        InitializeComponent();
        Query.Text = initialText;
        Query.CaretIndex = initialText.Length;
        Query.TextChanged += (_, _) => Render();
        // Pencere etkinleşince klavye buraya gelir; sonradan tıklanarak etkinleşse bile.
        FocusManager.SetFocusedElement(this, Query);
        Render();
    }

    private nint Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Verilen ekranın çalışma alanında yatayda ortalı, üstten %22 aşağıda açar ve klavyeyi alır.</summary>
    public void ShowOn(MonitorInfo? monitor)
    {
        if (_closing || IsVisible) return;
        _monitor = monitor;
        _previous = NativeMethods.GetForegroundWindow();
        Show();
        // Gösterilirken başka yere tıklandıysa pencere çoktan kapanmıştır.
        if (_closing) return;
        // Arka plandaki bir uygulamanın penceresi kendiliğinden öne geçmeyebilir; kısayol tuşu bu hakkı verir.
        Activate();
        NativeMethods.SetForegroundWindow(Handle);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.AddExStyle(Handle, NativeMethods.WS_EX_TOOLWINDOW);
        // Görünmeden önce: yanlış ekranda bir an belirip sıçramasın.
        Place();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Place);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Keyboard.Focus(Query);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _wasActive = true;
        Keyboard.Focus(Query);
    }

    /// <summary>
    /// Başka yere tıklanınca kapanır. Windows pencereyi öne almadıysa hiç etkinleşmeden de bu olay gelebilir;
    /// o durumda açık kalır ki kullanıcı tıklayıp kullanabilsin.
    /// </summary>
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (_wasActive) CloseOnce(restoreFocus: false);
    }

    /// <summary>Alt+F4 veya dışarıdan Close: kapanırken gelen Deactivated ikinci kez kapatmaya kalkmasın.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        _closing |= !e.Cancel;
    }

    /// <summary>
    /// Fiziksel pikselle yerleştirir. İlk taşıma pencereyi hedef ekranın ölçeğine geçirir (WPF o sırada boyutu ve yeri
    /// değiştirir); gerçek genişlik ancak ondan sonra okunabilir. Yükseklik içerikle aşağı doğru büyür, üst kenar sabittir.
    /// </summary>
    private void Place()
    {
        if (_closing || Handle == 0) return;
        var (area, scale) = _monitor is { } m ? (m.WorkArea, m.Scale) : PrimaryWorkArea();
        var y = area.Y + area.Height * TopRatio;
        NativeMethods.MoveWindow(Handle, Centered(Width * scale), y);
        if (NativeMethods.GetWindowRect(Handle, out var r)) NativeMethods.MoveWindow(Handle, Centered(r.Right - r.Left), y);

        double Centered(double width) => Math.Max(area.X, area.X + (area.Width - width) / 2);
    }

    /// <summary>
    /// Hiç ekran bulunamadıysa ana ekran. SystemParameters sistem ölçeğine bölünmüş değer verir;
    /// aynı ölçekle çarpılarak fiziksel piksele geri çevrilir.
    /// </summary>
    private static (Box Area, double Scale) PrimaryWorkArea()
    {
        var (area, scale) = (SystemParameters.WorkArea, GetDpiForSystem() / 96.0);
        return (new Box(area.X * scale, area.Y * scale, area.Width * scale, area.Height * scale), scale);
    }

    private void Render()
    {
        var text = Query.Text;
        _input = PaletteParser.Parse(text);
        List<PaletteRow> rows = [];
        var typed = _input is not PaletteInput.Search;
        foreach (var item in PaletteSearch.Find(_items, text, _recent, typed ? MaxRows - 1 : MaxRows))
            rows.Add(new(Glyph(item.Kind), item.Title, item.Subtitle, _hotkeyText(item.Id), item));
        if (typed)
        {
            // "dns önb" hem bir DNS sorgusudur hem hazır komutun adının başıdır; adı yazılan komut öne geçer.
            var named = _input is PaletteInput.Net && rows is [{ Item: { } first }, ..] && PaletteSearch.StartsTitle(first, text);
            rows.Insert(named ? 1 : 0, new(TypedGlyph, PaletteParser.Describe(_input), "Enter ile çalıştır", "", null));
        }

        _pressed = null;
        Results.ItemsSource = rows;
        Results.SelectedIndex = rows.Count > 0 ? 0 : -1;
        Results.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        // Yazım ipucu ("port sunucu:80,443") sonuç varken de altta durur.
        var hint = PaletteParser.Hint(text);
        Empty.Visibility = rows.Count > 0 && hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Empty.Text = hint.Length > 0 ? hint : "Sonuç yok";
        Hint.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string Glyph(PaletteKind kind) => kind switch
    {
        PaletteKind.Action => "\uE945",
        PaletteKind.Command => "\uE756",
        PaletteKind.App => "\uE71D",
        PaletteKind.Monitor => "\uE968",
        PaletteKind.Snippet => "\uE8C8",
        PaletteKind.Remote => "\uE8AF",
        PaletteKind.Wake => "\uE7E8",
        _ => "\uE70B",
    };

    private void OnQueryKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down: Move(1); break;
            case Key.Up: Move(-1); break;
            case Key.Enter: Run(Results.SelectedItem as PaletteRow); break;
            case Key.Escape: CloseOnce(restoreFocus: true); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Sondan sonra başa, baştan önce sona döner.</summary>
    private void Move(int step)
    {
        var count = Results.Items.Count;
        if (count > 0) Results.SelectedIndex = (Math.Max(Results.SelectedIndex, 0) + step + count) % count;
    }

    private void OnRowPressed(object sender, MouseButtonEventArgs e) => _pressed = RowAt(e);

    /// <summary>Basılıp listenin dışında bırakılan tıklama yarım kalır; sonra başka yerde başlayan bir tıklama onu tamamlamasın.</summary>
    private void OnRowsLeft(object sender, MouseEventArgs e) => _pressed = null;

    /// <summary>Yalnızca aynı satırda basılıp bırakılan tıklama sayılır; başka yerde başlayan tıklama komut çalıştırmasın.</summary>
    private void OnRowReleased(object sender, MouseButtonEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        if (pressed is not null && ReferenceEquals(pressed, RowAt(e))) Run(pressed);
    }

    private PaletteRow? RowAt(MouseButtonEventArgs e) =>
        e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { DataContext: PaletteRow row }
            ? row
            : null;

    /// <summary>
    /// Önce pencere kapanır, iş ondan sonra başlar: odak önceki pencereye dönmüş olur ve komutun açtığı program
    /// onun üstüne gelir, kapanmakta olan paletin altında kalmaz.
    /// </summary>
    private void Run(PaletteRow? row)
    {
        if (row is null || _closing) return;
        // "Not ekle…" yeni pencere açmaz; kutuya ön eki yazar ve devamını bekler.
        if (row.Item?.Id is "note" or "todo")
        {
            SetText(row.Item.Id == "note" ? "not: " : "yap: ");
            return;
        }
        var input = _input;
        Action run = row.Item is { } item ? () => _runItem(item) : () => _runInput(input);
        CloseOnce(restoreFocus: true);
        Dispatcher.BeginInvoke(run, DispatcherPriority.Background);
    }

    /// <summary>Kısayola yeniden basıldı: Esc gibi kapanır.</summary>
    public void Dismiss() => CloseOnce(restoreFocus: true);

    public void SetText(string text)
    {
        Query.Text = text;
        Query.CaretIndex = text.Length;
    }

    /// <summary>Kapanırken Deactivated yeniden gelir; o sırada ikinci Close çağrısı hata fırlatır.</summary>
    private void CloseOnce(bool restoreFocus)
    {
        if (_closing) return;
        _closing = true;
        // Windows kapanan pencerenin yerine kendi seçtiğini öne alır; bu bazen bir widget olur. Odak geldiği pencereye dönsün.
        // Klavye istemeyen pencereye (ada) geri verilmez.
        if (restoreFocus && IsActive && _previous != 0 && _previous != Handle && NativeMethods.IsWindowVisible(_previous) &&
            (NativeMethods.GetWindowLongPtr(_previous, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_NOACTIVATE) == 0)
        {
            NativeMethods.SetForegroundWindow(_previous);
        }
        Close();
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
