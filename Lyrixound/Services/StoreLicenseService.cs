using Lyrixound.Configuration;
using Lyrixound.Core.Licensing;
using NLog;
using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Services.Store;

namespace Lyrixound.Services;

public class StoreLicenseService : LicenseServiceBase
{
    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
    private readonly ILicenseAnalytics _analytics;
    private StoreContext _storeContext;
    private bool _watching;

    public StoreLicenseService(Settings settings, ILicenseAnalytics analytics) : base(settings)
    {
        _analytics = analytics;
    }

    public override void StartWatching()
    {
        if (_watching)
            return;

        var context = TryGetStoreContext();
        if (context == null)
            return;

        try
        {
            context.OfflineLicensesChanged += OnOfflineLicensesChanged;
            _watching = true;
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Could not subscribe to Store license changes");
        }
    }

    protected override async Task RefreshCoreAsync()
    {
        var context = TryGetStoreContext();
        if (context == null)
        {
            MarkRefreshFailed();
            return;
        }

        try
        {
            var license = await context.GetAppLicenseAsync();
            var isPro = license.AddOnLicenses.Any(pair =>
                pair.Value.IsActive &&
                (string.Equals(pair.Key, ProConstants.ProStoreId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(pair.Value.InAppOfferToken, ProConstants.ProProductId, StringComparison.Ordinal)));

            if (!isPro)
            {
                LogAddOnLicenses(license);
                if (IsPro && license.AddOnLicenses.Count == 0 && IsWithinEmptyLicenseGrace())
                {
                    _logger.Warn("Store returned no add-on licenses; keeping cached Pro during the grace period");
                    TouchLicenseCheck();
                    LastRefreshSucceeded = true;
                    return;
                }
            }

            SetIsPro(isPro);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to refresh Store license; keeping cached entitlement");
            MarkRefreshFailed();
        }
    }

    public override async Task<LicenseResult> PurchaseAsync(IntPtr ownerWindowHandle, string source, string paywallId = null)
    {
        _analytics.PurchaseStarted(source, paywallId);

        var context = TryGetStoreContext();
        if (context == null)
        {
            _analytics.PurchaseFailed(PurchaseFailureCodes.StoreUnavailable, source, paywallId);
            return LicenseResult.StoreUnavailable;
        }

        try
        {
            StoreContextWindowInitializer.Initialize(context, ownerWindowHandle);

            var result = await context.RequestPurchaseAsync(ProConstants.ProStoreId);
            switch (result.Status)
            {
                case StorePurchaseStatus.Succeeded:
                    return await CompleteVerifiedPurchaseAsync(source, paywallId, alreadyOwned: false);

                case StorePurchaseStatus.AlreadyPurchased:
                    return await CompleteVerifiedPurchaseAsync(source, paywallId, alreadyOwned: true);

                case StorePurchaseStatus.NotPurchased:
                    _analytics.PurchaseCancelled(source, paywallId);
                    return LicenseResult.Cancelled;

                default:
                    var reason = result.ExtendedError != null
                        ? PurchaseFailureCodes.FromException(result.ExtendedError)
                        : PurchaseFailureCodes.Unknown;
                    _analytics.PurchaseFailed(reason, source, paywallId);
                    return LicenseResult.Failed;
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Store purchase failed");
            _analytics.PurchaseFailed(PurchaseFailureCodes.FromException(ex), source, paywallId);
            return LicenseResult.Failed;
        }
    }

    public override async Task<LicenseResult> RestoreAsync(string source = "restore", string paywallId = null)
    {
        var context = TryGetStoreContext();
        if (context == null)
        {
            _analytics.PurchaseFailed(PurchaseFailureCodes.StoreUnavailable, source, paywallId);
            return LicenseResult.StoreUnavailable;
        }

        try
        {
            await RefreshAsync();
            if (!LastRefreshSucceeded)
            {
                _analytics.PurchaseFailed(PurchaseFailureCodes.NetworkError, source, paywallId);
                return LicenseResult.Failed;
            }

            if (IsPro)
            {
                _analytics.PurchaseRestored(source, paywallId);
                return LicenseResult.Restored;
            }

            return LicenseResult.NotFound;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Store restore failed");
            _analytics.PurchaseFailed(PurchaseFailureCodes.FromException(ex), source, paywallId);
            return LicenseResult.Failed;
        }
    }

    private async Task<LicenseResult> CompleteVerifiedPurchaseAsync(string source, string paywallId, bool alreadyOwned)
    {
        var outcome = await LicensePurchaseVerifier.VerifyAsync(
            refreshSucceeded: async () =>
            {
                await RefreshAsync();
                return LastRefreshSucceeded;
            },
            isPro: () => IsPro,
            alreadyOwned: alreadyOwned);

        switch (outcome)
        {
            case PurchaseVerificationOutcome.Unlocked:
                _analytics.PurchaseCompleted(source, paywallId);
                return LicenseResult.Success;

            case PurchaseVerificationOutcome.AlreadyOwned:
                _analytics.PurchaseAlreadyOwned(source, paywallId);
                return LicenseResult.AlreadyOwned;

            case PurchaseVerificationOutcome.Mismatch:
                _analytics.PurchaseFailed(PurchaseFailureCodes.LicenseMismatch, source, paywallId);
                return LicenseResult.LicenseMismatch;

            default:
                _analytics.PurchaseFailed(PurchaseFailureCodes.NetworkError, source, paywallId);
                return LicenseResult.LicenseUnverified;
        }
    }

    private async void OnOfflineLicensesChanged(StoreContext sender, object args)
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to refresh license after Store license change");
        }
    }

    private void LogAddOnLicenses(StoreAppLicense license)
    {
        if (license.AddOnLicenses.Count == 0)
        {
            _logger.Info("Store reports no add-on licenses for this app");
            return;
        }

        foreach (var pair in license.AddOnLicenses)
        {
            _logger.Warn(
                "Store add-on did not match Pro: key={Key} skuStoreId={SkuStoreId} inAppOfferToken={InAppOfferToken} isActive={IsActive}",
                pair.Key,
                pair.Value?.SkuStoreId,
                pair.Value?.InAppOfferToken,
                pair.Value?.IsActive);
        }
    }

    private bool IsWithinEmptyLicenseGrace()
    {
        var checkedAt = SettingsLicenseCheckedAt();
        return checkedAt == null || DateTime.UtcNow - checkedAt.Value < TimeSpan.FromDays(14);
    }

    private DateTime? SettingsLicenseCheckedAt()
    {
        try
        {
            return GetLicenseCheckedAt();
        }
        catch
        {
            return null;
        }
    }

    private StoreContext TryGetStoreContext()
    {
        try
        {
            return _storeContext ??= StoreContext.GetDefault();
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Store context is not available");
            return null;
        }
    }
}
