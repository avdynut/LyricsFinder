using Lyrixound.Core.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class LyricsSourceNavigatorTests
{
    [TestMethod]
    public void AutomaticChoicePrefersFirstSyncedResult()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(Plain("KuGou", "plain"));
        Assert.AreEqual("KuGou", navigator.Current.Provider);

        navigator.Add(Synced("LrcLib", "[00:01.00]line"));
        Assert.AreEqual("LrcLib", navigator.Current.Provider);
        Assert.AreEqual(1, navigator.Index);
        Assert.IsFalse(navigator.UserPicked);
    }

    [TestMethod]
    public void UserPickIsKeptWhenLaterResultsArrive()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(Synced("LrcLib", "[00:01.00]one"));
        navigator.Add(Plain("lyrics.ovh", "plain"));
        Assert.IsTrue(navigator.Select(1));

        navigator.Add(Synced("Musixmatch", "[00:02.00]two"));
        Assert.AreEqual("lyrics.ovh", navigator.Current.Provider);
        Assert.IsTrue(navigator.UserPicked);
    }

    [TestMethod]
    public void MoveWrapsAndRestoreProviderSelectsRememberedSource()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(Synced("LrcLib", "[00:01.00]one"));
        navigator.Add(Synced("KuGou", "[00:01.00]two"));
        navigator.Add(Plain("lyrics.ovh", "plain"));

        Assert.IsTrue(navigator.Move(-1));
        Assert.AreEqual("lyrics.ovh", navigator.Current.Provider);
        Assert.IsTrue(navigator.Move(1));
        Assert.AreEqual("LrcLib", navigator.Current.Provider);

        navigator.Reset();
        navigator.Add(Synced("LrcLib", "[00:01.00]one"));
        navigator.Add(Synced("KuGou", "[00:01.00]two"));
        Assert.IsTrue(navigator.RestoreProvider("KuGou"));
        Assert.AreEqual("KuGou", navigator.Current.Provider);
    }

    [TestMethod]
    public void DuplicateProviderAndEmptyTextAreIgnored()
    {
        var navigator = new LyricsSourceNavigator();
        Assert.IsTrue(navigator.Add(Synced("LrcLib", "[00:01.00]one")));
        Assert.IsFalse(navigator.Add(Synced("LrcLib", "[00:02.00]other")));
        Assert.IsFalse(navigator.Add(Plain("KuGou", "  ")));
        Assert.AreEqual(1, navigator.Count);
        Assert.AreEqual("LrcLib (1/1) · synced", navigator.FormatTooltip("synced", "plain", "instrumental"));
    }

    [TestMethod]
    public void InstrumentalLosesToLaterSyncedLyricsUnlessUserPicked()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(new LyricsSourceResult
        {
            Provider = "LrcLib",
            Text = "[INSTRUMENTAL]",
            IsInstrumental = true
        });
        Assert.AreEqual("LrcLib", navigator.Current.Provider);

        navigator.Add(Synced("KuGou", "[00:01.00]line"));
        Assert.AreEqual("KuGou", navigator.Current.Provider);
    }

    [TestMethod]
    public void CaptionsLoseToUnsyncedRealLyricsUnlessUserPicked()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(new LyricsSourceResult
        {
            Provider = "YouTube Captions",
            Text = "[00:01.00]caption",
            IsSynced = true,
            IsCaptions = true
        });
        Assert.AreEqual("YouTube Captions", navigator.Current.Provider);

        navigator.Add(Plain("lyrics.ovh", "verse"));
        Assert.AreEqual("lyrics.ovh", navigator.Current.Provider);
    }

    [TestMethod]
    public void PlainLyricsBeatInstrumentalAndSingleResultCannotMove()
    {
        var navigator = new LyricsSourceNavigator();
        navigator.Add(new LyricsSourceResult
        {
            Provider = "LrcLib",
            Text = "[INSTRUMENTAL]",
            IsInstrumental = true
        });
        Assert.IsFalse(navigator.CanMove);

        navigator.Add(Plain("lyrics.ovh", "verse"));
        Assert.AreEqual("lyrics.ovh", navigator.Current.Provider);
        Assert.IsTrue(navigator.CanMove);
    }

    private static LyricsSourceResult Synced(string provider, string text) => new()
    {
        Provider = provider,
        Text = text,
        IsSynced = true,
        LineCount = 1
    };

    private static LyricsSourceResult Plain(string provider, string text) => new()
    {
        Provider = provider,
        Text = text,
        IsSynced = false,
        LineCount = 1
    };
}
