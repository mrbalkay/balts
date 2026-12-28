using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Net;

namespace YuzerAda.App.Island;

/// <summary>Alt ağ hesaplayıcı; yazdıkça hesaplar.</summary>
public partial class SubnetView : UserControl
{
    public SubnetView()
    {
        InitializeComponent();
        Render();
    }

    public event Action? TypingRequested;

    private void Render()
    {
        var subnet = Subnet.Parse(Input.Text);
        Result.Text = subnet?.Describe() ?? "";
        CopyButton.Visibility = subnet is null ? Visibility.Collapsed : Visibility.Visible;
        CopyButton.Content = "\uE8C8";
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Message.Text = subnet is not null ? ""
            : Input.Text.Trim().Length == 0 ? "Ağ ve yayın adresi, maske, kullanılabilir aralık ve cihaz sayısı burada görünür. Maske yazılmazsa /24 sayılır."
            : "IPv4 adresi ve maske yaz: 192.168.1.10/24";
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) => Render();

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (ClipboardService.TryCopy(Result.Text)) CopyButton.Content = "\uE73E";
    }
}
