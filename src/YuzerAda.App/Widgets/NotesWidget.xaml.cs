using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Widgets;

public partial class NotesWidget : UserControl
{
    public NotesWidget(AppSettings settings, Action save)
    {
        InitializeComponent();
        Editor.Text = settings.Notes;
        ShowHint();

        var pending = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        void Flush()
        {
            if (!pending.IsEnabled) return;
            pending.Stop();
            save();
        }
        pending.Tick += (_, _) => Flush();
        Editor.TextChanged += (_, _) =>
        {
            settings.Notes = Editor.Text;
            ShowHint();
            pending.Stop();
            pending.Start();
        };
        Unloaded += (_, _) => Flush();
    }

    private void ShowHint() => Hint.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
}
