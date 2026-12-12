using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AimpYandexMusic
{
    internal enum Quality
    {
        Economy = 0,   // MP3 192 кбит/с
        High = 1,      // MP3 до 320 кбит/с
        Lossless = 2   // FLAC, если есть; иначе MP3 320
    }

    internal enum AiMode
    {
        Off = 0,       // играть всё
        SkipSure = 1,  // пропускать треки с пометкой «ИИ» и «частично ИИ»
        Skip = 2       // пропускать всё, где есть любая пометка об ИИ (включая «возможно»)
    }

    /// <summary>Настройки плагина: YandexMusic.json в папке профиля AIMP.</summary>
    internal sealed class Settings
    {
        private readonly string _file;

        public string Token = "";
        public string Uid = "";
        public string Login = "";
        public bool HasPlus;
        public string DeviceId = "";
        public Quality Quality = Quality.High;
        public AiMode Ai = AiMode.SkipSure;
        public bool AutoUpdate = true;
        public bool BetaUpdates = true;
        public long UpdateChecked;
        public string UpdateDeclined = "";
        public long FirstRun;
        public bool DonateAsked;
        public bool HotkeyTipShown;
        public Dictionary<string, string> AiCache = new Dictionary<string, string>();

        public bool LoggedIn => !string.IsNullOrEmpty(Token);

        public static string QualityName(Quality q) =>
            q == Quality.Lossless ? "Без потерь (FLAC)" : q == Quality.High ? "Высокое (MP3 320)" : "Экономное (MP3 192)";

        public Settings(string profileDir)
        {
            _file = Path.Combine(profileDir, "YandexMusic.json");
            Load();
            if (string.IsNullOrEmpty(DeviceId) || FirstRun == 0)
            {
                if (string.IsNullOrEmpty(DeviceId)) DeviceId = Guid.NewGuid().ToString("N").Substring(0, 16);
                if (FirstRun == 0) FirstRun = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Save();
            }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_file)) return;
                var o = J.Parse(File.ReadAllText(_file, Encoding.UTF8));
                Token = J.Str(o, "token") ?? "";
                Uid = J.Str(o, "uid") ?? "";
                Login = J.Str(o, "login") ?? "";
                HasPlus = J.Bool(o, false, "hasPlus");
                DeviceId = J.Str(o, "deviceId") ?? "";
                if (J.Get(o, "quality") != null) Quality = (Quality)Math.Max(0, Math.Min(2, J.Long(o, "quality")));
                else Quality = J.Bool(o, true, "highQuality") ? Quality.High : Quality.Economy; // настройка до beta.4
                Ai = (AiMode)J.Long(o, "ai");
                if (J.Get(o, "ai") == null) Ai = AiMode.SkipSure;
                AutoUpdate = J.Bool(o, true, "autoUpdate");
                BetaUpdates = J.Bool(o, true, "betaUpdates");
                UpdateChecked = J.Long(o, "updateChecked");
                UpdateDeclined = J.Str(o, "updateDeclined") ?? "";
                FirstRun = J.Long(o, "firstRun");
                DonateAsked = J.Bool(o, false, "donateAsked");
                HotkeyTipShown = J.Bool(o, false, "hotkeyTipShown");
                if (J.Get(o, "aiCache") is IDictionary<string, object> c)
                    foreach (var kv in c) AiCache[kv.Key] = kv.Value?.ToString() ?? "";
            }
            catch (Exception e)
            {
                Log.Error("Настройки не прочитаны", e);
            }
        }

        public void Save()
        {
            lock (this)
            {
                try
                {
                    if (AiCache.Count > 8000)
                    {
                        var drop = 0;
                        foreach (var k in new List<string>(AiCache.Keys))
                        {
                            if (drop++ > 2000) break;
                            AiCache.Remove(k);
                        }
                    }
                    var o = new Dictionary<string, object>
                    {
                        ["token"] = Token,
                        ["uid"] = Uid,
                        ["login"] = Login,
                        ["hasPlus"] = HasPlus,
                        ["deviceId"] = DeviceId,
                        ["quality"] = (int)Quality,
                        ["ai"] = (int)Ai,
                        ["autoUpdate"] = AutoUpdate,
                        ["betaUpdates"] = BetaUpdates,
                        ["updateChecked"] = UpdateChecked,
                        ["updateDeclined"] = UpdateDeclined,
                        ["firstRun"] = FirstRun,
                        ["donateAsked"] = DonateAsked,
                        ["hotkeyTipShown"] = HotkeyTipShown,
                        ["aiCache"] = new Dictionary<string, string>(AiCache)
                    };
                    var tmp = _file + ".tmp";
                    File.WriteAllText(tmp, J.Stringify(o), Encoding.UTF8);
                    if (File.Exists(_file)) File.Delete(_file);
                    File.Move(tmp, _file);
                }
                catch (Exception e)
                {
                    Log.Error("Настройки не сохранены", e);
                }
            }
        }
    }
}
