using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Processes;

namespace YuzerAda.App.Island;

/// <summary>En çok işlemci ve bellek kullanan programlar. Yalnızca açıkken okunur.</summary>
public partial class ProcessesView : UserControl
{
    private const int Shown = 15;
    private const double Busy = 0.2;
    private const double VeryBusy = 0.5;

    private static bool _byMemory;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private IReadOnlyList<ProcessSample> _before = [];
    private IReadOnlyList<ProcessGroup> _groups = [];
    private List<string> _order = [];
    private long _readAt;
    private bool _reading;
    private bool _hasCpu;   // Son okumada işlemci payları var; ilk okumada hepsi sıfırdır.
    private bool _ordered;  // Liste gerçek paylarla en az bir kez sıralandı.
    private string? _asking; // Sonlandırma onayı beklenen program.

    public ProcessesView()
    {
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        _timer.Tick += (_, _) => Read();
        Loaded += (_, _) =>
        {
            ShowSort();
            Read();
            _timer.Start();
        };
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            (_before, _asking, _order, _ordered) = ([], null, [], false);
        };
    }

    private async void Read()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var now = await Task.Run(ProcessService.Read);
            var at = Environment.TickCount64;
            var first = _before.Count == 0;
            _groups = ProcessTable.Group(_before, now, TimeSpan.FromMilliseconds(at - _readAt), Environment.ProcessorCount);
            (_before, _readAt, _hasCpu) = (now, at, !first);
            if (!IsLoaded) return;
            SummaryText.Text = $"{_groups.Count} program · {now.Count} süreç";
            Render(false);
            // İşlemci payı iki okuma ister; ilk değer için iki saniye beklenmez.
            if (first)
            {
                await Task.Delay(700);
                _reading = false;
                if (IsLoaded) Read();
            }
        }
        catch (Exception e)
        {
            Log.Error("Süreçler okunamadı", e);
            _timer.Stop();
            SummaryText.Text = "Süreçler okunamadı";
        }
        finally
        {
            _reading = false;
        }
    }

    /// <summary>Fare listenin üstündeyken sıra değişmez; tıklanacak satır kaçmasın, yalnızca değerler yenilensin.</summary>
    private void Render(bool reorder)
    {
        if (!reorder && Mouse.LeftButton == MouseButtonState.Pressed) return; // Basılan düğme silinirse tıklama kaybolur.
        var top = ProcessTable.Top(_groups, _byMemory, Shown);
        if (!reorder && _order.Count > 0 && ((Rows.IsMouseOver && _ordered) || _asking is not null))
        {
            var byName = _groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
            top = [.. _order.Where(byName.ContainsKey).Select(n => byName[n])];
        }
        _order = [.. top.Select(g => g.Name)];
        _ordered = _hasCpu;
        if (_asking is not null && !_order.Contains(_asking)) _asking = null;
        Rows.Children.Clear();
        foreach (var group in top) Rows.Children.Add(Row(group));
    }

    private Border Row(ProcessGroup group)
    {
        var count = group.Members.Count > 1 ? $"{group.Members.Count} süreç" : "";
        if (_asking == group.Name)
        {
            // Onay düğmesi çarpının yerinde durmaz: çift tıklama programı sonlandırmasın.
            var ask = new ToolRow(this, group.Name, count, "Sonlandırılsın mı?", ToolRow.Warn, true, 150,
                ToolRow.Button(this, "\uE711", "Vazgeç", $"Vazgeç: {group.Name}", () => Ask(null)),
                ToolRow.Button(this, "\uE73E", "Sonlandır; kaydedilmemiş iş kaybolur", $"Sonlandırmayı onayla: {group.Name}", () => End(group)));
            return ask.View;
        }
        var value = $"{ProcessTable.CpuText(group.Cpu)}  ·  {ProcessTable.MemoryText(group.Memory)}";
        var dot = group.Cpu >= VeryBusy ? ToolRow.Bad : group.Cpu >= Busy ? ToolRow.Warn : group.Cpu >= 0.005 ? ToolRow.Good : ToolRow.Idle;
        var can = ProcessTable.CanEnd(group.Name) && group.Members.All(m => m.Id != Environment.ProcessId);
        Button[] buttons = can ? [ToolRow.Button(this, "\uE711", "Sonlandır…", $"Sonlandır: {group.Name}", () => Ask(group.Name))] : [];
        var row = new ToolRow(this, group.Name, count, value, dot, group.Cpu >= Busy, 150, buttons);
        row.View.ToolTip = (can ? "" : "Windows'un ya da adanın kendi süreci; sonlandırılamaz.\n") + "Tıkla: Görev Yöneticisi'ni aç";
        row.View.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            AppLauncher.Open("taskmgr.exe");
        };
        return row.View;
    }

    private void Ask(string? name)
    {
        _asking = name;
        Say("", false);
        RenderKeepingOrder();
    }

    private void RenderKeepingOrder()
    {
        var byName = _groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        Rows.Children.Clear();
        foreach (var name in _order)
            if (byName.TryGetValue(name, out var group)) Rows.Children.Add(Row(group));
    }

    private async void End(ProcessGroup group)
    {
        try
        {
            _asking = null;
            // Onay beklerken açılan süreçler de kapanır.
            var current = _groups.FirstOrDefault(g => g.Name == group.Name) ?? group;
            var error = await Task.Run(() => ProcessService.End(current));
            Say(error ?? $"{group.Name} sonlandırıldı", error is not null);
            await Task.Delay(400);
            if (IsLoaded) Read();
        }
        catch (Exception e)
        {
            Log.Error("Süreç sonlandırılamadı", e);
            Say($"{group.Name} sonlandırılamadı.", true);
        }
    }

    private void Say(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, isError ? ToolRow.Warn : ToolRow.Muted);
        StatusText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSort(object sender, RoutedEventArgs e)
    {
        _byMemory = sender == ByMemory;
        _asking = null;
        ShowSort();
        Render(true);
    }

    private void ShowSort()
    {
        foreach (var (button, on) in new[] { (ByCpu, !_byMemory), (ByMemory, _byMemory) })
        {
            if (on) button.SetResourceReference(BackgroundProperty, "IslandSelected");
            else button.ClearValue(BackgroundProperty);
        }
    }
}
