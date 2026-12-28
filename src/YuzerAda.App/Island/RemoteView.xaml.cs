using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Remote;

namespace YuzerAda.App.Island;

/// <summary>Kayıtlı uzak masaüstü ve SSH bağlantıları.</summary>
public partial class RemoteView : UserControl
{
    private static RemoteKind _kind;
    private readonly IslandContext _ctx;
    private RemoteConnection? _last;
    private long _lastAt;

    public RemoteView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) =>
        {
            ShowKind();
            Render();
        };
    }

    public event Action? TypingRequested;

    private List<RemoteConnection> Remotes => _ctx.Settings.Tools.Remotes;

    private void Render()
    {
        EmptyText.Visibility = Remotes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var remote in Remotes)
        {
            var address = RemoteConnections.Address(remote);
            var row = new ToolRow(this, remote.Name, remote.Name == address ? "" : address, remote.Kind == RemoteKind.Rdp ? "RDP" : "SSH", ToolRow.Idle, false, 60,
                ToolRow.Button(this, "\uE711", "Kaldır", $"Bağlantıyı kaldır: {remote.Name}", () =>
                {
                    Remotes.Remove(remote);
                    _ctx.Save();
                    Render();
                }));
            row.View.ToolTip = "Tıkla: bağlan";
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Connect(remote);
            };
            Rows.Children.Add(row.View);
        }
    }

    private async void Connect(RemoteConnection remote)
    {
        // Çift tıklama iki oturum açmasın.
        if (_last == remote && Environment.TickCount64 - _lastAt < 1500) return;
        (_last, _lastAt) = (remote, Environment.TickCount64);
        try
        {
            var error = await Task.Run(() => CommandRunner.Run(RemoteConnections.Command(remote)));
            Say(error ?? $"{remote.Name}: bağlanılıyor", error is not null);
        }
        catch (Exception e)
        {
            Log.Error("Uzak bağlantı açılamadı", e);
            Say("Bağlantı açılamadı.", true);
        }
    }

    private void OnKind(object sender, RoutedEventArgs e)
    {
        _kind = sender == SshChip ? RemoteKind.Ssh : RemoteKind.Rdp;
        ShowKind();
    }

    private void ShowKind()
    {
        foreach (var (chip, kind) in new[] { (RdpChip, RemoteKind.Rdp), (SshChip, RemoteKind.Ssh) })
        {
            if (kind == _kind) chip.SetResourceReference(BackgroundProperty, "IslandSelected");
            else chip.ClearValue(BackgroundProperty);
        }
        Hint.Text = _kind == RemoteKind.Rdp ? "Ad = sunucu  (örn. Muhasebe = 10.0.0.5)" : "Ad = kullanıcı@sunucu  (örn. Web = root@10.0.0.8)";
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        e.Handled = true;
        if (RemoteConnections.Read(Input.Text, _kind, out var error) is not { } remote || !RemoteConnections.TryAdd(Remotes, remote, out error))
        {
            Say(error, true);
            return;
        }
        Input.Clear();
        _ctx.Save();
        Render();
    }

    private void Say(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, isError ? ToolRow.Warn : ToolRow.Muted);
        StatusText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Say("", false);
    }
}
