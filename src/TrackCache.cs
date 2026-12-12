using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace AimpYandexMusic
{
    /// <summary>
    /// Сведения о треках (название, исполнитель, обложка), которые плагин уже видел.
    /// Нужны, чтобы AIMP показывал их и после перезапуска. Хранятся в YandexMusicTracks.json.
    /// </summary>
    internal static class TrackCache
    {
        private const int MaxTracks = 20000;
        private static readonly Dictionary<string, Track> Tracks = new Dictionary<string, Track>();
        private static readonly Dictionary<string, Bitmap> Covers = new Dictionary<string, Bitmap>();
        private static readonly LinkedList<string> CoverOrder = new LinkedList<string>();
        private static string _file;
        private static bool _dirty;

        public static void Init(string profileDir)
        {
            _file = Path.Combine(profileDir, "YandexMusicTracks.json");
            try
            {
                if (!File.Exists(_file)) return;
                foreach (var o in J.Arr(J.Parse(File.ReadAllText(_file, Encoding.UTF8))))
                {
                    var t = new Track
                    {
                        Id = J.Str(o, "i"),
                        AlbumId = J.Str(o, "b"),
                        Title = J.Str(o, "t"),
                        Artist = J.Str(o, "a"),
                        ArtistId = J.Str(o, "ai"),
                        FirstArtist = J.Str(o, "an"),
                        Album = J.Str(o, "l"),
                        Year = J.Str(o, "y"),
                        Genre = J.Str(o, "g"),
                        DurationSec = J.Long(o, "d") / 1000.0,
                        CoverUri = J.Str(o, "c")
                    };
                    if (!string.IsNullOrEmpty(t.Id)) Tracks[t.Id] = t;
                }
            }
            catch (Exception e)
            {
                Log.Error("Кэш треков не прочитан", e);
            }
        }

        public static void Put(IEnumerable<Track> tracks)
        {
            lock (Tracks)
            {
                foreach (var t in tracks)
                {
                    Tracks.Remove(t.Id); // в конец — самые свежие
                    Tracks[t.Id] = t;
                }
                _dirty = true;
            }
        }

        public static Track Get(string id)
        {
            if (id == null) return null;
            lock (Tracks) return Tracks.TryGetValue(id, out var t) ? t : null;
        }

        public static void Save()
        {
            List<Dictionary<string, object>> list;
            lock (Tracks)
            {
                if (!_dirty || _file == null) return;
                _dirty = false;
                var skip = Math.Max(0, Tracks.Count - MaxTracks);
                list = new List<Dictionary<string, object>>();
                foreach (var t in Tracks.Values)
                {
                    if (skip-- > 0) continue;
                    list.Add(new Dictionary<string, object>
                    {
                        ["i"] = t.Id, ["b"] = t.AlbumId, ["t"] = t.Title, ["a"] = t.Artist, ["ai"] = t.ArtistId, ["an"] = t.FirstArtist, ["l"] = t.Album,
                        ["y"] = t.Year, ["g"] = t.Genre, ["d"] = (long)(t.DurationSec * 1000), ["c"] = t.CoverUri
                    });
                }
            }
            try
            {
                File.WriteAllText(_file, J.Stringify(list), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Log.Error("Кэш треков не сохранён", e);
            }
        }

        public static Bitmap Cover(string id)
        {
            lock (Covers) return Covers.TryGetValue(id, out var b) ? b : null;
        }

        /// <summary>Загружает обложку трека в память (если её ещё нет). true — обложка появилась.</summary>
        public static async Task<bool> LoadCover(string id)
        {
            if (Cover(id) != null) return false;
            var url = Get(id)?.CoverUrl(400);
            if (url == null) return false;
            try
            {
                using (var resp = await YandexApi.Send(new HttpRequestMessage(HttpMethod.Get, url), 15).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return false;
                    var bytes = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    Bitmap bmp;
                    using (var ms = new MemoryStream(bytes))
                    using (var img = Image.FromStream(ms))
                        bmp = new Bitmap(img);
                    lock (Covers)
                    {
                        Covers[id] = bmp;
                        CoverOrder.AddFirst(id);
                        while (CoverOrder.Count > 20)
                        {
                            var old = CoverOrder.Last.Value;
                            CoverOrder.RemoveLast();
                            Covers.Remove(old);
                        }
                    }
                    return true;
                }
            }
            catch (Exception e)
            {
                Log.Info("Обложка для " + id + " не загружена: " + e.Message);
                return false;
            }
        }
    }
}
