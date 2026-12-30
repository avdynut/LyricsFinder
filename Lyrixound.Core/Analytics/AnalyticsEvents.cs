namespace Lyrixound.Core.Analytics;

public static class AnalyticsEvents
{
    public const string FirstRun = "first_run";
    public const string AppStart = "app_start";
    public const string FirstLyricsShown = "first_lyrics_shown";
    public const string PaywallShown = "paywall_shown";
    public const string PaywallDismissed = "paywall_dismissed";
    public const string PurchaseStarted = "purchase_started";
    public const string PurchaseCompleted = "purchase_completed";
    public const string PurchaseAlreadyOwned = "purchase_already_owned";
    public const string PurchaseRestored = "purchase_restored";
    public const string PurchaseCancelled = "purchase_cancelled";
    public const string PurchaseFailed = "purchase_failed";
    public const string ProPreviewStarted = "pro_preview_started";
    public const string ProPreviewEnded = "pro_preview_ended";
    public const string AppError = "app_error";
    public const string ProviderError = "provider_error";
}
