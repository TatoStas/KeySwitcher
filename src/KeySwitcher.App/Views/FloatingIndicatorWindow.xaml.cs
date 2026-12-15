using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using KeySwitcher.Core.Models;

namespace KeySwitcher.App.Views;

public partial class FloatingIndicatorWindow : Window
{
    private readonly DispatcherTimer _hideTimer;

    public FloatingIndicatorWindow()
    {
        InitializeComponent();
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
    }

    public void ShowSwitch(LanguageCode targetLang, string oldText, string newText)
    {
        LangCodeText.Text = targetLang.ShortCode();
        LangBadge.Background = targetLang switch
        {
            LanguageCode.En => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 37, 99, 235)),
            LanguageCode.Ru => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 185, 28, 28)),
            LanguageCode.Uk => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 2, 132, 199)),
            LanguageCode.Pl => new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 220, 38, 38)),
            _ => new SolidColorBrush(System.Windows.Media.Color.FromArgb(200, 71, 85, 105))
        };

        SwitchSummaryText.Text = string.IsNullOrEmpty(oldText)
            ? $"→ {newText}"
            : $"{oldText} → {newText}";

        var workArea = SystemParameters.WorkArea;
        Show();
        UpdateLayout();
        Left = workArea.Right - ActualWidth - 10;
        Top = workArea.Bottom - ActualHeight - 10;

        _hideTimer.Stop();
        _hideTimer.Start();
    }
}
