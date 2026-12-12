using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace AimpYandexMusic
{
    internal sealed class UpdateInfo
    {
        public string Version;
        public string AssetUrl;
        public string PageUrl;
        public string Notes;
        public bool Newer;
    }

    /// <summary>Обновление из выпусков GitHub: anridro/aimp-yandex-music.</summary>
    internal static class Updater
    {
        public static string Arch => Environment.Is64BitProcess ? "x64" : "x86";
        // YandexMusic-<версия>-x64.zip (до 0.1.0-beta.2 — YandexMusic-x64.zip)
        public static string AssetName => "YandexMusic-<версия>-" + Arch + ".zip";

        private static bool IsOurAsset(string name) =>
            name != null && System.Text.RegularExpressions.Regex.IsMatch(name, "^YandexMusic(-[0-9][^/]*)?-" + Arch + @"\.zip$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static string PluginDir => Path.GetDirectoryName(typeof(Updater).Assembly.Location);

        public static async Task<UpdateInfo> Check(bool beta)
        {
            var r = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + BuildInfo.Repo + "/releases?per_page=15");
            r.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            using (var resp = await YandexApi.Send(r).ConfigureAwait(false))
            {
                var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) throw new YandexException("GitHub ответил HTTP " + (int)resp.StatusCode);
                var rel = J.Arr(J.Parse(body)).FirstOrDefault(x => !J.Bool(x, false, "draft") && (beta || !J.Bool(x, false, "prerelease")));
                if (rel == null) return new UpdateInfo { Version = "", Newer = false };
                var ver = (J.Str(rel, "tag_name") ?? "").TrimStart('v');
                var asset = J.Arr(rel, "assets").FirstOrDefault(a => IsOurAsset(J.Str(a, "name")));
                return new UpdateInfo
                {
                    Version = ver,
                    AssetUrl = J.Str(asset, "browser_download_url"),
                    PageUrl = J.Str(rel, "html_url") ?? "https://github.com/" + BuildInfo.Repo + "/releases",
                    Notes = J.Str(rel, "body") ?? "",
                    Newer = BuildInfo.Version != "dev" && Compare(ver, BuildInfo.Version) > 0
                };
            }
        }

        /// <summary>Сравнение версий вида 1.2.3 и 1.2.3-beta.4 (бета младше выпуска).</summary>
        public static int Compare(string a, string b)
        {
            int[] Nums(string v) => v.Split('-')[0].Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();
            var x1 = Nums(a);
            var y1 = Nums(b);
            for (var i = 0; i < Math.Max(x1.Length, y1.Length); i++)
            {
                var d = (i < x1.Length ? x1[i] : 0) - (i < y1.Length ? y1[i] : 0);
                if (d != 0) return d;
            }
            var ap = a.Contains("-");
            var bp = b.Contains("-");
            if (ap != bp) return ap ? -1 : 1;
            if (!ap) return 0;
            int Tail(string v) => int.TryParse(new string(v.Substring(v.IndexOf('-')).Where(char.IsDigit).ToArray()), out var n) ? n : 0;
            return Tail(a) - Tail(b);
        }

        /// <summary>
        /// Скачивает архив и кладёт файлы в папку плагина. Загруженные DLL Windows разрешает
        /// переименовать, поэтому старые файлы становятся *.old и удаляются при следующем запуске.
        /// </summary>
        public static async Task Install(UpdateInfo u)
        {
            if (string.IsNullOrEmpty(u.AssetUrl)) throw new YandexException("В выпуске " + u.Version + " нет файла " + AssetName);
            var tmp = Path.Combine(Path.GetTempPath(), "aimp-yandex-music-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tmp);
            try
            {
                var zip = Path.Combine(tmp, "update.zip");
                using (var resp = await YandexApi.Send(new HttpRequestMessage(HttpMethod.Get, u.AssetUrl), 120).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) throw new YandexException("Архив не скачался (HTTP " + (int)resp.StatusCode + ")");
                    File.WriteAllBytes(zip, await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                }
                var unpack = Path.Combine(tmp, "x");
                ZipFile.ExtractToDirectory(zip, unpack);
                var main = Directory.GetFiles(unpack, "YandexMusic_plugin.dll", SearchOption.AllDirectories).FirstOrDefault()
                           ?? throw new YandexException("В архиве нет YandexMusic_plugin.dll");
                var src = Path.GetDirectoryName(main);
                var dst = PluginDir;
                foreach (var f in Directory.GetFiles(src))
                {
                    var target = Path.Combine(dst, Path.GetFileName(f));
                    if (File.Exists(target))
                    {
                        var old = target + ".old";
                        if (File.Exists(old))
                        {
                            try { File.Delete(old); }
                            catch { old = target + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".old"; }
                        }
                        File.Move(target, old);
                    }
                    File.Copy(f, target);
                }
                Log.Info("Установлено обновление " + u.Version + " в " + dst);
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        public static void CleanupOldFiles()
        {
            try
            {
                foreach (var f in Directory.GetFiles(PluginDir, "*.old"))
                {
                    try { File.Delete(f); } catch { /* ещё занят — удалим в следующий раз */ }
                }
            }
            catch { }
        }
    }
}
