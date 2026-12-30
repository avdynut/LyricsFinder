using NLog;

namespace Lyrixound.Services;

public class NLogLicenseAnalytics : ILicenseAnalytics
{
    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();

    public void PaywallShown(string source, string paywallId) =>
        _logger.Info("License analytics: paywall_shown source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PaywallDismissed(string source, string paywallId) =>
        _logger.Info("License analytics: paywall_dismissed source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseStarted(string source, string paywallId) =>
        _logger.Info("License analytics: purchase_started source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseCompleted(string source, string paywallId) =>
        _logger.Info("License analytics: purchase_completed source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseAlreadyOwned(string source, string paywallId) =>
        _logger.Info("License analytics: purchase_already_owned source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseRestored(string source, string paywallId) =>
        _logger.Info("License analytics: purchase_restored source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseCancelled(string source, string paywallId) =>
        _logger.Info("License analytics: purchase_cancelled source={Source} paywall_id={PaywallId}", source, paywallId);

    public void PurchaseFailed(string reason, string source, string paywallId) =>
        _logger.Warn("License analytics: purchase_failed reason={Reason} source={Source} paywall_id={PaywallId}", reason, source, paywallId);

    public void ProPreviewStarted(string feature) =>
        _logger.Info("License analytics: pro_preview_started feature={Feature}", feature);

    public void ProPreviewEnded(string feature, string reason) =>
        _logger.Info("License analytics: pro_preview_ended feature={Feature} reason={Reason}", feature, reason);
}
