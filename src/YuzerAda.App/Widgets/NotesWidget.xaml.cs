using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Widgets;

public partial class NotesWidget : UserControl
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly DispatcherTimer _pending = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly WidgetManager _widgets;
    private int _page;
    private bool _loading;

    public NotesWidget(AppSettings settings, Action save, WidgetManager widgets)
    {
        (_settings, _save, _widgets) = (settings, save, widgets);
        InitializeComponent();
        _pending.Tick += (_, _) => Flush();
        Editor.TextChanged += (_, _) =>
        {
            ShowHint();
            if (_loading) return;
            if (_page == 0) _settings.Notes = Editor.Text;
            else _settings.MoreNotes[_page - 1] = Editor.Text;
            _pending.Stop();
            _pending.Start();
        };
        // Not dışarıdan eklenince kutudaki eski metin üzerine yazılmasın.
        void Reload() => ShowPage(widgets.NotesPage);
        Loaded += (_, _) =>
        {
            widgets.DataChanged += Reload;
            Reload(); // Ada kapalıyken eklenen not da görünsün.
        };
        Unloaded += (_, _) =>
        {
            widgets.DataChanged -= Reload;
            Flush();
        };
        ShowPage(widgets.NotesPage);
    }

    private int PageCount => _settings.MoreNotes.Count + 1;

    private void ShowPage(int page)
    {
        Flush();
        var samePage = page == _page;
        _widgets.NotesPage = _page = Math.Clamp(page, 0, PageCount - 1);
        var text = _page == 0 ? _settings.Notes : _settings.MoreNotes[_page - 1];
        if (Editor.Text != text)
        {
            var caret = Editor.CaretIndex;
            _loading = true;
            Editor.Text = text;
            _loading = false;
            if (samePage) Editor.CaretIndex = Math.Min(caret, text.Length);
            samePage = false;
        }
        if (!samePage)
        {
            // Geri al (Ctrl+Z) önceki sayfanın metnini getirmesin.
            Editor.IsUndoEnabled = false;
            Editor.IsUndoEnabled = true;
        }
        ShowHint();
        PageText.Text = $"{_page + 1}/{PageCount}";
        foreach (var part in (UIElement[])[PreviousButton, PageText, NextButton, DeleteButton])
            part.Visibility = PageCount > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Flush()
    {
        if (!_pending.IsEnabled) return;
        _pending.Stop();
        _save();
    }

    private void ShowHint() => Hint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnPrevious(object sender, RoutedEventArgs e) => ShowPage((_page + PageCount - 1) % PageCount);

    private void OnNext(object sender, RoutedEventArgs e) => ShowPage((_page + 1) % PageCount);

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        _settings.MoreNotes.Add("");
        _save();
        ShowPage(PageCount - 1);
        Editor.Focus();
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Editor.Text.Trim().Length > 0 && MessageBox.Show("Bu not sayfası silinsin mi? Geri alınamaz.", "Yüzer Ada",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (_page > 0)
        {
            _settings.MoreNotes.RemoveAt(_page - 1);
        }
        else
        {
            _settings.Notes = _settings.MoreNotes[0];
            _settings.MoreNotes.RemoveAt(0);
        }
        _save();
        ShowPage(_page);
    }
}
