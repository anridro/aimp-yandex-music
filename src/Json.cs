using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace AimpYandexMusic
{
    /// <summary>Мелкие помощники для разбора JSON без внешних библиотек.</summary>
    internal static class J
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };

        public static object Parse(string json) => string.IsNullOrWhiteSpace(json) ? null : Serializer.DeserializeObject(json);

        public static string Stringify(object o) => Serializer.Serialize(o);

        public static object Get(object o, params string[] path)
        {
            foreach (var key in path)
            {
                if (o is IDictionary<string, object> d && d.TryGetValue(key, out var v)) o = v;
                else return null;
            }
            return o;
        }

        public static string Str(object o, params string[] path)
        {
            var v = Get(o, path);
            if (v == null) return null;
            return v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v.ToString();
        }

        public static long Long(object o, params string[] path)
        {
            var v = Get(o, path);
            if (v == null) return 0;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        public static bool Bool(object o, bool def, params string[] path)
        {
            var v = Get(o, path);
            return v is bool b ? b : def;
        }

        public static List<object> Arr(object o, params string[] path)
        {
            var v = path.Length == 0 ? o : Get(o, path);
            var list = new List<object>();
            if (v is IEnumerable e && !(v is string) && !(v is IDictionary))
                foreach (var x in e) list.Add(x);
            return list;
        }
    }
}
