using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsFinder.Core.Tests
{
    [TestClass]
    public class TrackTextCleanerTests
    {
        [TestMethod]
        [DataRow(null, null)]
        [DataRow("", "")]
        [DataRow("   ", "   ")]
        public void Clean_ReturnsOriginal_WhenNullOrWhitespace(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow("Song Title | Channel Name", "Song Title")]
        [DataRow("Song Title｜Channel Name", "Song Title")]
        [DataRow("Song Title | Official Audio", "Song Title")]
        public void Clean_StripsTextAfterPipe(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow("Song Title (Official Music Video)", "Song Title")]
        [DataRow("Angel In The Ashes [OFFICIAL VIDEO]", "Angel In The Ashes")]
        [DataRow("Song Title (Official Video)", "Song Title")]
        [DataRow("Song Title [Official Audio]", "Song Title")]
        [DataRow("Song Title (Lyric Video)", "Song Title")]
        [DataRow("Song Title (Lyrics)", "Song Title")]
        [DataRow("Song Title (Audio)", "Song Title")]
        [DataRow("Song Title (Visualizer)", "Song Title")]
        [DataRow("Song Title (Remastered)", "Song Title")]
        [DataRow("Song Title ( Official Music Video)", "Song Title")]
        [DataRow("Song Title Official Music Video", "Song Title")]
        public void Clean_RemovesKnownYouTubeNoiseLabels(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow("(Don't Fear) The Reaper", "(Don't Fear) The Reaper")]
        [DataRow("Snow (Hey Oh)", "Snow (Hey Oh)")]
        [DataRow("Song (Live)", "Song (Live)")]
        [DataRow("Song (feat. Artist)", "Song (feat. Artist)")]
        [DataRow("Song (Live (2019))", "Song (Live (2019))")]
        public void Clean_PreservesMeaningfulParentheses(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow("Artist Name - Topic", "Artist Name")]
        [DataRow("ArtistNameVEVO", "Artist Name")]
        [DataRow("PhilWickhamVEVO", "Phil Wickham")]
        [DataRow("Artist Name VEVO", "Artist Name")]
        public void Clean_StripsYouTubeArtistSuffixes(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        public void Clean_ReturnsOriginal_WhenCleaningWouldEmptyText()
        {
            Assert.AreEqual("(Official Video)", TrackTextCleaner.Clean("(Official Video)"));
        }

        [TestMethod]
        public void Clean_CombinesPipeAndNoiseLabel()
        {
            Assert.AreEqual(
                "Bohemian Rhapsody",
                TrackTextCleaner.Clean("Bohemian Rhapsody (Official Video) | Queen"));
        }

        [TestMethod]
        [DataRow("Queen - Bohemian Rhapsody", "Queen", "Bohemian Rhapsody")]
        [DataRow("queen - Bohemian Rhapsody", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen – Bohemian Rhapsody", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen — Bohemian Rhapsody", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen - Bohemian Rhapsody (Official Video)", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen - Bohemian Rhapsody | Channel", "Queen", "Bohemian Rhapsody")]
        [DataRow("A-ha - Take On Me", "A-ha", "Take On Me")]
        [DataRow("Queen - Bohemian Rhapsody", "Queen - Topic", "Bohemian Rhapsody")]
        [DataRow("Phil Wickham - What An Awesome God (Official Music Video)", "Phil Wickham", "What An Awesome God")]
        [DataRow("Phil Wickham – What An Awesome God (Official Music Video)", "Phil Wickham", "What An Awesome God")]
        [DataRow("Phil Wickham- What An Awesome God (Official Music Video)", "Phil Wickham", "What An Awesome God")]
        [DataRow("Phil Wickham -- What An Awesome God (Official Music Video)", "Phil Wickham", "What An Awesome God")]
        [DataRow("PHIL WICKHAM - What An Awesome God Official Music Video", "Phil Wickham", "What An Awesome God")]
        [DataRow("Phil Wickham - What An Awesome God (Official Music Video)", "PhilWickhamVEVO", "What An Awesome God")]
        public void CleanTitle_StripsDuplicatedArtistPrefix(string title, string artist, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.CleanTitle(title, artist));
        }

        [TestMethod]
        [DataRow("Bohemian Rhapsody", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen II", "Queen", "Queen II")]
        [DataRow("X-Ray", "X", "X-Ray")]
        [DataRow("Queen - ", "Queen", "Queen -")]
        [DataRow("The Beatles - Hey Jude", "Beatles", "The Beatles - Hey Jude")]
        public void CleanTitle_KeepsTitle_WhenArtistIsNotADashPrefix(string title, string artist, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.CleanTitle(title, artist));
        }

        [TestMethod]
        public void CleanTitle_StripsPrefix_WhenSpacesAreUnicode()
        {
            var title = "Phil Wickham\u00A0-\u2003What An Awesome God (Official Music Video)";
            Assert.AreEqual("What An Awesome God", TrackTextCleaner.CleanTitle(title, "Phil Wickham"));
        }

        [TestMethod]
        [DataRow("Despacito - YouTube", "Despacito")]
        [DataRow("Despacito – YouTube", "Despacito")]
        [DataRow("Despacito — YouTube", "Despacito")]
        [DataRow("Despacito - youtube", "Despacito")]
        [DataRow("Despacito - YouTube Music", "Despacito")]
        [DataRow("Despacito (Official Video) - YouTube", "Despacito")]
        [DataRow("How to YouTube - YouTube", "How to YouTube")]
        [DataRow("YouTube Rewind", "YouTube Rewind")]
        public void Clean_StripsYouTubeDocumentSuffix(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow("\"The Resistance\"", "The Resistance")]
        [DataRow("Skillet - \"The Resistance\"", "Skillet - The Resistance")]
        [DataRow("\u201CThe Resistance\u201D", "The Resistance")]
        [DataRow("(Don't Fear) The Reaper", "(Don't Fear) The Reaper")]
        public void Clean_RemovesDoubleQuotes(string input, string expected)
        {
            Assert.AreEqual(expected, TrackTextCleaner.Clean(input));
        }

        [TestMethod]
        [DataRow(null, "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow("", "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow("Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow("YouTube", "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow(null, "Luis Fonsi - Despacito ft. Daddy Yankee (Official Video) - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow(null, "A-ha - Take On Me - YouTube", "A-ha", "Take On Me")]
        [DataRow(null, "Despacito - YouTube", null, "Despacito")]
        [DataRow("Luis Fonsi", "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube", "Luis Fonsi", "Despacito ft. Daddy Yankee")]
        [DataRow("Queen", "Queen - Bohemian Rhapsody - YouTube", "Queen", "Bohemian Rhapsody")]
        [DataRow(null, "Queen - Bohemian Rhapsody", null, "Queen - Bohemian Rhapsody")]
        [DataRow("PhilWickhamVEVO", "Phil Wickham - What An Awesome God (Official Music Video)", "Phil Wickham", "What An Awesome God")]
        [DataRow("Skillet", "\"The Resistance\"", "Skillet", "The Resistance")]
        [DataRow("Skillet", "Skillet - \"The Resistance\"", "Skillet", "The Resistance")]
        [DataRow(null, "Skillet - \"The Resistance\" - YouTube", "Skillet", "The Resistance")]
        public void CleanTrack_SplitsYouTubeDocumentTitle(string artist, string title, string expectedArtist, string expectedTitle)
        {
            TrackTextCleaner.CleanTrack(artist, title, out var cleanedArtist, out var cleanedTitle);
            Assert.AreEqual(expectedArtist, cleanedArtist);
            Assert.AreEqual(expectedTitle, cleanedTitle);
        }

        [TestMethod]
        public void CleanTrack_Splits_WhenOnlyArtistHoldsTheDocumentTitle()
        {
            TrackTextCleaner.CleanTrack(
                "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube",
                null,
                out var artist,
                out var title);

            Assert.AreEqual("Luis Fonsi", artist);
            Assert.AreEqual("Despacito ft. Daddy Yankee", title);
        }

        [TestMethod]
        public void CleanTrack_IsIdempotent_ForYouTubeDocumentTitle()
        {
            TrackTextCleaner.CleanTrack(
                null,
                "Luis Fonsi - Despacito ft. Daddy Yankee - YouTube",
                out var artist,
                out var title);
            TrackTextCleaner.CleanTrack(artist, title, out var againArtist, out var againTitle);

            Assert.AreEqual(artist, againArtist);
            Assert.AreEqual(title, againTitle);
        }

        [TestMethod]
        [DataRow("Ulterium Records", "Project Aegis - Angel In The Ashes [OFFICIAL VIDEO]", "Project Aegis", "Angel In The Ashes")]
        [DataRow("Ulterium Records", "Project Aegis - Angel In The Ashes", "Project Aegis", "Angel In The Ashes")]
        [DataRow("Some Channel", "Project Aegis - Angel In The Ashes [OFFICIAL VIDEO]", "Project Aegis", "Angel In The Ashes")]
        [DataRow("Some Uploader", "Project Aegis - Angel In The Ashes", "Some Uploader", "Project Aegis - Angel In The Ashes")]
        [DataRow("Queen", "Queen - Bohemian Rhapsody (Official Video)", "Queen", "Bohemian Rhapsody")]
        [DataRow("Queen", "Bohemian Rhapsody - 2011 Remaster", "Queen", "Bohemian Rhapsody - 2011 Remaster")]
        [DataRow("Luis Fonsi", "Despacito - feat. Daddy Yankee", "Luis Fonsi", "Despacito - feat. Daddy Yankee")]
        [DataRow("Project Aegis", "Project Aegis - Angel In The Ashes [OFFICIAL VIDEO]", "Project Aegis", "Angel In The Ashes")]
        public void CleanTrack_IgnoresYouTubeChannelArtist(string artist, string title, string expectedArtist, string expectedTitle)
        {
            TrackTextCleaner.CleanTrack(artist, title, out var cleanedArtist, out var cleanedTitle);
            Assert.AreEqual(expectedArtist, cleanedArtist);
            Assert.AreEqual(expectedTitle, cleanedTitle);
        }

        [TestMethod]
        [DataRow(null, "Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music", "Wallace & Rachel Faagutu", "Let My People Dance")]
        [DataRow("Forerunner Music", "Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music", "Wallace & Rachel Faagutu", "Let My People Dance")]
        [DataRow("Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music", "Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music", "Wallace & Rachel Faagutu", "Let My People Dance")]
        [DataRow("Wallace & Rachel Faagutu", "Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music", "Wallace & Rachel Faagutu", "Let My People Dance")]
        [DataRow(null, "Let My People Dance (Official Video) | Wallace & Rachel Faagutu | Forerunner Music", "Wallace & Rachel Faagutu", "Let My People Dance")]
        [DataRow("Adele", "Hello | Something Else | Forerunner Music", "Adele", "Hello")]
        [DataRow(null, "Song Title | Channel Name", null, "Song Title")]
        [DataRow(null, "Hello | Live | 2016", null, "Hello")]
        public void CleanTrack_ExtractsArtistFromPipedTitle(string artist, string title, string expectedArtist, string expectedTitle)
        {
            TrackTextCleaner.CleanTrack(artist, title, out var cleanedArtist, out var cleanedTitle);
            Assert.AreEqual(expectedArtist, cleanedArtist);
            Assert.AreEqual(expectedTitle, cleanedTitle);
        }

        [TestMethod]
        public void CleanTrack_IsIdempotent_WhenArtistWasExtractedFromPipedTitle()
        {
            TrackTextCleaner.CleanTrack(
                "Forerunner Music",
                "Let My People Dance | Wallace & Rachel Faagutu | Forerunner Music",
                out var artist,
                out var title);
            TrackTextCleaner.CleanTrack(artist, title, out var againArtist, out var againTitle);

            Assert.AreEqual("Wallace & Rachel Faagutu", artist);
            Assert.AreEqual("Let My People Dance", title);
            Assert.AreEqual(artist, againArtist);
            Assert.AreEqual(title, againTitle);
        }

        [TestMethod]
        public void CleanTrack_IsIdempotent_WhenChannelArtistWasIgnored()
        {
            TrackTextCleaner.CleanTrack(
                "Ulterium Records",
                "Project Aegis - Angel In The Ashes [OFFICIAL VIDEO]",
                out var artist,
                out var title);
            TrackTextCleaner.CleanTrack(artist, title, out var againArtist, out var againTitle);

            Assert.AreEqual("Project Aegis", artist);
            Assert.AreEqual("Angel In The Ashes", title);
            Assert.AreEqual(artist, againArtist);
            Assert.AreEqual(title, againTitle);
        }
    }
}
