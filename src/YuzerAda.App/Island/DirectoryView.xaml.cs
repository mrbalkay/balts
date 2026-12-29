using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Domain;

namespace YuzerAda.App.Island;

/// <summary>Active Directory'de kullanıcı arama, kilit açma ve parola sıfırlama.</summary>
public partial class DirectoryView : UserControl
{
    private static PasswordResetWindow? _reset; // Ada kapansa da pencere açık kalır; bitmemiş iki pencere birden durmasın.

    private readonly IslandContext _ctx;
    private List<AdUser> _users = [];
    private string? _open;
    private string? _asking; // Kilidini açma onayı beklenen hesap.
    private bool _lockedOnly;
    private string _searched = "";
    private int _turn;
    private string? _news; // Ada kapalıyken değişen parola; ada açılınca liste yenilenir.

    public DirectoryView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) =>
        {
            if (_news is { } news) Search(news);
        };
    }

    public event Action? TypingRequested;

    private DirectoryClient Client => new(_ctx.Settings.Tools.DirectoryServer);

    private async void Search(string done = "")
    {
        var turn = ++_turn;
        _news = null;
        var (client, text, locked) = (Client, _searched, _lockedOnly);
        Say("Aranıyor…", false);
        try
        {
            var users = await Task.Run(() => locked ? client.FindLocked() : client.Find(text));
            if (turn != _turn) return; // Bu sırada yeni arama başladı.
            _users = users;
            _asking = null;
            if (users.Count == 1) _open = users[0].Path;
            Say(done.Length > 0 ? done
                : users.Count == 0 ? locked ? "Kilitli hesap yok." : $"“{text}” bulunamadı."
                : users.Count >= DirectoryClient.Limit && !locked ? $"İlk {users.Count} sonuç; aramayı daralt." : "", false);
        }
        catch (Exception e)
        {
            Log.Error("Active Directory aranamadı", e);
            if (turn != _turn) return;
            _users = [];
            Say((done.Length > 0 ? done + " Liste yenilenemedi: " : "") + DirectoryClient.Explain(e), true);
        }
        Render();
    }

    private void Render()
    {
        EmptyText.Visibility = _users.Count == 0 && StatusText.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var user in _users)
        {
            var row = new ToolRow(this, user.Name, user.Account, AdText.State(user.State), Dot(user.State), user.State != AdState.Normal, 150);
            row.View.ToolTip = "Tıkla: ayrıntı ve işlemler";
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _open = _open == user.Path ? null : user.Path;
                _asking = null;
                Render();
            };
            Rows.Children.Add(row.View);
            if (_open == user.Path) Rows.Children.Add(Detail(user));
        }
    }

    private static string Dot(AdState state) => state switch
    {
        AdState.Normal => ToolRow.Good,
        AdState.Locked => ToolRow.Bad,
        AdState.Disabled => ToolRow.Idle,
        _ => ToolRow.Warn,
    };

    private StackPanel Detail(AdUser user)
    {
        var panel = new StackPanel { Margin = new Thickness(26, 2, 8, 8) };
        foreach (var text in AdText.Details(user))
        {
            var line = new TextBlock { Text = text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
            line.SetResourceReference(TextBlock.ForegroundProperty, ToolRow.Muted);
            panel.Children.Add(line);
        }
        var actions = new WrapPanel { ItemHeight = 34, Margin = new Thickness(0, 4, 0, 0) };
        void Action(string text, Action run)
        {
            var chip = new Button { Style = (Style)FindResource("Chip"), Content = text };
            chip.Click += (_, _) => run();
            actions.Children.Add(chip);
        }
        if (_asking == user.Path)
        {
            // Onay, ilk düğmenin yerinde durmaz: çift tıklama kilidi açmasın.
            Action("Vazgeç", () => Ask(null));
            Action($"{user.Account}: kilidi açmayı onayla", () => Unlock(user));
        }
        else
        {
            if (user.State == AdState.Locked) Action("Kilidi aç…", () => Ask(user.Path));
            Action("Parolayı sıfırla…", () => ResetPassword(user));
        }
        panel.Children.Add(actions);
        return panel;
    }

    private void Ask(string? path)
    {
        _asking = path;
        Render();
    }

    private async void Unlock(AdUser user)
    {
        _asking = null;
        Say("Kilit açılıyor…", false);
        Render();
        try
        {
            var client = Client;
            await Task.Run(() => client.Unlock(user));
            Search($"{user.Name}: kilit açıldı.");
        }
        catch (Exception e)
        {
            Log.Error("Hesap kilidi açılamadı", e);
            Say(DirectoryClient.Explain(e), true);
        }
    }

    private void ResetPassword(AdUser user)
    {
        if (_reset is { Done: false }) _reset.Close(); // Biten pencerede kopyalanmamış parola olabilir; onu kullanıcı kapatır.
        var window = _reset = new PasswordResetWindow(user, Client, _ctx.Settings.Tools.Password);
        window.Closed += (_, _) =>
        {
            if (_reset == window) _reset = null;
            if (!window.Done) return;
            var news = $"{user.Name}: parola değişti.";
            if (IsLoaded) Search(news);
            else _news = news;
        };
        window.Show();
        window.Activate();
    }

    private void Say(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, isError ? ToolRow.Warn : ToolRow.Muted);
        StatusText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (text.Length > 0) EmptyText.Visibility = Visibility.Collapsed;
    }

    private void OnLocked(object sender, RoutedEventArgs e)
    {
        (_lockedOnly, _open) = (true, null);
        Search();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        // Bir iki harfle bütün etki alanı aranmasın.
        if (Input.Text.Trim().Length < 2)
        {
            Say("En az iki harf yaz.", true);
            return;
        }
        (_searched, _lockedOnly, _open) = (Input.Text, false, null);
        Search();
    }

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnTextChanged(object sender, TextChangedEventArgs e) => Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
}
