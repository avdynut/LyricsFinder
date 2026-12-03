namespace Lyrixound.Services;

public interface ILicenseAnalytics
{
    void PaywallShown(string source);

    void PurchaseStarted(string source);

    void PurchaseSucceeded(string source);

    void PurchaseFailed(string reason, string source);
}
