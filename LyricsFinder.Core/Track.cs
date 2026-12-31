using LyricsFinder.Core.LyricTypes;
using System;
using System.Collections.Generic;

namespace LyricsFinder.Core
{
    public class Track : TrackInfo, IEquatable<Track>
    {
        public ILyric Lyrics { get; set; }
        public IEnumerable<string> Genres { get; set; }
        public object Thumbnail { get; set; }

        public string MusixmatchCommonTrackId { get; set; }
        public string MusixmatchTrackId { get; set; }

        public bool IsTrackEmpty => this == new Track();

        public Track()
        {
        }

        public Track(TrackInfo trackInfo)
        {
            Artist = trackInfo.Artist;
            Title = trackInfo.Title;
            Album = trackInfo.Album;
            Duration = trackInfo.Duration;
            PlayerId = trackInfo.PlayerId;
            YouTubeVideoId = trackInfo.YouTubeVideoId;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as Track);
        }

        public bool Equals(Track other)
        {
            return other != null &&
                   Artist == other.Artist &&
                   Title == other.Title &&
                   Album == other.Album &&
                   PlayerId == other.PlayerId &&
                   YouTubeVideoId == other.YouTubeVideoId;
        }

        public override int GetHashCode()
        {
            int hashCode = -1161117189;
            hashCode = hashCode * -1521134295 + EqualityComparer<string>.Default.GetHashCode(Artist);
            hashCode = hashCode * -1521134295 + EqualityComparer<string>.Default.GetHashCode(Title);
            hashCode = hashCode * -1521134295 + EqualityComparer<string>.Default.GetHashCode(Album);
            hashCode = hashCode * -1521134295 + EqualityComparer<string>.Default.GetHashCode(PlayerId);
            hashCode = hashCode * -1521134295 + EqualityComparer<string>.Default.GetHashCode(YouTubeVideoId);
            return hashCode;
        }

        public static bool operator ==(Track left, Track right)
        {
            return EqualityComparer<Track>.Default.Equals(left, right);
        }

        public static bool operator !=(Track left, Track right)
        {
            return !(left == right);
        }

        public TrackInfo ToTrackInfo()
        {
            return new TrackInfo
            {
                Title = Title,
                Artist = Artist,
                Album = Album,
                Duration = Duration,
                PlayerId = PlayerId,
                YouTubeVideoId = YouTubeVideoId
            };
        }
    }
}
