using Lyrixound.Core.Links;
using Lyrixound.Core.Paywall;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class PaywallCopyAndUrlTests
{
    [TestMethod]
    public void Copy_MatchesTheFeatureThatOpenedThePaywall()
    {
        Assert.AreEqual("Read every line in your language", PaywallCopy.For(PaywallSources.Translation).Heading);
        Assert.AreEqual("Keep lyrics on screen without getting in the way", PaywallCopy.For(PaywallSources.ClickThroughSettings).Heading);
        Assert.AreEqual("Unlock the Neon style", PaywallCopy.For(PaywallSources.Preset, "Neon").Heading);
        Assert.AreEqual("Get more from your lyrics overlay", PaywallCopy.For(PaywallSources.Tray).Heading);
    }

    [TestMethod]
    public void ProPageUrl_IncludesUtmParameters()
    {
        var url = ProPageUrl.For("paywall", PaywallSources.Translation);

        StringAssert.StartsWith(url, "https://lyrixound.app/pro?");
        StringAssert.Contains(url, "utm_source=app");
        StringAssert.Contains(url, "utm_medium=paywall");
        StringAssert.Contains(url, "utm_campaign=pro");
        StringAssert.Contains(url, "utm_content=translation");
    }
}
