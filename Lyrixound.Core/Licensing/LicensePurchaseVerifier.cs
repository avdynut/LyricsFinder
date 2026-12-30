using System;
using System.Threading.Tasks;

namespace Lyrixound.Core.Licensing;

public enum PurchaseVerificationOutcome
{
    Unlocked,
    AlreadyOwned,
    Unverified,
    Mismatch
}

public static class LicensePurchaseVerifier
{
    public static async Task<PurchaseVerificationOutcome> VerifyAsync(
        Func<Task<bool>> refreshSucceeded,
        Func<bool> isPro,
        bool alreadyOwned,
        int attempts = 3,
        Func<int, Task> delayAsync = null)
    {
        delayAsync ??= attempt => Task.Delay(TimeSpan.FromMilliseconds(400 * attempt));

        var sawSuccessfulRefresh = false;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var refreshed = await refreshSucceeded().ConfigureAwait(false);
            if (refreshed)
            {
                sawSuccessfulRefresh = true;
                if (isPro())
                    return alreadyOwned ? PurchaseVerificationOutcome.AlreadyOwned : PurchaseVerificationOutcome.Unlocked;
            }

            if (attempt < attempts)
                await delayAsync(attempt).ConfigureAwait(false);
        }

        if (isPro() && sawSuccessfulRefresh)
            return alreadyOwned ? PurchaseVerificationOutcome.AlreadyOwned : PurchaseVerificationOutcome.Unlocked;

        return sawSuccessfulRefresh ? PurchaseVerificationOutcome.Mismatch : PurchaseVerificationOutcome.Unverified;
    }
}
