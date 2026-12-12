using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AimpYandexMusic
{
    internal sealed class TrackLink
    {
        public string Url;
        public string Codec;
        public int Bitrate;
        public bool Preview;

        public string Describe() =>
            (Codec != null && Codec.StartsWith("flac") ? "FLAC" + (Codec == "flac-mp4" ? " (MP4)" : "") : "MP3" + (Bitrate > 0 ? " " + Bitrate : "")) +
            (Preview ? ", только отрывок" : "");
    }

    internal sealed class YandexException : Exception
    {
        public int Status { get; }
        public YandexException(string message, int status = 0) : base(message) { Status = status; }
    }

    /// <summary>
    /// Неофициальный API Яндекс Музыки (как в MarshalX/yandex-music-api и Qwidamp).
    /// </summary>
    internal sealed class YandexApi
    {
        // Публичные данные официального Android-приложения Яндекс Музыки (из MarshalX/yandex-music-api)
        private const string ClientId = "23cabbbdc6cd418abb4b39c32c41195d";
        private const string ClientSecret = "53bc75238f0c4d08a118e51fe9203300";
        private const string ApiClient = "YandexMusicAndroid/24023621";
        private const string SignSalt = "XGRlBW9FXlekgbPrRHuSiA";
        private const string DesktopSignKey = "kzqU4XhfCaY6B6JTHODeq5";
        private const string DesktopClient = "YandexMusicDesktopAppWindows/5.95.0";
        private const string Api = "https://api.music.yandex.net/";
        private const string OAuth = "https://oauth.yandex.ru/";
        public const string WaveStation = "user:onyourwave";

        public static readonly HttpClient Http;
        private readonly Settings _s;
        private readonly Dictionary<string, (DateTime at, TrackLink link)> _links = new Dictionary<string, (DateTime, TrackLink)>();

        static YandexApi()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; }
            catch { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate };
            Http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("AIMP-YandexMusic/" + BuildInfo.Version);
        }

        public YandexApi(Settings settings) { _s = settings; }

        public Quality Quality => _s.Quality;

        // ------------------------------------------------------------ транспорт

        private HttpRequestMessage Req(HttpMethod m, string url, bool auth = true, string client = ApiClient)
        {
            var r = new HttpRequestMessage(m, url);
            r.Headers.TryAddWithoutValidation("X-Yandex-Music-Client", client);
            r.Headers.TryAddWithoutValidation("Accept-Language", "ru");
            if (auth && _s.LoggedIn) r.Headers.TryAddWithoutValidation("Authorization", "OAuth " + _s.Token);
            return r;
        }

        public static async Task<HttpResponseMessage> Send(HttpRequestMessage r, int timeoutSec = 20, HttpCompletionOption opt = HttpCompletionOption.ResponseContentRead)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec)))
            {
                try
                {
                    // .NET Framework сам не идёт по перенаправлениям 307/308, а сервер файлов Яндекса отвечает 308
                    for (var hops = 0; ; hops++)
                    {
                        var resp = await Http.SendAsync(r, opt, cts.Token).ConfigureAwait(false);
                        var code = (int)resp.StatusCode;
                        if ((code != 307 && code != 308) || hops >= 5 || resp.Headers.Location == null || r.Method != HttpMethod.Get)
                            return resp;
                        var next = resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(r.RequestUri, resp.Headers.Location);
                        resp.Dispose();
                        var r2 = new HttpRequestMessage(HttpMethod.Get, next);
                        foreach (var h in r.Headers)
                            if (!string.Equals(h.Key, "Authorization", StringComparison.OrdinalIgnoreCase) || next.Host == r.RequestUri.Host)
                                r2.Headers.TryAddWithoutValidation(h.Key, h.Value);
                        r = r2;
                    }
                }
                catch (TaskCanceledException) { throw new YandexException("Сервер не ответил за " + timeoutSec + " с"); }
                catch (HttpRequestException e) { throw new YandexException("Нет связи: " + (e.InnerException?.Message ?? e.Message)); }
            }
        }

        private async Task<object> Call(HttpMethod m, string path, IDictionary<string, string> form = null, string json = null)
        {
            var r = Req(m, path.StartsWith("http") ? path : Api + path);
            if (form != null) r.Content = new FormUrlEncodedContent(form);
            else if (json != null) r.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using (var resp = await Send(r).ConfigureAwait(false))
            {
                var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                object o = null;
                try { o = J.Parse(body); } catch { /* не JSON */ }
                if (!resp.IsSuccessStatusCode)
                {
                    var msg = J.Str(o, "error", "message") ?? J.Str(o, "error", "name") ?? J.Str(o, "error") ?? ("HTTP " + (int)resp.StatusCode);
                    if (resp.StatusCode == HttpStatusCode.Unauthorized) msg = "Вход устарел — войдите заново (" + msg + ")";
                    throw new YandexException(msg, (int)resp.StatusCode);
                }
                return J.Get(o, "result") ?? o;
            }
        }

        private Task<object> Get(string path) => Call(HttpMethod.Get, path);
        private Task<object> Post(string path, IDictionary<string, string> form) => Call(HttpMethod.Post, path, form);

        private string Uid => string.IsNullOrEmpty(_s.Uid) ? throw new YandexException("Сначала войдите в Яндекс") : _s.Uid;

        // ------------------------------------------------------------ вход

        public async Task<(string deviceCode, string userCode, string url, int interval, int expires)> LoginStart()
        {
            var form = new Dictionary<string, string>
            {
                ["client_id"] = ClientId,
                ["device_id"] = _s.DeviceId,
                ["device_name"] = "AIMP (" + Environment.MachineName + ")"
            };
            var r = new HttpRequestMessage(HttpMethod.Post, OAuth + "device/code") { Content = new FormUrlEncodedContent(form) };
            using (var resp = await Send(r).ConfigureAwait(false))
            {
                var o = J.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
                var code = J.Str(o, "device_code");
                if (string.IsNullOrEmpty(code)) throw new YandexException(J.Str(o, "error_description") ?? "Яндекс не выдал код входа");
                return (code, J.Str(o, "user_code"), J.Str(o, "verification_url") ?? "https://ya.ru/device",
                    (int)Math.Max(2, J.Long(o, "interval")), (int)Math.Max(60, J.Long(o, "expires_in")));
            }
        }

        /// <summary>null — ещё ждём подтверждения; иначе токен.</summary>
        public async Task<string> LoginPoll(string deviceCode)
        {
            var form = new Dictionary<string, string>
            {
                ["grant_type"] = "device_code",
                ["code"] = deviceCode,
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret
            };
            var r = new HttpRequestMessage(HttpMethod.Post, OAuth + "token") { Content = new FormUrlEncodedContent(form) };
            using (var resp = await Send(r).ConfigureAwait(false))
            {
                var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var o = J.Parse(body);
                var tok = J.Str(o, "access_token");
                if (!string.IsNullOrEmpty(tok)) return tok;
                if (body.Contains("authorization_pending")) return null;
                throw new YandexException(J.Str(o, "error_description") ?? J.Str(o, "error") ?? body);
            }
        }

        /// <summary>Проверяет токен и запоминает аккаунт.</summary>
        public async Task<string> RefreshAccount()
        {
            var acc = await Get("account/status").ConfigureAwait(false);
            var uid = J.Str(acc, "account", "uid");
            if (string.IsNullOrEmpty(uid)) throw new YandexException("Яндекс не узнал аккаунт — войдите заново");
            _s.Uid = uid;
            _s.Login = J.Str(acc, "account", "login") ?? J.Str(acc, "account", "displayName") ?? uid;
            _s.HasPlus = J.Bool(acc, false, "plus", "hasPlus");
            _s.Save();
            return _s.Login;
        }

        // ------------------------------------------------------------ списки

        public async Task<List<Track>> Tracks(IList<string> ids)
        {
            var result = new List<Track>();
            for (var i = 0; i < ids.Count; i += 200)
            {
                var part = string.Join(",", ids.Skip(i).Take(200));
                var r = await Post("tracks", new Dictionary<string, string> { ["track-ids"] = part, ["with-positions"] = "false" }).ConfigureAwait(false);
                result.AddRange(Track.ListFrom(J.Arr(r)));
            }
            return result;
        }

        public async Task<List<string>> LikeIds()
        {
            var r = await Get("users/" + Uid + "/likes/tracks").ConfigureAwait(false);
            return J.Arr(r, "library", "tracks").Select(x =>
            {
                var id = J.Str(x, "id");
                var album = J.Str(x, "albumId");
                return string.IsNullOrEmpty(album) ? id : id + ":" + album;
            }).Where(x => !string.IsNullOrEmpty(x)).ToList();
        }

        public async Task<List<Track>> Likes()
        {
            var ids = await LikeIds().ConfigureAwait(false);
            return await Tracks(ids).ConfigureAwait(false);
        }

        public async Task<List<(string owner, string kind, string title, long count)>> Playlists()
        {
            var r = await Get("users/" + Uid + "/playlists/list").ConfigureAwait(false);
            return J.Arr(r).Select(p => (J.Str(p, "owner", "uid") ?? J.Str(p, "uid") ?? _s.Uid, J.Str(p, "kind"), J.Str(p, "title") ?? "?", J.Long(p, "trackCount")))
                .Where(p => !string.IsNullOrEmpty(p.Item2)).ToList();
        }

        public async Task<List<Track>> Playlist(string owner, string kind)
        {
            var r = await Get("users/" + owner + "/playlists/" + kind).ConfigureAwait(false);
            var items = J.Arr(r, "tracks");
            var full = new List<Track>();
            var missing = new List<string>();
            foreach (var it in items)
            {
                if (J.Get(it, "track") != null) { var t = Track.From(it); if (t != null) full.Add(t); }
                else
                {
                    var id = J.Str(it, "id");
                    var album = J.Str(it, "albumId");
                    if (!string.IsNullOrEmpty(id)) missing.Add(string.IsNullOrEmpty(album) ? id : id + ":" + album);
                }
            }
            if (missing.Count > 0) full.AddRange(await Tracks(missing).ConfigureAwait(false));
            return full;
        }

        public async Task<List<Track>> Search(string text)
        {
            var q = "search?text=" + Uri.EscapeDataString(text) + "&type=track&page=0&nocorrect=false";
            var r = await Get(q).ConfigureAwait(false);
            return Track.ListFrom(J.Arr(r, "tracks", "results"));
        }

        /// <summary>Популярные треки исполнителя (до 100).</summary>
        public async Task<List<Track>> ArtistTracks(string artistId)
        {
            var r = await Get("artists/" + artistId + "/tracks?page=0&page-size=100").ConfigureAwait(false);
            return Track.ListFrom(J.Arr(r, "tracks"));
        }

        /// <summary>Альбом со всеми треками (по дискам).</summary>
        public async Task<(string title, List<Track> tracks)> Album(string albumId)
        {
            var r = await Get("albums/" + albumId + "/with-tracks").ConfigureAwait(false);
            var items = new List<object>();
            foreach (var volume in J.Arr(r, "volumes")) items.AddRange(J.Arr(volume));
            return (J.Str(r, "title") ?? "Альбом", Track.ListFrom(items));
        }

        public async Task<(string title, List<Track> tracks)> Chart()
        {
            var r = await Get("landing3/chart").ConfigureAwait(false);
            return (J.Str(r, "chart", "title") ?? "Чарт", Track.ListFrom(J.Arr(r, "chart", "tracks")));
        }

        // ------------------------------------------------------------ Моя волна

        public async Task<(string batchId, List<Track> tracks)> WaveTracks(string queueId)
        {
            var q = "rotor/station/" + WaveStation + "/tracks?settings2=true" + (string.IsNullOrEmpty(queueId) ? "" : "&queue=" + Uri.EscapeDataString(queueId));
            var r = await Get(q).ConfigureAwait(false);
            return (J.Str(r, "batchId"), Track.ListFrom(J.Arr(r, "sequence")));
        }

        public async Task WaveFeedback(string batchId, string type, string trackId = null, double playedSec = 0)
        {
            try
            {
                var body = new Dictionary<string, object>
                {
                    ["type"] = type,
                    ["timestamp"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                    ["from"] = "aimp-yandex-music"
                };
                if (trackId != null) body["trackId"] = trackId;
                if (type == "skip" || type == "trackFinished") body["totalPlayedSeconds"] = Math.Round(playedSec, 1);
                var q = "rotor/station/" + WaveStation + "/feedback" + (string.IsNullOrEmpty(batchId) ? "" : "?batch-id=" + Uri.EscapeDataString(batchId));
                await Call(HttpMethod.Post, q, json: J.Stringify(body)).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                Log.Info("Отзыв для «Моей волны» не отправлен: " + e.Message);
            }
        }

        // ------------------------------------------------------------ лайки

        public Task Like(string id, bool on) =>
            Post("users/" + Uid + "/likes/tracks/" + (on ? "add-multiple" : "remove"), new Dictionary<string, string> { ["track-ids"] = id });

        public Task Dislike(string id) =>
            Post("users/" + Uid + "/dislikes/tracks/add-multiple", new Dictionary<string, string> { ["track-ids"] = id });

        // ------------------------------------------------------------ ссылка на файл

        public void ForgetLinks()
        {
            lock (_links) _links.Clear();
        }

        /// <summary>Прямая ссылка на файл трека в выбранном качестве.</summary>
        public async Task<TrackLink> ResolveUrl(string id)
        {
            var q = _s.Quality;
            var key = id + "|" + q;
            lock (_links)
            {
                if (_links.TryGetValue(key, out var c) && DateTime.UtcNow - c.at < TimeSpan.FromMinutes(5)) return c.link;
            }
            TrackLink link = null;
            if (q == Quality.Lossless)
            {
                try { link = await ResolveFileInfo(id, "lossless", "flac,flac-mp4").ConfigureAwait(false); }
                catch (Exception e) { Log.Info("FLAC для " + id + " не получен: " + e.Message); }
                if (link == null) Log.Info("Трек " + id + ": FLAC недоступен, играю MP3");
            }
            if (link == null) link = await ResolveDownloadInfo(id, q == Quality.Economy ? 192 : 1000).ConfigureAwait(false);
            lock (_links) _links[key] = (DateTime.UtcNow, link);
            return link;
        }

        /// <summary>Старый способ (download-info): только MP3, зато без подписи приложения.</summary>
        private async Task<TrackLink> ResolveDownloadInfo(string id, int maxRate)
        {
            var list = J.Arr(await Get("tracks/" + id + "/download-info").ConfigureAwait(false));
            object best = null;
            long bestRate = -1;
            var bestPreview = true;
            foreach (var o in list)
            {
                if (J.Str(o, "codec") != "mp3") continue;
                var preview = J.Bool(o, false, "preview");
                var br = J.Long(o, "bitrateInKbps");
                // полная версия важнее отрывка; затем — ближайший к лимиту битрейт
                var better = best == null
                             || (bestPreview && !preview)
                             || (bestPreview == preview && (br <= maxRate ? (bestRate > maxRate || br > bestRate) : (bestRate > maxRate && br < bestRate)));
                if (better) { best = o; bestRate = br; bestPreview = preview; }
            }
            if (best == null) throw new YandexException("Трек недоступен для прослушивания");
            var infoUrl = J.Str(best, "downloadInfoUrl");
            string xml;
            using (var resp = await Send(Req(HttpMethod.Get, infoUrl)).ConfigureAwait(false))
            {
                xml = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) throw new YandexException("Ссылка на файл не выдана (HTTP " + (int)resp.StatusCode + ")");
            }
            string Tag(string t) => Regex.Match(xml, "<" + t + ">([^<]*)</" + t + ">").Groups[1].Value;
            var host = Tag("host");
            var path = Tag("path");
            var ts = Tag("ts");
            var s = Tag("s");
            if (host == "" || path == "" || ts == "" || s == "") throw new YandexException("Яндекс прислал непонятную ссылку на файл");
            var sign = Md5(SignSalt + path.Substring(1) + s);
            return new TrackLink
            {
                Url = "https://" + host + "/get-mp3/" + sign + "/" + ts + path,
                Preview = bestPreview,
                Bitrate = (int)bestRate,
                Codec = "mp3"
            };
        }

        /// <summary>
        /// Новый способ (get-file-info, как у настольного приложения Яндекса): умеет FLAC.
        /// Берём только незашифрованный вариант (transport=raw).
        /// </summary>
        private async Task<TrackLink> ResolveFileInfo(string id, string quality, string codecs)
        {
            const string transport = "raw";
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            string sign;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(DesktopSignKey)))
                sign = Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(ts + id + quality + codecs.Replace(",", "") + transport)));
            sign = sign.Substring(0, sign.Length - 1);
            var url = Api + "get-file-info?ts=" + ts + "&trackId=" + Uri.EscapeDataString(id) + "&quality=" + quality +
                      "&codecs=" + Uri.EscapeDataString(codecs) + "&transports=" + transport + "&sign=" + Uri.EscapeDataString(sign);
            using (var resp = await Send(Req(HttpMethod.Get, url, client: DesktopClient)).ConfigureAwait(false))
            {
                var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) throw new YandexException("get-file-info: HTTP " + (int)resp.StatusCode);
                var o = J.Parse(body);
                var info = J.Get(o, "result", "downloadInfo") ?? J.Get(o, "downloadInfo") ?? J.Get(o, "result");
                var u = J.Str(info, "url") ?? J.Arr(info, "urls").Select(x => x?.ToString()).FirstOrDefault(x => !string.IsNullOrEmpty(x));
                var tr = J.Str(info, "transport");
                var codec = J.Str(info, "codec") ?? "?";
                if (string.IsNullOrEmpty(u) || (tr != null && tr != "raw")) return null;
                if (!codec.StartsWith("flac")) return null; // просили FLAC — иначе лучше обычный MP3 320
                return new TrackLink { Url = u, Codec = codec, Bitrate = (int)J.Long(info, "bitrate"), Preview = false };
            }
        }

        private static string Md5(string text)
        {
            using (var md5 = MD5.Create())
                return string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        // ------------------------------------------------------------ пометки ИИ

        /// <summary>"" — без пометки, "maybe", "partial", "full"; "?" — не удалось узнать.</summary>
        public async Task<string> AiLevel(string id)
        {
            lock (_s) { if (_s.AiCache.TryGetValue(id, out var c)) return c; }
            var lvl = "?";
            try
            {
                var r = await Get("tracks/" + id + "/credits").ConfigureAwait(false);
                var ai = J.Arr(r, "credits").FirstOrDefault(x => Regex.IsMatch(J.Str(x, "title") ?? "", "Использование ИИ|AI usage", RegexOptions.IgnoreCase));
                if (ai == null) lvl = "";
                else
                {
                    var v = (J.Str(ai, "value") ?? "").ToLowerInvariant();
                    lvl = Regex.IsMatch(v, "возможно|maybe|possibly") ? "maybe" : Regex.IsMatch(v, "частично|partial") ? "partial" : "full";
                }
            }
            catch (Exception e)
            {
                Log.Info("Пометка ИИ для " + id + " не получена: " + e.Message);
            }
            if (lvl != "?")
            {
                lock (_s) _s.AiCache[id] = lvl;
            }
            return lvl;
        }

        public bool AiBlocked(string level)
        {
            if (string.IsNullOrEmpty(level) || level == "?") return false;
            switch (_s.Ai)
            {
                case AiMode.Skip: return true;
                case AiMode.SkipSure: return level != "maybe";
                default: return false;
            }
        }

        public async Task<List<Track>> FilterAi(List<Track> tracks)
        {
            if (_s.Ai == AiMode.Off) return tracks;
            var levels = new string[tracks.Count];
            for (var i = 0; i < tracks.Count; i += 8)
            {
                var part = Enumerable.Range(i, Math.Min(8, tracks.Count - i)).ToList();
                var res = await Task.WhenAll(part.Select(k => AiLevel(tracks[k].Id))).ConfigureAwait(false);
                for (var k = 0; k < part.Count; k++) levels[part[k]] = res[k];
            }
            var ok = tracks.Where((t, k) => !AiBlocked(levels[k])).ToList();
            if (ok.Count != tracks.Count) Log.Info("Пропущено ИИ-треков: " + (tracks.Count - ok.Count));
            _s.Save();
            return ok;
        }
    }
}
