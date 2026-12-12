using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AimpYandexMusic
{
    /// <summary>Свой журнал в папке профиля AIMP: YandexMusic.log (не больше ~512 КБ).</summary>
    internal static class Log
    {
        private static readonly object Lock = new object();
        private static string _file;

        public static void Init(string profileDir)
        {
            _file = Path.Combine(profileDir, "YandexMusic.log");
        }

        public static void Info(string msg) => Write("INF", msg);

        public static void Error(string msg, Exception e = null) =>
            Write("ERR", e == null ? msg : msg + ": " + e.GetType().Name + ": " + e.Message + (e.InnerException != null ? " → " + e.InnerException.Message : ""));

        private static void Write(string level, string msg)
        {
            if (_file == null) return;
            try
            {
                msg = Regex.Replace(msg ?? "", @"(OAuth\s+|access_token=|token["":=\s]+)[\w\-\.]{10,}", "$1***");
                var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + msg + Environment.NewLine;
                lock (Lock)
                {
                    var fi = new FileInfo(_file);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        var all = File.ReadAllText(_file, Encoding.UTF8);
                        File.WriteAllText(_file, all.Substring(all.Length / 2), Encoding.UTF8);
                    }
                    File.AppendAllText(_file, line, Encoding.UTF8);
                }
            }
            catch
            {
                // журнал не должен ронять плагин
            }
        }

        public static string Tail(int lines)
        {
            try
            {
                lock (Lock)
                {
                    if (_file == null || !File.Exists(_file)) return "";
                    var all = File.ReadAllLines(_file, Encoding.UTF8);
                    var start = Math.Max(0, all.Length - lines);
                    return string.Join(Environment.NewLine, all, start, all.Length - start);
                }
            }
            catch (Exception e)
            {
                return "(журнал не прочитан: " + e.Message + ")";
            }
        }
    }
}
