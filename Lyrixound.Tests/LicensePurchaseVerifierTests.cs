using Lyrixound.Core.Licensing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;

namespace Lyrixound.Tests;

[TestClass]
public class LicensePurchaseVerifierTests
{
    [TestMethod]
    public async Task VerifyAsync_RetriesUntilLicenseMatches()
    {
        var attempts = 0;
        var isPro = false;

        var outcome = await LicensePurchaseVerifier.VerifyAsync(
            refreshSucceeded: () =>
            {
                attempts++;
                if (attempts >= 2)
                    isPro = true;
                return Task.FromResult(true);
            },
            isPro: () => isPro,
            alreadyOwned: false,
            attempts: 3,
            delayAsync: _ => Task.CompletedTask);

        Assert.AreEqual(PurchaseVerificationOutcome.Unlocked, outcome);
        Assert.AreEqual(2, attempts);
    }

    [TestMethod]
    public async Task VerifyAsync_ReturnsMismatch_WhenRefreshSucceedsWithoutPro()
    {
        var outcome = await LicensePurchaseVerifier.VerifyAsync(
            refreshSucceeded: () => Task.FromResult(true),
            isPro: () => false,
            alreadyOwned: false,
            attempts: 2,
            delayAsync: _ => Task.CompletedTask);

        Assert.AreEqual(PurchaseVerificationOutcome.Mismatch, outcome);
    }

    [TestMethod]
    public async Task VerifyAsync_ReturnsUnverified_WhenRefreshNeverSucceeds()
    {
        var outcome = await LicensePurchaseVerifier.VerifyAsync(
            refreshSucceeded: () => Task.FromResult(false),
            isPro: () => true,
            alreadyOwned: true,
            attempts: 2,
            delayAsync: _ => Task.CompletedTask);

        Assert.AreEqual(PurchaseVerificationOutcome.Unverified, outcome);
    }
}
