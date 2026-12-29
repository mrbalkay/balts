using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Domain;
using YuzerAda.Core.Tools;

namespace YuzerAda.App.Island;

/// <summary>Bir hesabın parolasını değiştirmeden önce hesabı, parolayı ve seçenekleri gösterir. Parola hiçbir yere yazılmaz.</summary>
public partial class PasswordResetWindow : Window
{
    private readonly AdUser _user;
    private readonly DirectoryClient _client;
    private readonly PasswordOptions _options;
    private bool _busy;

    public PasswordResetWindow(AdUser user, DirectoryClient client, PasswordOptions options)
    {
        (_user, _client, _options) = (user, client, options);
        InitializeComponent();
        WhoText.Text = $"{user.Name}  ({user.Account})";
        PathText.Text = user.Path[(user.Path.LastIndexOf('/') + 1)..];
        UnlockBox.IsChecked = user.State == AdState.Locked;
        if (user.NeverExpires)
        {
            // Windows, süresi dolmayan parolada bu isteği uygulamaz.
            (ChangeBox.IsChecked, ChangeBox.IsEnabled) = (false, false);
            ChangeBox.Content = "İlk oturumda değiştirme: süresi dolmayan parolada uygulanamaz";
        }
        PasswordBox.Text = PasswordMaker.Create(options);
        Loaded += (_, _) => PasswordBox.Focus();
        Closed += (_, _) => PasswordBox.Text = "";
    }

    /// <summary>Parola değişti.</summary>
    public bool Done { get; private set; }

    /// <summary>Ada kapanırken odağı temizler; o sırada odak buradaysa geri alınır (CommandEditWindow'daki gibi).</summary>
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (e.NewFocus is not null || !IsActive || e.OldFocus is not UIElement box) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (IsActive && Keyboard.FocusedElement is null) box.Focus();
        });
    }

    /// <summary>İstek sunucuya gittiyse sonucu görülmeden kapanmasın.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel |= _busy;
    }

    private async void OnApply(object sender, RoutedEventArgs e)
    {
        var password = PasswordBox.Text;
        if (_busy) return;
        if (password.Length == 0)
        {
            StatusText.Text = "Yeni parolayı yaz ya da üret.";
            return;
        }
        var (mustChange, unlock) = (ChangeBox.IsChecked == true, UnlockBox.IsChecked == true);
        SetBusy(true);
        try
        {
            await Task.Run(() => _client.SetPassword(_user, password, mustChange, unlock));
        }
        catch (PasswordHalfDoneException half)
        {
            Log.Error("Parola değişti, ek ayarlar yapılamadı", half);
            SetBusy(false);
            Finish(half.Message + " Kapatmadan önce parolayı kopyala.");
            return;
        }
        catch (Exception error)
        {
            Log.Error("Parola değiştirilemedi", error);
            SetBusy(false);
            StatusText.Text = DirectoryClient.Explain(error);
            return;
        }
        SetBusy(false);
        Finish("Parola değişti. Kapatmadan önce kopyala.");
    }

    /// <summary>Parola başka yerde yazmaz; kullanıcı kopyalayana kadar pencere açık kalır.</summary>
    private void Finish(string text)
    {
        Done = true;
        PasswordBox.IsReadOnly = true;
        CreateButton.Visibility = ApplyButton.Visibility = Visibility.Collapsed;
        ChangeBox.IsEnabled = UnlockBox.IsEnabled = false;
        CloseButton.Content = "Kapat";
        StatusText.Text = text;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ApplyButton.IsEnabled = PasswordBox.IsEnabled = CreateButton.IsEnabled = !busy;
        StatusText.Text = busy ? "Değiştiriliyor…" : "";
    }

    private void OnCreate(object sender, RoutedEventArgs e) => PasswordBox.Text = PasswordMaker.Create(_options);

    private void OnCopy(object sender, RoutedEventArgs e) =>
        CopyButton.Content = ClipboardService.TryCopy(PasswordBox.Text, isSecret: true) ? "Kopyalandı" : "Pano dolu";

    private void OnEdited(object sender, TextChangedEventArgs e)
    {
        CopyButton.Content = "Kopyala";
        StatusText.Text = "";
    }

    // IsCancel yalnızca ShowDialog ile açılan pencereyi kendiliğinden kapatır; bu pencere Show ile açılır.
    private void OnCancel(object sender, RoutedEventArgs e) => Close();
}
