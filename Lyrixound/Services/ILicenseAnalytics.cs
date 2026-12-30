namespace Lyrixound.Services;

public interface ILicenseAnalytics
{
    void PaywallShown(string source, string paywallId);

    void PaywallDismissed(string source, string paywallId);

    void PurchaseStarted(string source, string paywallId);

    void PurchaseCompleted(string source, string paywallId);

    void PurchaseAlreadyOwned(string source, string paywallId);

    void PurchaseRestored(string source, string paywallId);

    void PurchaseCancelled(string source, string paywallId);

    void PurchaseFailed(string reason, string source, string paywallId);

    void ProPreviewStarted(string feature);

    void ProPreviewEnded(string feature, string reason);
}
