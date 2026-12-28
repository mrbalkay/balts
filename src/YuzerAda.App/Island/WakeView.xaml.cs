using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Net;

namespace YuzerAda.App.Island;

/// <summary>Kapalı bilgisayarları ağdan uyandırır (Wake-on-LAN).</summary>
public partial class WakeView : UserControl
{
    private readonly IslandContext _ctx;
    private bool _looking;

    public WakeView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) => Render();
    }

    public event Action? TypingRequested;

    private List<WakeDevice> Devices => _ctx.Settings.Tools.WakeDevices;

    private void Render()
    {
        EmptyText.Visibility = Devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var device in Devices)
        {
            var row = new ToolRow(this, device.Name, device.Name == device.Mac ? "" : device.Mac, "Uyandır", ToolRow.Idle, false, 80,
                ToolRow.Button(this, "\uE711", "Kaldır", $"Cihazı kaldır: {device.Name}", () =>
                {
                    Devices.Remove(device);
                    _ctx.Save();
                    Render();
                }));
            row.View.ToolTip = "Tıkla: uyandırma isteği gönder";
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Wake(device);
            };
            Rows.Children.Add(row.View);
        }
    }

    private async void Wake(WakeDevice device)
    {
        try
        {
            var sent = await Task.Run(() => WakeSender.Send(device.Mac));
            Say(sent ? $"{device.Name}: istek gönderildi. Açılması bir iki dakika sürebilir." : "Ağ bağlantısı yok.", !sent);
        }
        catch (Exception e)
        {
            Log.Error("Uyandırma isteği gönderilemedi", e);
            Say("İstek gönderilemedi.", true);
        }
    }

    private async void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _looking || string.IsNullOrWhiteSpace(Input.Text)) return;
        e.Handled = true;
        if (WakeOnLan.Read(Input.Text) is not var (name, mac, ip))
        {
            Say("Anlaşılamadı. Örnek: NAS = 00:11:22:33:44:55 ya da NAS = 192.168.1.20", true);
            return;
        }
        _looking = true;
        try
        {
            if (mac is null)
            {
                Say($"{ip} ağda aranıyor…", false);
                mac = await WakeSender.FindMacAsync(ip!);
                if (mac is null)
                {
                    Say($"{ip} yanıt vermedi. Cihaz açık ve aynı ağda olmalı; değilse MAC adresini yaz.", true);
                    return;
                }
            }
            if (!WakeOnLan.TryAdd(Devices, name, mac, out var error))
            {
                Say(error, true);
                return;
            }
            Input.Clear();
            Say("", false);
            _ctx.Save();
            Render();
        }
        catch (Exception ex)
        {
            Log.Error("Cihaz eklenemedi", ex);
            Say("Cihaz eklenemedi.", true);
        }
        finally
        {
            _looking = false;
        }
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
        if (!_looking) Say("", false);
    }
}
