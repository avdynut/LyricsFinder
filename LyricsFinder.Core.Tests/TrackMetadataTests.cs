using LyricsFinder.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsFinder.Core.Tests;

[TestClass]
public class TrackMetadataTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("Unknown")]
    [DataRow("unknown")]
    [DataRow(" Unknown ")]
    [DataRow("Unknown title")]
    public void PlaceholderTitlesAreNotSearchable(string title)
    {
        Assert.IsTrue(TrackMetadata.IsPlaceholderTitle(title));
        Assert.IsFalse(TrackMetadata.IsSearchable(title));
    }

    [TestMethod]
    public void RealTitlesStaySearchable()
    {
        Assert.IsTrue(TrackMetadata.IsSearchable("Despacito"));
        Assert.IsTrue(TrackMetadata.IsSearchable("Unknown Pleasures"));
    }
}
