using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Kullanıcıdan yeni bir hızlı komut alır. Ada klavye almadığı için ayrı penceredir.</summary>
public partial class CommandEditWindow : Window
{
    private readonly Func<QuickCommand, string?> _accept;

    /// <param name="accept">Komut eklendiyse null, eklenmediyse pencerede gösterilecek nedeni döndürür.</param>
    public CommandEditWindow(Func<QuickCommand, string?> accept)
    {
        _accept = accept;
        InitializeComponent();
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>
    /// Ada kapanırken klavye odağını temizler (Keyboard.ClearFocus); odak o sırada bu penceredeyse o da gider ve
    /// yazılanlar hiçbir yere ulaşmaz. Pencere etkinken odak boşa düşerse eski yerine geri verilir.
    /// </summary>
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (e.NewFocus is not null || !IsActive || e.OldFocus is not UIElement box) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (IsActive && Keyboard.FocusedElement is null) box.Focus();
        });
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var (name, target) = (NameBox.Text.Trim(), Unquote(TargetBox.Text.Trim()));
        if (name.Length == 0)
        {
            Fail("Komuta bir ad ver.", NameBox);
            return;
        }
        if (target.Length == 0)
        {
            Fail("Çalışacak programı veya dosyayı yaz.", TargetBox);
            return;
        }
        var error = _accept(new QuickCommand { Name = name, Target = target, Arguments = ArgumentsBox.Text.Trim(), Admin = AdminBox.IsChecked == true });
        if (error is null) Close();
        else Fail(error, NameBox);
    }

    private void Fail(string message, TextBox box)
    {
        ErrorText.Text = message;
        box.Focus();
        box.SelectAll();
    }

    /// <summary>Gezgin'in "Yol olarak kopyala"sı yolu tırnak içinde verir; kabuk tırnaklı yolu bulamaz.</summary>
    private static string Unquote(string path) =>
        path.Length > 1 && path[0] == '"' && path.IndexOf('"', 1) == path.Length - 1 ? path[1..^1].Trim() : path;

    private void OnEdited(object sender, TextChangedEventArgs e) => ErrorText.Text = "";

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            RestoreDirectory = true, Title = "Çalıştırılacak program veya dosya", CheckFileExists = true, DereferenceLinks = false,
            Filter = "Programlar ve betikler|*.exe;*.msc;*.cpl;*.bat;*.cmd;*.ps1;*.lnk|Tüm dosyalar|*.*",
        };
        if (dialog.ShowDialog(this) != true) return;
        TargetBox.Text = dialog.FileName;
        if (NameBox.Text.Trim().Length == 0) NameBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
    }

    // IsCancel yalnızca ShowDialog ile açılan pencereyi kendiliğinden kapatır; bu pencere Show ile açılır.
    private void OnCancel(object sender, RoutedEventArgs e) => Close();
}
