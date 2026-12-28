using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using YuzerAda.App.Services;
using YuzerAda.Core.Display;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Başlat menüsündeki uygulamalardan veya dosyalardan kısayol seçtirir. Ada klavye almadığı için ayrı penceredir.</summary>
public partial class AppPickerWindow : Window
{
    private readonly Action<AppShortcut> _chosen;
    private readonly Action<string> _fileChosen;
    private List<AppShortcut> _all = [];

    public AppPickerWindow(Action<AppShortcut> chosen, Action<string> fileChosen)
    {
        (_chosen, _fileChosen) = (chosen, fileChosen);
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            Query.Focus();
            try { _all = await ShellApps.ListAsync(); }
            catch (Exception e) { Log.Error("Uygulamalar listelenemedi", e); }
            Filter();
        };
    }

    private void Filter()
    {
        var query = Query.Text.Trim();
        var compare = Format.Turkish.CompareInfo;
        Apps.ItemsSource = _all.Where(a => compare.IndexOf(a.Name, query, System.Globalization.CompareOptions.IgnoreCase) >= 0).ToList();
        Status.Text = Apps.Items.Count == 0 ? "Bulunamadı. “Dosya seç…” ile ekleyebilirsin." : "";
    }

    private void Choose(object? item)
    {
        if (item is not AppShortcut app) return;
        _chosen(app);
        Close();
    }

    private void OnQueryChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_all.Count > 0) Filter();
    }

    private void OnQueryKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Apps.Items.Count > 0) Choose(Apps.Items[0]);
        else if (e.Key == Key.Escape) Close();
        else if (e.Key == Key.Down) Apps.Focus();
    }

    private void OnAppKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Choose(Apps.SelectedItem);
        else if (e.Key == Key.Escape) Close();
    }

    private void OnAppClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Apps, (DependencyObject)e.OriginalSource) is ListBoxItem item) Choose(item.DataContext);
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            RestoreDirectory = true, Title = "Kısayolu eklenecek dosya", CheckFileExists = true, DereferenceLinks = false,
            Filter = "Uygulamalar|*.exe;*.lnk;*.url|Tüm dosyalar|*.*",
        };
        if (dialog.ShowDialog(this) != true) return;
        _fileChosen(dialog.FileName);
        Close();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
