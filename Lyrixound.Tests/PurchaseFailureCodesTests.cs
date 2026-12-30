using Lyrixound.Core.Licensing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Net.Http;

namespace Lyrixound.Tests;

[TestClass]
public class PurchaseFailureCodesTests
{
    [TestMethod]
    public void FromException_MapsNetworkFailures()
    {
        Assert.AreEqual(PurchaseFailureCodes.NetworkError, PurchaseFailureCodes.FromException(new TimeoutException()));
        Assert.AreEqual(PurchaseFailureCodes.NetworkError, PurchaseFailureCodes.FromException(new HttpRequestException("network down")));
    }

    [TestMethod]
    public void Sanitize_RejectsRawExceptionText()
    {
        Assert.AreEqual(PurchaseFailureCodes.Unknown, PurchaseFailureCodes.Sanitize("Purchase could not be completed."));
        Assert.AreEqual(PurchaseFailureCodes.LicenseMismatch, PurchaseFailureCodes.Sanitize(PurchaseFailureCodes.LicenseMismatch));
    }
}
