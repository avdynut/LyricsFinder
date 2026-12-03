using NLog;

namespace Lyrixound.Services;

public class NLogLicenseAnalytics : ILicenseAnalytics
{
    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();

    public void PaywallShown(string source) =>
        _logger.Info("License analytics: paywall_shown source={Source}", source);

    public void PurchaseStarted(string source) =>
        _logger.Info("License analytics: purchase_started source={Source}", source);

    public void PurchaseSucceeded(string source) =>
        _logger.Info("License analytics: purchase_succeeded source={Source}", source);

    public void PurchaseFailed(string reason, string source) =>
        _logger.Warn("License analytics: purchase_failed reason={Reason} source={Source}", reason, source);
}
