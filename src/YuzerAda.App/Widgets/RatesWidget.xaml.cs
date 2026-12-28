using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.Core.Display;
using YuzerAda.Core.Markets;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Widgets;

/// <summary>TCMB döviz satış kurları ve uluslararası fiyattan hesaplanan altın.</summary>
public partial class RatesWidget : UserControl
{
    private static readonly TimeSpan Normal = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(3);

    // Ada her açıldığında yeniden indirilmesin diye uygulama boyunca yaşar.
    private static RatesClient? _client;
    private static long? _askedAt;
    private static bool _isComplete;
    private static bool _askedGold;
    private static Task? _asking;

    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(1) };

    public RatesWidget(AppSettings settings, Action save, Func<RatesClient> createClient)
    {
        (_settings, _save) = (settings, save);
        _client ??= createClient();
        InitializeComponent();
        _timer.Tick += async (_, _) => await RefreshAsync(false);
        Loaded += async (_, _) =>
        {
            _timer.Start();
            await RefreshAsync(false);
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private static bool IsAsking => _asking is { IsCompleted: false };

    private bool WantsGold => _settings.Currencies.Any(Currencies.IsGold);

    private async Task RefreshAsync(bool now)
    {
        Render();
        var isDue = _askedAt is not { } at || (WantsGold && !_askedGold) || Environment.TickCount64 - at >= (_isComplete ? Normal : Retry).TotalMilliseconds;
        if (!IsAsking && (now || isDue)) _asking = AskAsync(WantsGold);
        if (_asking is not { IsCompleted: false } asking)
        {
            if (now || isDue) Render();
            return;
        }
        await asking; // Adadaki ve masaüstündeki kopya aynı isteği bekler.
        // Altın, altınsız bir istek sürerken seçildiyse şimdi okunur.
        if (WantsGold && !_askedGold) await RefreshAsync(false);
        else Render();
    }

    private static async Task AskAsync(bool gold)
    {
        (_askedAt, _askedGold) = (Environment.TickCount64, gold);
        _isComplete = await _client!.RefreshAsync(gold);
    }

    private void Render()
    {
        Rows.Children.Clear();
        if (_client!.Last is not { } rates)
        {
            SourceText.Text = !IsAsking && _askedAt is not null ? "Kurlar alınamadı, yeniden denenecek" : "Yükleniyor…";
            return;
        }
        foreach (var quote in rates.Quotes(_settings.Currencies)) Rows.Children.Add(Row(quote));
        var day = $"TCMB {rates.Bulletin.Date.ToString("d MMMM", Format.Turkish)}";
        SourceText.Text = !WantsGold || rates.OunceAt is not { } read ? day : $"{day} · altın {read.ToLocalTime().ToString("HH:mm", Format.Turkish)}";
        SourceText.ToolTip = "Döviz: TCMB gösterge niteliğindeki satış kuru, iş günlerinde 15.30'da yenilenir.\nAltın: uluslararası ons fiyatının TCMB dolar kuruyla karşılığı; kuyumcu ve banka fiyatı farklıdır.\nYüzde: önceki iş gününe göre değişim.";
        if (Rows.Children.Count == 0) SourceText.Text = "“Seç” ile kur ekle.";
    }

    private static DockPanel Row(Quote quote)
    {
        var price = new TextBlock { Text = quote.Price, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { price } };
        if (quote.Change is { } change)
        {
            var text = new TextBlock
            {
                Text = (change > 0 ? "▲ %" : change < 0 ? "▼ %" : "%") + Math.Abs(change * 100).ToString("0.00", Format.Turkish),
                FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, change > 0 ? "SystemBrush" : change < 0 ? "DangerBrush" : "MutedBrush");
            side.Children.Add(text);
        }
        DockPanel.SetDock(side, Dock.Right);
        var name = new TextBlock { Text = quote.Name, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        name.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var code = quote.Code switch { Currencies.Gram => "Gram", Currencies.Ounce => "Ons", var c => c };
        return new DockPanel
        {
            Margin = new Thickness(2, 0, 10, 6),
            Children = { side, new StackPanel { Children = { new TextBlock { Text = code, FontWeight = FontWeights.SemiBold }, name } } },
        };
    }

    private async void OnEdit(object sender, RoutedEventArgs e)
    {
        var on = EditView.Visibility != Visibility.Visible;
        EditView.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        RatesView.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        EditButton.Content = on ? "Tamam" : "Seç";
        if (on) ShowChoices();
        // Altın yeni seçildiyse fiyatı hemen okunur.
        else await RefreshAsync(WantsGold && (_client!.Last?.OunceAt is not { } read || DateTimeOffset.UtcNow - read >= Normal));
    }

    private void ShowChoices()
    {
        Choices.Children.Clear();
        foreach (var c in Currencies.All)
            Choices.Children.Add(WidgetChoice.Create(this, Currencies.IsGold(c.Code) ? c.Name : $"{c.Code}  {c.Name}", _settings.Currencies.Contains(c.Code), () => Toggle(c.Code)));
    }

    private void Toggle(string code)
    {
        if (!_settings.Currencies.Remove(code)) _settings.Currencies.Add(code);
        _save();
        ShowChoices();
    }
}
