using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AimpYandexMusic
{
    internal sealed class Track
    {
        public const string Scheme = "yandexmusic";
        private static readonly Regex UriRx = new Regex(@"^yandexmusic://track/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public string Id;
        public string AlbumId;
        public string Title;
        public string Artist;
        public string ArtistId;     // первый исполнитель
        public string FirstArtist;
        public string Album;
        public string Year;
        public string Genre;
        public double DurationSec;
        public string CoverUri;
        public bool Available = true;

        public string Uri => Scheme + "://track/" + Id + ".mp3";
        public string QueueId => string.IsNullOrEmpty(AlbumId) ? Id : Id + ":" + AlbumId;
        public string Display => (string.IsNullOrEmpty(Artist) ? "" : Artist + " — ") + Title;

        public static string IdFromUri(string uri)
        {
            if (string.IsNullOrEmpty(uri)) return null;
            var m = UriRx.Match(uri);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>Трек из ответа API (бывает обёрнут в {"track": …}).</summary>
        public static Track From(object o)
        {
            if (J.Get(o, "track") is IDictionary<string, object> inner) o = inner;
            var id = J.Str(o, "id");
            if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, @"^\d+$")) return null;
            var t = new Track { Id = id };
            var title = J.Str(o, "title") ?? "";
            var version = J.Str(o, "version");
            t.Title = string.IsNullOrEmpty(version) ? title : title + " (" + version + ")";
            var artists = J.Arr(o, "artists");
            t.Artist = string.Join(", ", artists.Select(a => J.Str(a, "name")).Where(n => !string.IsNullOrEmpty(n)));
            t.ArtistId = J.Str(artists.FirstOrDefault(), "id");
            t.FirstArtist = J.Str(artists.FirstOrDefault(), "name");
            var album = J.Arr(o, "albums").FirstOrDefault();
            if (album != null)
            {
                t.AlbumId = J.Str(album, "id");
                t.Album = J.Str(album, "title");
                var y = J.Long(album, "year");
                t.Year = y > 0 ? y.ToString() : null;
                t.Genre = J.Str(album, "genre");
            }
            t.DurationSec = J.Long(o, "durationMs") / 1000.0;
            t.CoverUri = J.Str(o, "coverUri") ?? J.Str(album, "coverUri");
            t.Available = J.Bool(o, true, "available");
            return t;
        }

        public static List<Track> ListFrom(IEnumerable<object> items) =>
            items.Select(From).Where(t => t != null).ToList();

        public string CoverUrl(int size) =>
            string.IsNullOrEmpty(CoverUri) ? null : "https://" + CoverUri.Replace("%%", size + "x" + size);

        public static string FormatDuration(double sec)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, sec));
            return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
        }
    }
}
