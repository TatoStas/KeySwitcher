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
    private readonly Dictionary<(LanguageCode Lang, bool Active), Icon> _iconCache = new();
    private UiStrings _strings;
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
        if (currentLang == LanguageCode.Unknown && _lastDisplayedLang != LanguageCode.Unknown)
            currentLang = _lastDisplayedLang;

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

        var iconKey = (currentLang, autoSwitchEnabled);
        if (!_iconCache.TryGetValue(iconKey, out var cachedIcon))
        {
            cachedIcon = CreateBadgeIcon(currentLang, autoSwitchEnabled);
            _iconCache[iconKey] = cachedIcon;
        }

        if (!ReferenceEquals(_notifyIcon.Icon, cachedIcon))
            _notifyIcon.Icon = cachedIcon;
        if (!_notifyIcon.Visible)
            _notifyIcon.Visible = true;
    }

    private static Icon CreateBadgeIcon(LanguageCode lang, bool active)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var (topColor, bottomColor) = !active
            ? (Color.FromArgb(100, 116, 139), Color.FromArgb(71, 85, 105))
            : lang switch
            {
                LanguageCode.En => (Color.FromArgb(59, 130, 246), Color.FromArgb(29, 78, 216)),
                LanguageCode.Ru => (Color.FromArgb(220, 38, 38), Color.FromArgb(153, 27, 27)),
                LanguageCode.Uk => (Color.FromArgb(14, 165, 233), Color.FromArgb(3, 105, 161)),
                LanguageCode.Pl => (Color.FromArgb(239, 68, 68), Color.FromArgb(185, 28, 28)),
                _ => (Color.FromArgb(71, 85, 105), Color.FromArgb(51, 65, 85))
            };

        var rect = new Rectangle(1, 1, 30, 30);
        using (var path = CreateRoundedRect(rect, 7))
        {
            using var bgBrush = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.Vertical);
            g.FillPath(bgBrush, path);

            // Accent bottom flag bar for UA (yellow) and PL (white)
            if (active && lang is LanguageCode.Uk or LanguageCode.Pl)
            {
                g.SetClip(path);
                Color accent = lang == LanguageCode.Uk
                    ? Color.FromArgb(250, 204, 21)
                    : Color.White;
                using var accentBrush = new SolidBrush(accent);
                g.FillRectangle(accentBrush, 0, 25, 32, 7);
                g.ResetClip();
            }

            // Subtle glass rim border
            using var borderPen = new Pen(Color.FromArgb(110, 255, 255, 255), 1.2f);
            g.DrawPath(borderPen, path);
        }

        string label = lang == LanguageCode.Unknown ? "--" : lang.ShortCode();
        using var font = new Font("Segoe UI", 11.2f, FontStyle.Bold, GraphicsUnit.Point);
        var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        float textY = active && lang is LanguageCode.Uk or LanguageCode.Pl ? -2f : -0.5f;
        var textRect = new RectangleF(0, textY, 32, 30);
        using var shadowBrush = new SolidBrush(Color.FromArgb(95, 0, 0, 0));
        g.DrawString(label, font, shadowBrush, new RectangleF(0, textY + 1f, 32, 30), sf);
        g.DrawString(label, font, Brushes.White, textRect, sf);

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
        foreach (var icon in _iconCache.Values)
            icon.Dispose();
        _iconCache.Clear();
    }
}
