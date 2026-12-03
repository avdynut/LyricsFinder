using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lyrixound.Services;

public class GaLicenseAnalytics : ILicenseAnalytics
{
    private static readonly Regex SourcePattern = new("^[a-z0-9_]{1,40}$", RegexOptions.CultureInvariant);

    private readonly NLogLicenseAnalytics _log;
    private readonly GaMeasurementClient _ga;

    public GaLicenseAnalytics(NLogLicenseAnalytics log, GaMeasurementClient ga)
    {
        _log = log;
        _ga = ga;
    }

    public void PaywallShown(string source)
    {
        _log.PaywallShown(source);
        _ga.Track("paywall_shown", new Dictionary<string, object>
        {
            ["source"] = Sanitize(source)
        });
    }

    public void PurchaseStarted(string source)
    {
        _log.PurchaseStarted(source);
        _ga.Track("purchase_started", PurchaseParameters(source));
    }

    public void PurchaseSucceeded(string source)
    {
        _log.PurchaseSucceeded(source);
        _ga.Track("purchase_completed", PurchaseParameters(source));
    }

    public void PurchaseFailed(string reason, string source)
    {
        _log.PurchaseFailed(reason, source);
        var parameters = PurchaseParameters(source);
        parameters["reason"] = reason ?? "unknown";
        _ga.Track("purchase_failed", parameters);
    }

    private static Dictionary<string, object> PurchaseParameters(string source) => new()
    {
        ["product_id"] = ProConstants.ProProductId,
        ["source"] = Sanitize(source)
    };

    private static string Sanitize(string source) =>
        !string.IsNullOrEmpty(source) && SourcePattern.IsMatch(source) ? source : "unknown";
}
