using Lyrixound.Configuration;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using NLog;
using System;
using System.Windows;
using System.Windows.Media;

namespace Lyrixound.Services;

public class ThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static readonly Color LightPrimary = Color.FromRgb(0x67, 0x3A, 0xB7);
    private static readonly Color DarkPrimary = Color.FromRgb(0xB3, 0x88, 0xFF);

    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
    private readonly Settings _settings;
    private bool? _appliedDark;

    public ThemeService(Settings settings)
    {
        _settings = settings;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        Apply();
    }

    public event EventHandler ThemeChanged;

    public AppTheme ThemeMode => _settings.ThemeMode;

    public bool IsDarkThemeActive => ResolveDark(ThemeMode);

    public void SetThemeMode(AppTheme mode)
    {
        _settings.ThemeMode = mode;
        Apply();
    }

    public void Apply()
    {
        var app = Application.Current;
        if (app == null)
        {
            return;
        }

        if (app.Dispatcher.CheckAccess())
        {
            ApplyCore();
        }
        else
        {
            app.Dispatcher.Invoke(ApplyCore);
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_settings.ThemeMode != AppTheme.Auto)
            return;

        if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color)
            return;

        var app = Application.Current;
        if (app == null || app.Dispatcher.HasShutdownStarted)
            return;

        app.Dispatcher.BeginInvoke(Apply);
    }

    private void ApplyCore()
    {
        var dark = IsDarkThemeActive;
        if (_appliedDark == dark)
        {
            return;
        }

        var paletteHelper = new PaletteHelper();
        var theme = paletteHelper.GetTheme();
        theme.SetBaseTheme(dark ? BaseTheme.Dark : BaseTheme.Light);
        theme.SetPrimaryColor(dark ? DarkPrimary : LightPrimary);
        paletteHelper.SetTheme(theme);
        _appliedDark = dark;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool ResolveDark(AppTheme mode) => mode switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        _ => IsSystemDark()
    };

    private bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is int useLight && useLight == 0;
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to read the Windows app theme");
            return false;
        }
    }
}
