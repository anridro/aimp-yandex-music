using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AIMP.SDK;
using AIMP.SDK.Objects;

namespace AimpYandexMusic
{
    /// <summary>
    /// Файл трека, который скачивается в память в фоне. Читатели ждут нужные байты,
    /// поэтому воспроизведение начинается сразу, не дожидаясь конца загрузки.
    /// Последние несколько треков держим, чтобы повторное открытие (теги, перемотка) не качало заново.
    /// </summary>
    internal sealed class TrackBuffer
    {
        private static readonly LinkedList<TrackBuffer> Recent = new LinkedList<TrackBuffer>();
        private const int Keep = 3;

        /// <summary>Как пришёл последний открытый трек (для подсказки и отчёта).</summary>
        public static (string id, TrackLink link) LastLink;

        public readonly string Id;
        public readonly string Key;
        public readonly bool Preview;
        private readonly object _lock = new object();
        private byte[] _data;
        private long _length;
        private long _received;
        private bool _done;
        private string _error;

        private TrackBuffer(string id, string key, bool preview) { Id = id; Key = key; Preview = preview; }

        /// <summary>Забыть скачанные треки (после смены качества).</summary>
        public static void Forget()
        {
            lock (Recent) Recent.Clear();
        }

        public long Length { get { lock (_lock) return _length; } }

        public static TrackBuffer Open(YandexApi api, string id, Quality quality)
        {
            var key = id + "|" + quality;
            lock (Recent)
            {
                foreach (var b in Recent)
                {
                    if (b.Key != key) continue;
                    lock (b._lock)
                        if (b._error == null)
                        {
                            Recent.Remove(b);
                            Recent.AddFirst(b);
                            return b;
                        }
                }
            }

            var link = api.ResolveUrl(id).GetAwaiter().GetResult();
            var buf = new TrackBuffer(id, key, link.Preview);
            var resp = YandexApi.Send(new HttpRequestMessage(HttpMethod.Get, link.Url), 30, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
            {
                resp.Dispose();
                throw new YandexException("Файл трека не отдан (HTTP " + (int)resp.StatusCode + ")", (int)resp.StatusCode);
            }
            var len = resp.Content.Headers.ContentLength;
            if (len.HasValue && len.Value > 0 && len.Value < 400L * 1024 * 1024)
            {
                buf._length = len.Value;
                buf._data = new byte[len.Value];
                Task.Run(() => buf.Download(resp));
            }
            else
            {
                // размер неизвестен — качаем целиком, потом отдаём
                using (resp)
                {
                    var all = resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                    buf._data = all;
                    buf._length = buf._received = all.Length;
                    buf._done = true;
                }
            }
            Log.Info("Трек " + id + ": " + link.Describe() + ", " + (buf._length / 1024) + " КБ");
            LastLink = (id, link);

            lock (Recent)
            {
                Recent.AddFirst(buf);
                while (Recent.Count > Keep) Recent.RemoveLast();
            }
            return buf;
        }

        private async Task Download(HttpResponseMessage resp)
        {
            try
            {
                using (resp)
                using (var s = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                {
                    var chunk = new byte[64 * 1024];
                    while (true)
                    {
                        var readTask = s.ReadAsync(chunk, 0, chunk.Length);
                        if (await Task.WhenAny(readTask, Task.Delay(TimeSpan.FromSeconds(30))).ConfigureAwait(false) != readTask)
                            throw new IOException("загрузка остановилась (30 с без данных)");
                        var n = await readTask.ConfigureAwait(false);
                        if (n <= 0) break;
                        lock (_lock)
                        {
                            var room = (int)Math.Min(n, _length - _received);
                            if (room > 0) Buffer.BlockCopy(chunk, 0, _data, (int)_received, room);
                            _received += room;
                            Monitor.PulseAll(_lock);
                        }
                    }
                }
                lock (_lock)
                {
                    if (_received < _length) _length = _received; // сервер прислал меньше обещанного
                    _done = true;
                    Monitor.PulseAll(_lock);
                }
            }
            catch (Exception e)
            {
                Log.Error("Загрузка трека " + Id + " прервана", e);
                lock (_lock)
                {
                    _error = e.Message;
                    _done = true;
                    Monitor.PulseAll(_lock);
                }
            }
        }

        /// <summary>Копирует байты [pos, pos+count) в buffer, дожидаясь загрузки. Возвращает сколько скопировано.</summary>
        public int ReadAt(long pos, byte[] buffer, int count)
        {
            lock (_lock)
            {
                var want = Math.Min(pos + count, _length);
                var deadline = DateTime.UtcNow.AddSeconds(45);
                while (_received < want && !_done)
                {
                    var left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) break;
                    Monitor.Wait(_lock, left < TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1));
                }
                var avail = Math.Min(_received, _length) - pos;
                if (avail <= 0) return 0;
                var n = (int)Math.Min(avail, count);
                Buffer.BlockCopy(_data, (int)pos, buffer, 0, n);
                return n;
            }
        }
    }

    /// <summary>Поток для AIMP поверх TrackBuffer: у каждого открытия своя позиция.</summary>
    internal sealed class TrackStream : IAimpStream
    {
        private readonly TrackBuffer _buf;
        private readonly long _offset;
        private readonly long _size;
        private long _pos;

        public TrackStream(TrackBuffer buf, long offset, long size)
        {
            _buf = buf;
            var len = buf.Length;
            _offset = Math.Max(0, Math.Min(offset, len));
            _size = size > 0 ? Math.Min(size, len - _offset) : len - _offset;
        }

        public long GetSize() => _size;

        public AimpActionResult SetSize(long value) => new AimpActionResult(ActionResultType.NotImplemented);

        public long GetPosition() => _pos;

        public AimpActionResult Seek(long offset, SeekOrigin mode)
        {
            long target;
            switch (mode)
            {
                case SeekOrigin.Current: target = _pos + offset; break;
                case SeekOrigin.End: target = _size + offset; break;
                default: target = offset; break;
            }
            if (target < 0 || target > _size) return new AimpActionResult(ActionResultType.InvalidArguments);
            _pos = target;
            return new AimpActionResult(ActionResultType.OK);
        }

        public int Read(byte[] buffer, int count)
        {
            if (count <= 0 || _pos >= _size) return 0;
            var n = _buf.ReadAt(_offset + _pos, buffer, (int)Math.Min(count, _size - _pos));
            _pos += n;
            return n;
        }

        public AimpActionResult Write(byte[] buffer, int count, out int written)
        {
            written = 0;
            return new AimpActionResult(ActionResultType.NotImplemented);
        }

        public void Dispose() { }
    }
}
