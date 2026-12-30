using Lyrixound.Core.Analytics;

namespace Lyrixound.Services;

public class GaLicenseAnalytics : ILicenseAnalytics
{
    private readonly NLogLicenseAnalytics _log;
    private readonly GaMeasurementClient _ga;

    public GaLicenseAnalytics(NLogLicenseAnalytics log, GaMeasurementClient ga)
    {
        _log = log;
        _ga = ga;
    }

    public void PaywallShown(string source, string paywallId)
    {
        _log.PaywallShown(source, paywallId);
        Track(AnalyticsEventMapper.PaywallShown(source, paywallId));
    }

    public void PaywallDismissed(string source, string paywallId)
    {
        _log.PaywallDismissed(source, paywallId);
        Track(AnalyticsEventMapper.PaywallDismissed(source, paywallId));
    }

    public void PurchaseStarted(string source, string paywallId)
    {
        _log.PurchaseStarted(source, paywallId);
        Track(AnalyticsEventMapper.PurchaseStarted(source, paywallId));
    }

    public void PurchaseCompleted(string source, string paywallId)
    {
        _log.PurchaseCompleted(source, paywallId);
        Track(AnalyticsEventMapper.PurchaseCompleted(source, paywallId));
    }

    public void PurchaseAlreadyOwned(string source, string paywallId)
    {
        _log.PurchaseAlreadyOwned(source, paywallId);
        Track(AnalyticsEventMapper.PurchaseAlreadyOwned(source, paywallId));
    }

    public void PurchaseRestored(string source, string paywallId)
    {
        _log.PurchaseRestored(source, paywallId);
        Track(AnalyticsEventMapper.PurchaseRestored(source, paywallId));
    }

    public void PurchaseCancelled(string source, string paywallId)
    {
        _log.PurchaseCancelled(source, paywallId);
        Track(AnalyticsEventMapper.PurchaseCancelled(source, paywallId));
    }

    public void PurchaseFailed(string reason, string source, string paywallId)
    {
        _log.PurchaseFailed(reason, source, paywallId);
        Track(AnalyticsEventMapper.PurchaseFailed(reason, source, paywallId));
    }

    public void ProPreviewStarted(string feature)
    {
        _log.ProPreviewStarted(feature);
        Track(AnalyticsEventMapper.ProPreviewStarted(feature));
    }

    public void ProPreviewEnded(string feature, string reason)
    {
        _log.ProPreviewEnded(feature, reason);
        Track(AnalyticsEventMapper.ProPreviewEnded(feature, reason));
    }

    private void Track(AnalyticsEvent mapped) => _ga.Track(mapped.Name, mapped.Parameters);
}
