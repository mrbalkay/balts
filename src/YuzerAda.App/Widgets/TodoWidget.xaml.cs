using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using YuzerAda.Core.Settings;
using YuzerAda.Core.Todo;

namespace YuzerAda.App.Widgets;

public partial class TodoWidget : UserControl
{
    private readonly AppSettings _settings;
    private readonly Action _save;

    public TodoWidget(AppSettings settings, Action save, WidgetManager widgets)
    {
        (_settings, _save) = (settings, save);
        InitializeComponent();
        // "bugün/yarın" ve gecikme rengi zamanla değişir.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (_, _) => Render();
        Loaded += (_, _) =>
        {
            timer.Start();
            widgets.DataChanged += Render;
            Render(); // Ada kapalıyken eklenen iş de görünsün.
        };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            widgets.DataChanged -= Render;
        };
        Render();
    }

    private void Render()
    {
        var now = DateTime.Now;
        ClearButton.Visibility = _settings.Todos.Any(t => t.Done) ? Visibility.Visible : Visibility.Hidden;
        var done = _settings.Todos.Count(t => t.Done);
        CountText.Text = _settings.Todos.Count == 0 ? "" : $"  {done}/{_settings.Todos.Count}";
        Progress.GlideTo(_settings.Todos.Count == 0 ? 0 : (double)done / _settings.Todos.Count);
        Rows.Children.Clear();
        foreach (var item in TodoRules.Sort(_settings.Todos)) Rows.Children.Add(Row(item, now));
    }

    private DockPanel Row(TodoItem item, DateTime now)
    {
        var remove = new Button { Style = (Style)FindResource("LinkButton"), Content = "×", Padding = new Thickness(6, 0, 6, 1), ToolTip = "Sil" };
        remove.Click += (_, _) => Change(() => _settings.Todos.Remove(item));
        DockPanel.SetDock(remove, Dock.Right);

        var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(TextBlock.ForegroundProperty, item.Done ? "MutedBrush" : "TextBrush");
        if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;
        var lines = new StackPanel { Children = { text } };
        if (item.Due is not null && !item.Done)
        {
            var due = new TextBlock { Text = TodoRules.DueText(item, now), FontSize = 11 };
            due.SetResourceReference(TextBlock.ForegroundProperty, TodoRules.IsOverdue(item, now) ? "WarnBrush" : "TodoBrush");
            lines.Children.Add(due);
        }

        var check = new CheckBox { IsChecked = item.Done, Content = lines, Margin = new Thickness(2, 3, 0, 4), Cursor = Cursors.Hand };
        AutomationProperties.SetName(check, item.Text);
        check.Click += (_, _) => Change(() => item.Done = check.IsChecked == true);
        return new DockPanel { Children = { remove, check } };
    }

    private void Change(Action action)
    {
        action();
        _save();
        Render();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(Input.Text)) return;
        var item = TodoParser.Parse(Input.Text, DateTime.Now);
        Input.Clear();
        Change(() => _settings.Todos.Add(item));
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) =>
        Hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnClearDone(object sender, RoutedEventArgs e) => Change(() => _settings.Todos.RemoveAll(t => t.Done));
}
