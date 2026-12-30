namespace Lyrixound.Core.Paywall;

public static class PaywallSources
{
    public const string Translation = "translation";
    public const string Preset = "preset";
    public const string Settings = "settings";
    public const string Tray = "tray";
    public const string RatingReminder = "rating_reminder";
    public const string ClickThroughTray = "click_through_tray";
    public const string ClickThroughSettings = "click_through_settings";
    public const string Restore = "restore";
    public const string Unknown = "unknown";

    public static bool IsClickThrough(string source) =>
        source is ClickThroughTray or ClickThroughSettings;
}
