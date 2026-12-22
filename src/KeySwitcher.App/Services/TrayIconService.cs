using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using KeySwitcher.App.Native;
using KeySwitcher.Core.Models;

namespace KeySwitcher.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _toggleAutoItem;
    private readonly ToolStripMenuItem _excludeActiveItem;
    private readonly ToolStripMenuItem _donateItem;
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly Dictionary<LanguageCode, ToolStripMenuItem> _langItems = new();
    private UiStrings _strings;
    private Icon? _currentIcon;
    private LanguageCode _lastDisplayedLang = LanguageCode.Unknown;
    private bool _lastAutoState = true;

    public event Action? OpenSettingsRequested;
    public event Action? ToggleAutoSwitchRequested;
    public event Action? ExcludeActiveWindowRequested;
    public event Action<LanguageCode>? SwitchLayoutRequested;
    public event Action? ExitRequested;

    public TrayIconService(bool autoSwitchEnabled, UiStrings strings)
    {
        _strings = strings;
        _notifyIcon = new NotifyIcon
        {
            Visible = true,
            Text = "KeySwitcher"
        };

        var menu = new ContextMenuStrip();

        _toggleAutoItem = new ToolStripMenuItem
        {
            Checked = autoSwitchEnabled
        };
        _toggleAutoItem.Click += (_, _) => ToggleAutoSwitchRequested?.Invoke();
        menu.Items.Add(_toggleAutoItem);
        menu.Items.Add(new ToolStripSeparator());

        foreach (var lang in new[] { LanguageCode.En, LanguageCode.Ru, LanguageCode.Uk, LanguageCode.Pl })
        {
            var item = new ToolStripMenuItem($"{lang.ShortCode()} — {lang.DisplayName()}");
            var captured = lang;
            item.Click += (_, _) => SwitchLayoutRequested?.Invoke(captured);
            _langItems[lang] = item;
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());

        _excludeActiveItem = new ToolStripMenuItem(_strings.TrayExcludeActive);
        _excludeActiveItem.Click += (_, _) => ExcludeActiveWindowRequested?.Invoke();
        menu.Items.Add(_excludeActiveItem);

        _settingsItem = new ToolStripMenuItem(_strings.TraySettings);
        _settingsItem.Font = new Font(_settingsItem.Font, FontStyle.Bold);
        _settingsItem.Click += (_, _) => OpenSettingsRequested?.Invoke();
        menu.Items.Add(_settingsItem);

        _donateItem = new ToolStripMenuItem(_strings.BtnDonate);
        _donateItem.Click += (_, _) => UiLocalizer.OpenDonatePage();
        menu.Items.Add(_donateItem);

        _exitItem = new ToolStripMenuItem(_strings.TrayExit);
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();
        menu.Items.Add(_exitItem);

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => OpenSettingsRequested?.Invoke();

        UpdateState(LanguageCode.En, autoSwitchEnabled, force: true);
    }

    public void SetStrings(UiStrings strings)
    {
        _strings = strings;
        _excludeActiveItem.Text = strings.TrayExcludeActive;
        _settingsItem.Text = strings.TraySettings;
        _donateItem.Text = strings.BtnDonate;
        _exitItem.Text = strings.TrayExit;
        UpdateState(_lastDisplayedLang, _lastAutoState, force: true);
    }

    public void ShowNotification(string title, string text, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _notifyIcon.ShowBalloonTip(2500, title, text, icon);
    }

    public void UpdateState(LanguageCode currentLang, bool autoSwitchEnabled, bool force = false)
    {
        if (!force && currentLang == _lastDisplayedLang && autoSwitchEnabled == _lastAutoState)
            return;

        _lastDisplayedLang = currentLang;
        _lastAutoState = autoSwitchEnabled;

        _toggleAutoItem.Checked = autoSwitchEnabled;
        _toggleAutoItem.Text = autoSwitchEnabled ? _strings.TrayAutoOn : _strings.TrayAutoPaused;

        foreach (var (lang, item) in _langItems)
            item.Checked = lang == currentLang;

        string stateText = autoSwitchEnabled ? _strings.TrayStatusAutoOn : _strings.TrayStatusPaused;
        _notifyIcon.Text = $"KeySwitcher [{currentLang.ShortCode()}] — {stateText}";

        var newIcon = CreateBadgeIcon(currentLang, autoSwitchEnabled);
        var oldIcon = _currentIcon;
        _currentIcon = newIcon;
        _notifyIcon.Icon = newIcon;
        oldIcon?.Dispose();
    }

    private static Icon CreateBadgeIcon(LanguageCode lang, bool active)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color bg = !active
            ? Color.FromArgb(95, 102, 114)
            : lang switch
            {
                LanguageCode.En => Color.FromArgb(37, 99, 235),
                LanguageCode.Ru => Color.FromArgb(185, 28, 28),
                LanguageCode.Uk => Color.FromArgb(2, 132, 199),
                LanguageCode.Pl => Color.FromArgb(220, 38, 38),
                _ => Color.FromArgb(71, 85, 105)
            };

        using (var path = CreateRoundedRect(new Rectangle(1, 1, 30, 30), 7))
        using (var brush = new SolidBrush(bg))
        {
            g.FillPath(brush, path);
        }

        // Accent bottom bar for UK (yellow) and PL (white)
        if (active && lang is LanguageCode.Uk or LanguageCode.Pl)
        {
            Color accent = lang == LanguageCode.Uk
                ? Color.FromArgb(250, 204, 21)
                : Color.White;
            using var accentBrush = new SolidBrush(accent);
            g.FillRectangle(accentBrush, 4, 25, 24, 4);
        }

        string label = lang == LanguageCode.Unknown ? "--" : lang.ShortCode();
        using var font = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point);
        var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(label, font, Brushes.White, new RectangleF(0, -1, 32, 31), sf);

        nint hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            Win32Interop.DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
