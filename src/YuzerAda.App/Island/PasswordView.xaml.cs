using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.App.Services;
using YuzerAda.Core.Tools;

namespace YuzerAda.App.Island;

/// <summary>Parola üretici.</summary>
public partial class PasswordView : UserControl
{
    private readonly IslandContext _ctx;
    private readonly DispatcherTimer _copied = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private bool _changed;

    public PasswordView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        _copied.Tick += (_, _) => EndCopied();
        Loaded += (_, _) => Create();
        Unloaded += (_, _) =>
        {
            EndCopied();
            PasswordText.Text = ""; // Ada kapanınca ekrandan ve bellekten gitsin.
            // Basılı tutulan düğme her adımda diske yazmasın.
            if (_changed) _ctx.Save();
            _changed = false;
        };
    }

    private PasswordOptions Options => _ctx.Settings.Tools.Password;

    private void Create()
    {
        EndCopied();
        PasswordText.Text = PasswordMaker.Create(Options);
        LengthText.Text = Options.Length.ToString();
        StrengthText.Text = "Güç: " + PasswordMaker.Strength(Options);
        foreach (var (button, on) in new[] { (UpperButton, Options.Upper), (DigitsButton, Options.Digits), (SymbolsButton, Options.Symbols) })
        {
            if (on) button.SetResourceReference(BackgroundProperty, "IslandSelected");
            else button.ClearValue(BackgroundProperty);
        }
    }

    private void Change(Action change)
    {
        change();
        _changed = true;
        Create();
    }

    private void Resize(int by) => Change(() => Options.Length = Math.Clamp(Options.Length + by, PasswordOptions.MinLength, PasswordOptions.MaxLength));

    private void OnShorter(object sender, RoutedEventArgs e) => Resize(-1);
    private void OnLonger(object sender, RoutedEventArgs e) => Resize(1);
    private void OnNew(object sender, RoutedEventArgs e) => Create();

    private void OnToggle(object sender, RoutedEventArgs e) => Change(() =>
    {
        if (sender == UpperButton) Options.Upper = !Options.Upper;
        else if (sender == DigitsButton) Options.Digits = !Options.Digits;
        else Options.Symbols = !Options.Symbols;
    });

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (!ClipboardService.TryCopy(PasswordText.Text, isSecret: true))
        {
            StrengthText.Text = "Pano kullanımda, yeniden dene";
            return;
        }
        CopyButton.Content = "\uE73E";
        _copied.Stop();
        _copied.Start();
    }

    private void EndCopied()
    {
        _copied.Stop();
        CopyButton.Content = "\uE8C8";
    }
}
