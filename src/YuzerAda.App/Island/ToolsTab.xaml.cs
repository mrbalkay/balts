using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using YuzerAda.App.Services;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Display;
using YuzerAda.Core.Monitoring;
using YuzerAda.Core.Net;
using YuzerAda.Core.Remote;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

public enum ToolsSection { Servers, Expiry, Windows, Network, Commands, Processes, Snippets, Password, Subnet, Wake, Remote, Health, Shots, Directory }

/// <summary>BT araçları: sunucu izleme, süre takibi, Windows hizmetleri ve olayları, ağ sorguları, hızlı komutlar, süreçler ve küçük yardımcılar.</summary>
public partial class ToolsTab : UserControl, IIslandTab, ITypingTab, ISizedTab
{
    private const string Busy = "Çalışıyor…";
    private const string CopyGlyph = "\uE8C8";
    private const string DoneGlyph = "\uE73E";
    private const long FlashMilliseconds = 2500;


    // Son açılan bölüm yalnızca oturum boyunca hatırlanır; ayarlara yazılacak kadar önemli değildir.
    private static ToolsSection _section;

    private readonly IslandContext _ctx;
    private readonly ServerWatch _watch;
    private readonly HttpClient _http;
    private readonly List<ServerRow> _rows = [];
    private CancellationTokenSource? _run;
    private string _output = "";
    private int _outputParts;
    private string? _summaryNote;
    private Action? _unflash;
    private long _flashUntil;
    private long _refreshedAt;
    private string? _commandsShown;
    private ContextMenu? _removeMenu;
    private ContextMenu? _serverMenu;
    private bool _searching;
    private ToolsSection? _hosted;
    private SnippetsView? _snippets;
    private CommandEditWindow? _editor;

    public ToolsTab(IslandContext ctx, ServerWatch watch, HttpClient http)
    {
        (_ctx, _watch, _http) = (ctx, watch, http);
        InitializeComponent();
        // Satıra basıp kaydırmak satırın işidir; adayı taşımasın.
        ServerRows.MouseLeftButtonDown += (_, e) => e.Handled = true;
        Loaded += (_, _) =>
        {
            _watch.Changed -= OnWatchChanged;
            _watch.Changed += OnWatchChanged;
            Show(_section);
        };
        Unloaded += (_, _) =>
        {
            // Çıkarılıp hemen geri takıldıysa bu haber eskimiştir; çalışan aracı durdurmasın.
            if (VisualTreeHelper.GetParent(this) is not null) return;
            _watch.Changed -= OnWatchChanged;
            EndFlash();
            if (_removeMenu is { IsOpen: true }) _removeMenu.IsOpen = false;
            if (_serverMenu is { IsOpen: true }) _serverMenu.IsOpen = false;
            CancelTool();
        };
    }

    /// <summary>Yazı kutusuna tıklandı; ada klavyeyi almalı.</summary>
    public event Action? TypingRequested;

    public event Action? TypingEnded;

    // Yükseklik sabittir; haber verilecek bir değişim olmaz.
    public event Action? IslandHeightChanged { add { } remove { } }

    public double IslandHeight => 388;

    /// <summary>Bir ağ aracı çalışıyor. Sekme kapanınca araç iptal edilir; ada isterse o sırada açık kalabilir.</summary>
    public bool IsBusy => _run is not null;

    /// <summary>Bölüm değiştirir (kısayol tuşu, komut paleti).</summary>
    public void Show(ToolsSection section)
    {
        if (_section != section) TypingEnded?.Invoke();
        _section = section;
        ServersView.Visibility = When(section == ToolsSection.Servers);
        // Bu bölümler yalnızca açıkken bellekte durur.
        if (_hosted != section) (Host.Content, _hosted) = (Create(section), section);
        Host.Visibility = When(Host.Content is not null);
        NetworkView.Visibility = When(section == ToolsSection.Network);
        CommandsView.Visibility = When(section == ToolsSection.Commands);
        for (var i = 0; i < Sections.Children.Count; i++)
        {
            var chip = (Button)Sections.Children[i];
            if (i == (int)section) chip.SetResourceReference(BackgroundProperty, "IslandSelected");
            else chip.ClearValue(BackgroundProperty);
        }
        if (section == ToolsSection.Servers) RenderServers();
        else if (section == ToolsSection.Commands) RenderCommands();
    }

    private UserControl? Create(ToolsSection section)
    {
        void Type() => TypingRequested?.Invoke();
        switch (section)
        {
            case ToolsSection.Expiry: { var view = new ExpiryView(_ctx); view.TypingRequested += Type; return view; }
            case ToolsSection.Windows: { var view = new WindowsView(_ctx); view.TypingRequested += Type; return view; }
            case ToolsSection.Processes: return new ProcessesView();
            case ToolsSection.Snippets when _snippets is { IsEditing: true }: return _snippets;
            case ToolsSection.Snippets:
                _snippets = new SnippetsView(_ctx);
                _snippets.TypingRequested += Type;
                _snippets.TypingEnded += () => TypingEnded?.Invoke();
                return _snippets;
            case ToolsSection.Password: return new PasswordView(_ctx);
            case ToolsSection.Subnet: { var view = new SubnetView(); view.TypingRequested += Type; return view; }
            case ToolsSection.Wake: { var view = new WakeView(_ctx); view.TypingRequested += Type; return view; }
            case ToolsSection.Remote: { var view = new RemoteView(_ctx); view.TypingRequested += Type; return view; }
            case ToolsSection.Health: { var view = new HealthView(_ctx); view.TypingRequested += Type; return view; }
            case ToolsSection.Shots: { var view = new ShotsView(_ctx); view.DialogOpened += Type; return view; }
            case ToolsSection.Directory: { var view = new DirectoryView(_ctx); view.TypingRequested += Type; return view; }
            default: return null;
        }
    }

    /// <summary>Sunucu listesinin yerinde seçilen sunucunun geçmişini gösterir.</summary>
    private void ShowHistory(string name, string address)
    {
        TypingEnded?.Invoke();
        var view = new HistoryView(_ctx, name, address);
        view.Closed += () => Show(ToolsSection.Servers);
        view.DialogOpened += () => TypingRequested?.Invoke();
        ServersView.Visibility = Visibility.Collapsed;
        (Host.Content, _hosted) = (view, null);
        Host.Visibility = Visibility.Visible;
    }

    /// <summary>Ağ bölümüne geçer, hedefi kutuya yazar ve aracı çalıştırır.</summary>
    public void RunNet(NetTool tool, string target)
    {
        Show(ToolsSection.Network);
        NetInput.Text = target;
        RunTool(tool);
    }

    public void Refresh()
    {
        if (_unflash is not null && Environment.TickCount64 >= _flashUntil) EndFlash();
        // Zamanla yalnızca kapalı satırın yazısı değişir ("Yanıt vermiyor · 4 dk"), o da en sık saniyede bir.
        var second = Environment.TickCount64 / 1000;
        if (_section != ToolsSection.Servers || second == _refreshedAt) return;
        _refreshedAt = second;
        var now = DateTimeOffset.UtcNow;
        foreach (var row in _rows)
            if (row.Entry.Status == MonitorStatus.Down) RenderStatus(row, now);
    }

    private static Visibility When(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private static bool Copy(string text) => ClipboardService.TryCopy(text);

    /// <summary>Kısa süreli bir bildirim gösterir. Geri almayı Refresh yapar; ayrı zamanlayıcı kurulmaz.</summary>
    private void Flash(Action show, Action restore)
    {
        EndFlash();
        show();
        (_unflash, _flashUntil) = (restore, Environment.TickCount64 + FlashMilliseconds);
    }

    private void EndFlash()
    {
        var restore = _unflash;
        _unflash = null;
        restore?.Invoke();
    }

    private void OnSection(object sender, RoutedEventArgs e) => Show((ToolsSection)Sections.Children.IndexOf((UIElement)sender));

    /// <summary>
    /// Sağ tık da sayılır: yapıştırma menüsü adanın dışına taşar; ada klavyeyi almadıysa fare menüye geçince kapanır.
    /// </summary>
    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    // ── Sunucular ────────────────────────────────────────────────────────────

    private sealed record ServerRow(MonitorEntry Entry, string Name, string Address, Border View, Ellipse Dot, TextBlock Status);

    private static string NameOf(MonitorTarget target) => string.IsNullOrWhiteSpace(target.Name) ? target.Address : target.Name;

    private void OnWatchChanged()
    {
        if (_section == ToolsSection.Servers) RenderServers();
    }

    /// <summary>Satırlar yalnızca liste değişince yeniden kurulur; yoklama sonucu yazıları ve noktaları günceller.</summary>
    private void RenderServers()
    {
        var entries = _watch.Board.Entries;
        if (!_rows.Select(r => (r.Entry, r.Name, r.Address)).SequenceEqual(entries.Select(e => (e, NameOf(e.Target), e.Target.Address))))
        {
            _rows.Clear();
            ServerRows.Children.Clear();
            foreach (var entry in entries)
            {
                var row = Row(entry);
                _rows.Add(row);
                ServerRows.Children.Add(row.View);
            }
        }
        var now = DateTimeOffset.UtcNow;
        foreach (var row in _rows) RenderStatus(row, now);
        ServerEmpty.Visibility = When(_rows.Count == 0);
        RenderSummary();
    }

    private void RenderSummary() => SummaryText.Text = _summaryNote ?? _watch.Board.Summary;

    private static void RenderStatus(ServerRow row, DateTimeOffset now)
    {
        var state = row.Entry.Status;
        var text = MonitorText.Status(row.Entry, now);
        if (row.Status.Text != text) row.Status.ToolTip = row.Status.Text = text; // Uzun neden satıra sığmayabilir.
        row.Status.SetResourceReference(TextBlock.ForegroundProperty, state == MonitorStatus.Down ? ToolRow.Bad : ToolRow.Muted);
        row.Dot.SetResourceReference(Shape.FillProperty, state switch
        {
            MonitorStatus.Up => ToolRow.Good,
            MonitorStatus.Down => ToolRow.Bad,
            _ => ToolRow.Idle,
        });
    }

    private ServerRow Row(MonitorEntry entry)
    {
        var (name, address) = (NameOf(entry.Target), entry.Target.Address);

        var remove = new Button
        {
            Style = (Style)FindResource("GhostButton"), Content = "\uE711", FontSize = 9, Width = 22, Height = 22, MinWidth = 22, ToolTip = "Kaldır",
        };
        AutomationProperties.SetName(remove, $"Kaldır: {name}");
        remove.Click += (_, _) => RemoveServer(address);
        DockPanel.SetDock(remove, Dock.Right);

        var history = ToolRow.Button(this, "\uE9D2", "Geçmiş: erişim yüzdesi ve kesintiler", $"Geçmiş: {name}", () => ShowHistory(name, address));
        history.FontSize = 11;
        DockPanel.SetDock(history, Dock.Right);

        var status = new TextBlock
        {
            FontSize = 11.5, MaxWidth = 150, Margin = new Thickness(8, 0, 2, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(status, Dock.Right);

        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(dot, Dock.Left);

        // Ad ve adres tek yazıdır: yer daralınca önce adres kısalır.
        var label = new TextBlock { FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        label.Inlines.Add(new Run(name) { FontWeight = FontWeights.SemiBold });
        if (!string.Equals(name, address, StringComparison.OrdinalIgnoreCase))
        {
            var detail = new Run("  " + address) { FontSize = 11 };
            detail.SetResourceReference(TextElement.ForegroundProperty, ToolRow.Muted);
            label.Inlines.Add(detail);
        }

        var view = new Border
        {
            Style = (Style)FindResource("Row"), Padding = new Thickness(10, 3, 3, 3), ToolTip = $"{name}\n{address}\nTıkla: web arayüzünü aç · Sağ tık: diğer seçenekler", Tag = address,
            Child = new DockPanel { Children = { remove, history, status, dot, label } },
        };
        view.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            OpenWeb(name, address);
        };
        view.ContextMenu = _serverMenu ??= ServerMenu();
        view.ContextMenuOpening += (_, _) => TypingRequested?.Invoke(); // Menü adanın dışına taşar; fare menüye geçince ada kapanmasın.
        return new ServerRow(entry, name, address, view, dot, status);
    }

    /// <summary>Bütün satırlar tek menüyü paylaşır; hangisine tıklandığı menünün hedefinden okunur.</summary>
    private ContextMenu ServerMenu()
    {
        var menu = new ContextMenu();
        menu.Closed += (_, _) => TypingEnded?.Invoke();
        void Add(string header, Action<string> action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) =>
            {
                if ((menu.PlacementTarget as FrameworkElement)?.Tag is string address) action(address);
            };
            menu.Items.Add(item);
        }
        Add("Aramadan tarayıcıda aç", WebConsole.OpenDirectly);
        Add("Uzak masaüstü ile bağlan", address => Connect(address, RemoteKind.Rdp));
        Add("SSH ile bağlan", address => Connect(address, RemoteKind.Ssh));
        Add("Adresi kopyala", address =>
        {
            if (Copy(address)) Note("Kopyalandı");
        });
        return menu;
    }

    private async void Connect(string address, RemoteKind kind)
    {
        if (RemoteConnections.FromMonitor(address, kind) is not { } remote)
        {
            Note("Bu adrese bağlanılamaz");
            return;
        }
        try
        {
            Note(await Task.Run(() => CommandRunner.Run(RemoteConnections.Command(remote))) ?? $"{remote.Host}: bağlanılıyor");
        }
        catch (Exception e)
        {
            Log.Error("Uzak bağlantı açılamadı", e);
            Note("Bağlantı açılamadı");
        }
    }

    private async void OpenWeb(string name, string address)
    {
        if (_searching) return; // Çift tıklama iki sekme açmasın.
        _searching = true;
        try
        {
            if (WebConsole.NeedsSearch(address))
            {
                EndFlash();
                _summaryNote = $"{name}: web arayüzü aranıyor…";
                RenderSummary();
            }
            var opened = await WebConsole.OpenAsync(address);
            Note(opened ? "Tarayıcıda açıldı" : $"{name}: web arayüzü bulunamadı");
        }
        catch (Exception e)
        {
            Log.Error("Web arayüzü açılamadı", e);
            Note("Web arayüzü açılamadı");
        }
        finally
        {
            _searching = false;
        }
    }

    /// <summary>Özet satırının yerinde kısa süre duran haber.</summary>
    private void Note(string text) => Flash(() =>
    {
        _summaryNote = text;
        RenderSummary();
    }, () =>
    {
        _summaryNote = null;
        RenderSummary();
    });

    private void RemoveServer(string address)
    {
        // Elle düzenlenmiş ayarlarda aynı adres iki kez olabilir; pano onları tek satır gösterir.
        _ctx.Settings.Tools.Monitors.RemoveAll(t => EndpointParser.Key(t.Address) == EndpointParser.Key(address));
        _ctx.Save();
        _watch.Sync();
    }

    private void OnCheckNow(object sender, RoutedEventArgs e) => _watch.CheckNow();

    private void OnServerKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(ServerInput.Text)) return;
        e.Handled = true;
        if (!MonitorTargets.TryAdd(_ctx.Settings.Tools.Monitors, ServerInput.Text, out var error))
        {
            ServerError.Text = error;
            ServerError.Visibility = Visibility.Visible;
            return;
        }
        ServerInput.Clear();
        _ctx.Save();
        _watch.Sync();
        _ctx.Expiry.CheckNow(); // https sitesinin sertifikası da izlenir.
    }

    private void OnServerTextChanged(object sender, TextChangedEventArgs e)
    {
        ServerHint.Visibility = When(ServerInput.Text.Length == 0);
        ServerError.Visibility = Visibility.Collapsed; // Hata bir sonraki tuşa kadar durur.
    }

    // ── Ağ ───────────────────────────────────────────────────────────────────

    private void OnNetTextChanged(object sender, TextChangedEventArgs e) => NetHint.Visibility = When(NetInput.Text.Length == 0);

    private void OnNetKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        RunTool(NetTool.Ping);
    }

    private void OnNetTool(object sender, RoutedEventArgs e) => RunTool(Enum.Parse<NetTool>((string)((Button)sender).Tag));

    private void OnLocalInfo(object sender, RoutedEventArgs e) =>
        StartTool(async (add, ct) => add(await Task.Run(() => NetTools.LocalInfo(), ct)));

    /// <summary>Üçüncü tarafa giden tek istek budur; yalnızca bu düğmeyle yapılır.</summary>
    private void OnExternalIp(object sender, RoutedEventArgs e) => StartTool(async (add, ct) =>
    {
        try
        {
            add("Dış IP: " + await NetTools.ExternalIpAsync(_http, ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or IOException)
        {
            add("Dış IP öğrenilemedi: " + ex switch
            {
                TimeoutException => "zaman aşımı",
                InvalidDataException => "beklenmeyen yanıt",
                _ => "internete ulaşılamadı",
            });
        }
    });

    private void OnCopyResult(object sender, RoutedEventArgs e)
    {
        if (_output.Length == 0 || !Copy(_output)) return;
        Flash(() => CopyButton.Content = DoneGlyph, () => CopyButton.Content = CopyGlyph);
    }

    private void RunTool(NetTool tool)
    {
        var ports = tool == NetTool.Port ? NetQuery.Ports(NetInput.Text) : null;
        var host = tool == NetTool.Port ? ports?.Host : NetQuery.Host(NetInput.Text) ?? NetQuery.Ports(NetInput.Text)?.Host; // Kutuda port yazılı kalmış olabilir.
        if (host is null)
        {
            StopTool();
            ShowMessage(tool == NetTool.Port ? NetQuery.PortsError(NetInput.Text) : "Adres anlaşılamadı.");
            return;
        }
        StartTool(tool switch
        {
            NetTool.Ping => async (add, ct) => add(await NetTools.PingAsync(host, ct)),
            NetTool.Dns => async (add, ct) => add(await NetTools.DnsAsync(host, ct)),
            NetTool.Port => async (add, ct) => add(await NetTools.PortsAsync(ports!, ct)),
            _ => (add, ct) => NetTools.TraceAsync(host, add, ct),
        });
    }

    /// <summary>Aracı çalıştırır ve çıktısını geldikçe gösterir. Yeni araç, çalışanı iptal eder.</summary>
    private async void StartTool(Func<Action<string>, CancellationToken, Task> tool)
    {
        StopTool();
        using var run = new CancellationTokenSource();
        (_run, _output, _outputParts) = (run, "", 0);
        ShowOutput();

        void Add(string text)
        {
            if (_run != run) return; // Yerini yeni bir araç aldı; geç gelen satır onun sonucuna karışmasın.
            _output = _output.Length == 0 ? text : _output + "\n" + text;
            _outputParts++;
            ShowOutput();
        }

        try
        {
            await tool(Add, run.Token);
        }
        catch (OperationCanceledException)
        {
            Add("Durduruldu.");
        }
        catch (Exception e)
        {
            Log.Error("Ağ aracı çalışmadı", e);
            Add($"Beklenmeyen hata: {e.Message}");
        }
        if (_run != run) return;
        _run = null;
        ShowOutput();
    }

    /// <summary>Çalışan aracı bırakır. İptal kaynağını, işi başlatan StartTool kendi sonunda kapatır.</summary>
    private void StopTool()
    {
        // Önce bırakılır: iptal anında dönen araç, artık kendisine ait olmayan sonuca "Durduruldu" yazmasın.
        var run = _run;
        _run = null;
        run?.Cancel();
    }

    private void OnStopTool(object sender, RoutedEventArgs e) => CancelTool();

    private void CancelTool()
    {
        if (_run is null) return;
        StopTool();
        ShowMessage(_output.Length == 0 ? "Durduruldu." : _output + "\nDurduruldu.");
    }

    private void ShowMessage(string text)
    {
        (_output, _outputParts) = (text, 0);
        ShowOutput();
    }

    private void ShowOutput()
    {
        var running = _run is not null;
        Result.Text = !running ? _output : _output.Length == 0 ? Busy : $"{Busy}\n{_output}";
        // Satır satır gelen sonuçta (yol izleme) son satır görünür kalır; tek parça sonuç baştan okunur.
        if (_outputParts > 1) Result.ScrollToEnd();
        else Result.ScrollToHome();
        ResultHint.Visibility = When(Result.Text.Length == 0);
        CopyButton.Visibility = When(_output.Length > 0);
        StopButton.Visibility = When(running);
    }

    // ── Komutlar ─────────────────────────────────────────────────────────────

    /// <summary>Düğmeler yalnızca kullanıcının komutları değişince yeniden kurulur.</summary>
    private void RenderCommands()
    {
        var user = _ctx.Settings.Tools.Commands;
        var signature = string.Join('\n', user.Select(c => $"{c.Name}\t{c.Target}\t{c.Arguments}\t{c.Admin}"));
        if (signature == _commandsShown) return;
        _commandsShown = signature;

        CommandChips.Children.Clear();
        // Kullanıcının kendi komutları kaydırmadan görünsün.
        foreach (var command in user) CommandChips.Children.Add(CommandChip(command, removable: true));
        var add = new Button { Style = (Style)FindResource("Chip"), Margin = new Thickness(0, 0, 6, 6), Content = "+ Ekle", ToolTip = "Kendi komutunu ekle" };
        add.Click += (_, _) => EditCommand();
        CommandChips.Children.Add(add);
        foreach (var command in BuiltInCommands.All) CommandChips.Children.Add(CommandChip(command, removable: false));
    }

    private Button CommandChip(QuickCommand command, bool removable)
    {
        var name = new TextBlock { Text = command.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var content = new DockPanel();
        if (command.Admin)
        {
            content.Children.Add(new TextBlock
            {
                Text = "\uEA18", Style = (Style)FindResource("Icon"), FontSize = 11, Opacity = 0.8, Margin = new Thickness(0, 0, 5, 0),
            });
        }
        content.Children.Add(name);

        var detail = $"{command.Target} {command.Arguments}".Trim();
        var chip = new Button
        {
            Style = (Style)FindResource("Chip"), Margin = new Thickness(0, 0, 6, 6), MaxWidth = 366, Content = content,
            ToolTip = removable ? $"{detail}\nSağ tık: kaldır" : detail,
        };
        AutomationProperties.SetName(chip, command.Name);
        chip.Click += (_, _) => Launch(command);
        if (removable)
        {
            chip.Tag = command;
            chip.ContextMenu = _removeMenu ??= RemoveMenu();
            // Menü adanın dışına taşar: ada klavyeyi almadıysa fare menüye geçince kapanır, menü de ortada kalır.
            chip.ContextMenuOpening += (_, _) => TypingRequested?.Invoke();
        }
        return chip;
    }

    /// <summary>Bütün kullanıcı komutları tek menüyü paylaşır; hangisine tıklandığı menünün hedefinden okunur.</summary>
    private ContextMenu RemoveMenu()
    {
        var remove = new MenuItem { Header = "Kaldır" };
        var menu = new ContextMenu { Items = { remove } };
        menu.Closed += (_, _) => TypingEnded?.Invoke();
        remove.Click += (_, _) =>
        {
            if ((menu.PlacementTarget as FrameworkElement)?.Tag is QuickCommand command) RemoveCommand(command);
        };
        return menu;
    }

    private async void Launch(QuickCommand command)
    {
        try
        {
            // Yönetici onayı beklenirken ada donmasın diye arayüz iş parçacığının dışında başlatılır.
            var (error, started) = await Task.Run(() => (CommandRunner.Run(command, out var ok), ok));
            ShowCommandStatus(error ?? (started ? $"Açıldı: {command.Name}" : ""), error is not null);
        }
        catch (Exception e)
        {
            Log.Error("Komut çalıştırılamadı", e);
            ShowCommandStatus($"Çalıştırılamadı: {e.Message}", true);
        }
    }

    private void ShowCommandStatus(string text, bool isError)
    {
        CommandStatus.ToolTip = CommandStatus.Text = text;
        CommandStatus.SetResourceReference(TextBlock.ForegroundProperty, isError ? ToolRow.Warn : ToolRow.Muted);
        CommandStatus.Visibility = When(text.Length > 0);
    }

    private void RemoveCommand(QuickCommand command)
    {
        if (!_ctx.Settings.Tools.Commands.Remove(command)) return;
        _ctx.Save();
        RenderCommands();
        ShowCommandStatus($"Kaldırıldı: {command.Name}", false);
    }

    /// <summary>Ada klavye almadığı için komut ayrı pencerede yazılır; pencere kapanınca bellekten de gider.</summary>
    private void EditCommand()
    {
        if (_editor is not null)
        {
            _editor.Activate();
            return;
        }
        _editor = new CommandEditWindow(AddCommand);
        _editor.Closed += (_, _) => _editor = null;
        _editor.Show();
        _editor.Activate();
    }

    /// <summary>Eklendiyse null, eklenmediyse pencerede gösterilecek neden.</summary>
    private string? AddCommand(QuickCommand command)
    {
        var commands = _ctx.Settings.Tools.Commands;
        // Palette ada göre arandığı için hazır komutlarla da çakışmamalı.
        var compare = Format.Turkish.CompareInfo;
        if (BuiltInCommands.All.Concat(commands).Any(c => compare.Compare(c.Name, command.Name, CompareOptions.IgnoreCase) == 0))
            return "Bu adla bir komut zaten var.";
        if (BuiltInCommands.All.Concat(commands).FirstOrDefault(c => PaletteCatalog.IsSame(c, command)) is { } same) return $"Bu komut zaten var: {same.Name}";
        if (commands.Count >= ToolSettings.MaxCommands) return $"En çok {ToolSettings.MaxCommands} komut eklenebilir.";
        commands.Add(command);
        _ctx.Save();
        RenderCommands();
        ShowCommandStatus($"Eklendi: {command.Name}", false);
        return null;
    }
}
