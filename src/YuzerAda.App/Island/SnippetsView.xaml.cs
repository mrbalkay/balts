using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YuzerAda.App.Services;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Tools;

namespace YuzerAda.App.Island;

/// <summary>Tek tıkla kopyalanan hazır metinler.</summary>
public partial class SnippetsView : UserControl
{
    private readonly IslandContext _ctx;
    private Snippet? _editing;

    public SnippetsView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) => Render();
    }

    public event Action? TypingRequested;

    /// <summary>Yazma bitti; ada klavyeyi önceki pencereye geri versin.</summary>
    public event Action? TypingEnded;

    /// <summary>Yarım kalmış bir metin var; başka bölüme geçince kaybolmasın.</summary>
    public bool IsEditing => EditView.Visibility == Visibility.Visible;

    private List<Snippet> Items => _ctx.Settings.Tools.Snippets;

    private void Render(string? status = null)
    {
        StatusText.Text = status ?? (Items.Count == 0 ? "Hazır metin yok" : $"{Items.Count} metin · tıkla, kopyalansın");
        EmptyText.Visibility = Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Rows.Children.Clear();
        foreach (var item in Items)
        {
            var row = new ToolRow(this, item.Name, Snippets.Preview(item.Text), "", ToolRow.Idle, false, 0,
                ToolRow.Button(this, "\uE711", "Sil", $"Metni sil: {item.Name}", () => Remove(item)),
                ToolRow.Button(this, "\uE70F", "Düzenle", $"Metni düzenle: {item.Name}", () => Edit(item)));
            row.View.ToolTip = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 380, MaxHeight = 260 };
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Render(ClipboardService.TryCopy(Snippets.Expand(item.Text, DateTime.Now)) ? $"“{item.Name}” kopyalandı · Ctrl+V ile yapıştır" : "Pano kullanımda, yeniden dene");
            };
            Rows.Children.Add(row.View);
        }
    }

    private void Remove(Snippet item)
    {
        Items.Remove(item);
        _ctx.Save();
        Render($"“{item.Name}” silindi");
    }

    private void Edit(Snippet? item)
    {
        _editing = item;
        (NameBox.Text, TextBoxBody.Text, ErrorText.Text) = (item?.Name ?? "", item?.Text ?? "", "");
        ShowEditor(true);
        TypingRequested?.Invoke();
        // Ada klavyeyi aldıktan sonra imleç metne geçer.
        Dispatcher.BeginInvoke(() => (item is null ? NameBox : TextBoxBody).Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void ShowEditor(bool on)
    {
        EditView.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        ListView.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnNew(object sender, RoutedEventArgs e) => Edit(null);

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        ShowEditor(false);
        TypingEnded?.Invoke();
    }

    private void OnSave(object sender, RoutedEventArgs e) => Save();

    private void OnBodyKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        Save();
    }

    private void Save()
    {
        var (before, hotkeys) = (_editing?.Name, _ctx.Settings.Tools.Hotkeys);
        if (!Snippets.TrySave(Items, NameBox.Text, TextBoxBody.Text, before, out var error))
        {
            ErrorText.Text = error;
            ErrorText.SetResourceReference(TextBlock.ForegroundProperty, ToolRow.Warn);
            return;
        }
        // Kısayol metnin adına bağlıdır; ad değişince yenisine geçer.
        if (before is not null && before != _editing!.Name && hotkeys.Remove("text:" + before, out var keys)) hotkeys[PaletteCatalog.SnippetId(_editing)] = keys;
        _ctx.Save();
        ShowEditor(false);
        Render("Kaydedildi");
        TypingEnded?.Invoke();
    }

    private void OnBoxPress(object sender, MouseButtonEventArgs e) => TypingRequested?.Invoke();

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        NameHint.Visibility = NameBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        TextHint.Visibility = TextBoxBody.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Text = "";
    }
}
