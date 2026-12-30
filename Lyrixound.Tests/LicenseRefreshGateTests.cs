using Lyrixound.Core.Licensing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Lyrixound.Tests;

[TestClass]
public class LicenseRefreshGateTests
{
    [TestMethod]
    public async Task RunAsync_SerializesOverlappingRefreshes()
    {
        var gate = new LicenseRefreshGate();
        var order = new List<int>();
        var firstStarted = new TaskCompletionSource();
        var releaseFirst = new TaskCompletionSource();

        var first = gate.RunAsync(async generation =>
        {
            order.Add(generation);
            firstStarted.SetResult();
            await releaseFirst.Task;
            order.Add(100 + generation);
        });

        await firstStarted.Task;

        var second = gate.RunAsync(generation =>
        {
            order.Add(generation);
            order.Add(100 + generation);
            return Task.CompletedTask;
        });

        await Task.Delay(50);
        CollectionAssert.AreEqual(new[] { 1 }, order);

        releaseFirst.SetResult();
        await Task.WhenAll(first, second);

        CollectionAssert.AreEqual(new[] { 1, 101, 2, 102 }, order);
        Assert.AreEqual(2, gate.CurrentGeneration);
        Assert.IsTrue(gate.IsCurrent(2));
        Assert.IsFalse(gate.IsCurrent(1));
    }
}
