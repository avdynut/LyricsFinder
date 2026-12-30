using Lyrixound.Core.Licensing;
using Lyrixound.Core.Paywall;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lyrixound.Core.Analytics;

public sealed class AnalyticsEvent
{
    public string Name { get; init; }
    public Dictionary<string, object> Parameters { get; init; }
}

public static class AnalyticsEventMapper
{
    public const string ProductId = "LyrixoundPro";
    public const string PaywallIdParameter = "paywall_id";

    private static readonly Regex TokenPattern = new("^[a-z0-9_]{1,40}$", RegexOptions.CultureInvariant);

    public static AnalyticsEvent PaywallShown(string source, string paywallId) =>
        Event(AnalyticsEvents.PaywallShown, PaywallParameters(source, paywallId));

    public static AnalyticsEvent PaywallDismissed(string source, string paywallId) =>
        Event(AnalyticsEvents.PaywallDismissed, PaywallParameters(source, paywallId));

    public static AnalyticsEvent PurchaseStarted(string source, string paywallId) =>
        Event(AnalyticsEvents.PurchaseStarted, PurchaseParameters(source, paywallId));

    public static AnalyticsEvent PurchaseCompleted(string source, string paywallId) =>
        Event(AnalyticsEvents.PurchaseCompleted, PurchaseParameters(source, paywallId));

    public static AnalyticsEvent PurchaseAlreadyOwned(string source, string paywallId) =>
        Event(AnalyticsEvents.PurchaseAlreadyOwned, PurchaseParameters(source, paywallId));

    public static AnalyticsEvent PurchaseRestored(string source, string paywallId) =>
        Event(AnalyticsEvents.PurchaseRestored, PurchaseParameters(source, paywallId));

    public static AnalyticsEvent PurchaseCancelled(string source, string paywallId) =>
        Event(AnalyticsEvents.PurchaseCancelled, PurchaseParameters(source, paywallId));

    public static AnalyticsEvent PurchaseFailed(string reason, string source, string paywallId)
    {
        var parameters = PurchaseParameters(source, paywallId);
        parameters["reason"] = PurchaseFailureCodes.Sanitize(reason);
        return Event(AnalyticsEvents.PurchaseFailed, parameters);
    }

    public static AnalyticsEvent FirstRun() =>
        Event(AnalyticsEvents.FirstRun, new Dictionary<string, object>());

    public static AnalyticsEvent AppStart() =>
        Event(AnalyticsEvents.AppStart, new Dictionary<string, object>());

    public static AnalyticsEvent FirstLyricsShown(int secondsSinceFirstLaunch) =>
        Event(AnalyticsEvents.FirstLyricsShown, new Dictionary<string, object>
        {
            ["seconds_since_first_launch"] = Math.Max(0, secondsSinceFirstLaunch)
        });

    public static AnalyticsEvent ProPreviewStarted(string feature) =>
        Event(AnalyticsEvents.ProPreviewStarted, new Dictionary<string, object>
        {
            ["feature"] = SanitizeToken(feature)
        });

    public static AnalyticsEvent ProPreviewEnded(string feature, string reason) =>
        Event(AnalyticsEvents.ProPreviewEnded, new Dictionary<string, object>
        {
            ["feature"] = SanitizeToken(feature),
            ["reason"] = SanitizeToken(reason)
        });

    public static string SanitizeToken(string value) =>
        !string.IsNullOrEmpty(value) && TokenPattern.IsMatch(value) ? value : PaywallSources.Unknown;

    public static string SanitizePaywallId(string paywallId)
    {
        if (string.IsNullOrWhiteSpace(paywallId))
            return PaywallSources.Unknown;

        var trimmed = paywallId.Trim();
        return trimmed.Length <= 40 ? trimmed : trimmed.Substring(0, 40);
    }

    private static Dictionary<string, object> PaywallParameters(string source, string paywallId) => new()
    {
        ["source"] = SanitizeToken(source),
        [PaywallIdParameter] = SanitizePaywallId(paywallId)
    };

    private static Dictionary<string, object> PurchaseParameters(string source, string paywallId)
    {
        var parameters = PaywallParameters(source, paywallId);
        parameters["product_id"] = ProductId;
        return parameters;
    }

    private static AnalyticsEvent Event(string name, Dictionary<string, object> parameters) => new()
    {
        Name = name,
        Parameters = parameters
    };
}
