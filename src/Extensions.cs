using System;
using System.IO;
using AIMP.SDK;
using AIMP.SDK.FileManager;
using AIMP.SDK.FileManager.Commands;
using AIMP.SDK.FileManager.Extensions;
using AIMP.SDK.FileManager.Objects;
using AIMP.SDK.Objects;

namespace AimpYandexMusic
{
    /// <summary>
    /// «Файловая система» yandexmusic://track/ID.mp3 — AIMP открывает такие адреса через нас,
    /// а мы отдаём ему поток MP3 из Яндекса.
    /// </summary>
    internal sealed class YandexFileSystem : IAimpExtensionFileSystem, IAimpFileSystemCommandStreaming, IAimpFileSystemCommandFileInfo
    {
        private readonly Func<YandexApi> _api;

        public YandexFileSystem(Func<YandexApi> api) { _api = api; }

        public string Schema => Track.Scheme;

        public bool ReadOnly => true;

        public AimpActionResult<IAimpStream> CreateStream(string fileName, FileStreamingType flags, long offset, long size)
        {
            var id = Track.IdFromUri(fileName);
            if (id == null) return new AimpActionResult<IAimpStream>(ActionResultType.InvalidArguments);
            try
            {
                var api = _api();
                var buf = TrackBuffer.Open(api, id, api.Quality);
                Plugin.Instance?.NotifyPlaybackOk();
                return new AimpActionResult<IAimpStream>(new TrackStream(buf, offset, size));
            }
            catch (Exception e)
            {
                Log.Error("Трек " + id + " не открылся", e);
                Plugin.Instance?.NotifyPlaybackError(id, e.Message);
                return new AimpActionResult<IAimpStream>(ActionResultType.Fail);
            }
        }

        public AimpActionResult<AimpFileAttributes> GetFileAttrs(string fileName) =>
            new AimpActionResult<AimpFileAttributes>(new AimpFileAttributes { Attributes = FileAttributes.ReadOnly });

        public AimpActionResult<long> GetFileSize(string file) =>
            new AimpActionResult<long>(ActionResultType.NotImplemented);

        public AimpActionResult IsFileExists(string file) =>
            new AimpActionResult(Track.IdFromUri(file) != null ? ActionResultType.OK : ActionResultType.Fail);
    }

    /// <summary>Название, исполнитель и обложка для треков Яндекса — из кэша плагина.</summary>
    internal sealed class YandexFileInfoProvider : IAimpExtensionFileInfoProvider
    {
        public AimpActionResult GetFileInfo(string fileUri, ref IAimpFileInfo fileInfo)
        {
            var id = Track.IdFromUri(fileUri);
            var t = TrackCache.Get(id);
            if (t == null || fileInfo == null) return new AimpActionResult(ActionResultType.Fail);
            Fill(fileInfo, t);
            var cover = TrackCache.Cover(id);
            if (cover != null)
            {
                try { fileInfo.AlbumArt = cover; } catch (Exception e) { Log.Info("Обложка не передана в AIMP: " + e.Message); }
            }
            return new AimpActionResult(ActionResultType.OK);
        }

        public AimpActionResult GetFileInfo(IAimpStream stream, ref IAimpFileInfo fileInfo) =>
            new AimpActionResult(ActionResultType.NotImplemented);

        public static void Fill(IAimpFileInfo fi, Track t)
        {
            fi.FileName = t.Uri;
            fi.Title = t.Title ?? "";
            fi.Artist = t.Artist ?? "";
            fi.Album = t.Album ?? "";
            if (!string.IsNullOrEmpty(t.Year)) fi.Date = t.Year;
            if (!string.IsNullOrEmpty(t.Genre)) fi.Genre = t.Genre;
            if (t.DurationSec > 0) fi.Duration = t.DurationSec;
            fi.URL = "https://music.yandex.ru/track/" + t.Id;
        }
    }
}
