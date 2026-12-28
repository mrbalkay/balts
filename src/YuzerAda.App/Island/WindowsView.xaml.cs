using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Display;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Windows;

namespace YuzerAda.App.Island;

/// <summary>İzlenen Windows hizmetleri ve olay günlüğündeki son sorunlar.</summary>
public partial class WindowsView : UserControl
{
    private const int MaxSuggestions = 5;

    private readonly IslandContext _ctx;
    private readonly WindowsWatch _watch;
    // Yazmaya başlanınca bir kez okunur; sekme kapanınca bırakılır.
    private IReadOnlyList<PaletteItem>? _installed;
    private Task? _loading;
    private string? _shown;

    public WindowsView(IslandContext ctx)
    {
        (_ctx, _watch) = (ctx, ctx.Windows);
        InitializeComponent();
        MouseLeftButtonDown += (_, e) => e.Handled = e.OriginalSource is not ScrollViewer; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) =>
        {
            _watch.Changed -= Render;
            _watch.Changed += Render;
            _shown = null;
            Render();
        };
        Unloaded += (_, _) =>
        {
            _watch.Changed -= Render;
            _installed = null;
        };
    }

    public event Action? TypingRequested;

    public void Render()
    {
        var now = DateTimeOffset.Now;
        var entries = _watch.Services.Entries;
        var events = _watch.Events.Recent;
        // Yoklama 15 saniyede bir gelir; görünen değişmediyse satırlar yeniden kurulmaz.
        var signature = string.Join('\n', entries.Select(e => e.Name + ServiceBoard.Status(e, now)).Concat(events.Select(e => $"{e.At:O}{e.Source}{e.EventId}")).Append($"{now:yyyyMMdd}"));
        if (signature == _shown) return;
        _shown = signature;

        ServiceRows.Children.Clear();
        foreach (var entry in entries) ServiceRows.Children.Add(Row(entry, now));
        EventsTitle.Text = events.Count == 0 ? "Olay günlüğü · son 24 saatte sorun yok" : "Olay günlüğündeki son sorunlar";
        EventRows.Children.Clear();
        foreach (var e in events) EventRows.Children.Add(Row(e, now));
    }

    private Border Row(ServiceEntry entry, DateTimeOffset now)
    {
        List<Button> buttons = [ToolRow.Button(this, "\uE711", "Kaldır", $"Hizmeti kaldır: {entry.Name}", () => Remove(entry.Name))];
        if (WindowsServices.CanControl(entry))
        {
            buttons.Add(entry.IsDown
                ? ToolRow.Button(this, "\uE768", "Başlat (Windows onay sorar)", $"Hizmeti başlat: {entry.Name}", () => Control(entry, WindowsServices.StartCommand(entry)))
                : ToolRow.Button(this, "\uE777", "Yeniden başlat (Windows onay sorar)", $"Hizmeti yeniden başlat: {entry.Name}", () => Control(entry, WindowsServices.RestartCommand(entry))));
        }
        var row = new ToolRow(this, entry.Title, "", ServiceBoard.Status(entry, now),
            entry.IsDown ? ToolRow.Bad : entry.State == ServiceState.Running ? ToolRow.Good : ToolRow.Idle, entry.IsDown, 130, [.. buttons]);
        row.View.ToolTip = $"{entry.Title}\n{entry.Name}\nTıkla: Hizmetler'i aç";
        row.View.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            AppLauncher.Open("services.msc");
        };
        return row.View;
    }

    private Border Row(LogEvent e, DateTimeOffset now)
    {
        var at = e.At.ToLocalTime();
        var time = at.ToString(at.Date == now.Date ? "HH:mm" : "d MMM HH:mm", Format.Turkish);
        var detail = EventRules.Detail(e);
        var row = new ToolRow(this, EventRules.Title(e), detail, time, e.Level == 1 ? ToolRow.Bad : ToolRow.Warn, false, 90);
        row.View.ToolTip = new TextBlock { Text = $"{e.Log} · {e.Source} · {e.EventId}\n\n{e.Message.Trim()}\n\nTıkla: Olay Görüntüleyicisi'ni aç", TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        row.View.MouseLeftButtonUp += (_, args) =>
        {
            args.Handled = true;
            AppLauncher.Open("eventvwr.msc");
        };
        return row.View;
    }

    /// <summary>Onay penceresi beklenirken ada donmasın diye arka planda başlatılır.</summary>
    private async void Control(ServiceEntry entry, QuickCommand command)
    {
        try
        {
            var (error, started) = await Task.Run(() => (CommandRunner.Run(command, out var ok), ok));
            if (error is null && !started)
            {
                Say("Yönetici onayı verilmedi.", true);
                return;
            }
            Say(error ?? $"İstek gönderildi: {entry.Title}", error is not null);
            await Task.Delay(TimeSpan.FromSeconds(3));
            _watch.CheckNow();
        }
        catch (Exception e)
        {
            Log.Error("Hizmet komutu çalıştırılamadı", e);
        }
    }

    private void Say(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, isError ? ToolRow.Warn : ToolRow.Muted);
        StatusText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Remove(string name)
    {
        _ctx.Settings.Tools.Services.RemoveAll(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
        _ctx.Save();
        _watch.CheckNow();
    }

    private void Add(string name)
    {
        var services = _ctx.Settings.Tools.Services;
        if (services.Contains(name, StringComparer.OrdinalIgnoreCase)) Say("Bu hizmet zaten izleniyor.", true);
        else if (services.Count >= ToolSettings.MaxServices) Say($"En çok {ToolSettings.MaxServices} hizmet izlenebilir.", true);
        else
        {
            services.Add(name);
            _ctx.Save();
            Input.Clear();
            _watch.CheckNow();
        }
    }

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private async void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        e.Handled = true;
        await LoadAsync();
        if (_installed is null) return; // Okunamadı; nedeni yazıldı.
        if (Matches() is [var first, ..]) Add(first.Id);
        else Say("Bu adla bir hizmet bulunamadı.", true);
    }

    private IReadOnlyList<PaletteItem> Matches()
    {
        var text = Input.Text.Trim();
        if (text.Length == 0 || _installed is null) return [];
        // Kısa adı tam yazılan hizmet, adı benzeyenlerin önüne geçer.
        var exact = _installed.Where(i => string.Equals(i.Id, text, StringComparison.OrdinalIgnoreCase));
        return [.. exact.Concat(PaletteSearch.Find(_installed, text, [], MaxSuggestions)).DistinctBy(i => i.Id).Take(MaxSuggestions)];
    }

    /// <summary>Kurulu hizmetleri bir kez okur; okuma sürüyorsa onu bekler.</summary>
    private async Task LoadAsync()
    {
        if (_installed is not null) return;
        _loading ??= ReadAsync();
        await _loading;

        async Task ReadAsync()
        {
            await Task.Yield(); // _loading atanmadan bitmesin.
            try
            {
                _installed = await Task.Run(() => WindowsServices.All().Select(s => new PaletteItem(s.Name, s.Title, s.Name, PaletteKind.Command, s.Name)).ToList());
            }
            catch (Exception e)
            {
                Log.Error("Hizmetler okunamadı", e);
                Say("Hizmetler okunamadı.", true);
            }
            finally
            {
                _loading = null;
            }
        }
    }

    private async void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Say("", false);
        if (Input.Text.Length > 0) await LoadAsync();
        Suggestions.Children.Clear();
        foreach (var item in Matches())
        {
            var row = new ToolRow(this, item.Title, item.Id, "Ekle", ToolRow.Idle, false, 60);
            row.View.MouseLeftButtonUp += (_, args) =>
            {
                args.Handled = true;
                Add(item.Id);
            };
            Suggestions.Children.Add(row.View);
        }
    }
}
