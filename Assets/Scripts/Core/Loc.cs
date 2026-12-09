using System.Collections.Generic;

namespace GrappleStrike
{
    /// <summary>
    /// UI language. The source strings are Portuguese (Brazil); <see cref="T"/> returns the English text when the
    /// player picked English, falling back to the Portuguese text when a string has no translation.
    /// </summary>
    public static partial class Loc
    {
        public static bool En => GameSettings.Language == 1;

        public static string T(string pt)
        {
            if (!En || string.IsNullOrEmpty(pt)) return pt;
            return Dict.TryGetValue(pt, out var en) ? en : pt;
        }

        /// <summary>Picks between two literal texts (for strings built with numbers or names).</summary>
        public static string P(string pt, string en) => En ? en : pt;

        /// <summary>Translates a whole list (toolbar labels) and keeps the result until the language changes, so OnGUI allocates nothing.</summary>
        public sealed class List
        {
            readonly string[] pt;
            string[] cache;
            int cacheLang = -1;
            public List(params string[] pt) { this.pt = pt; }
            public string[] Items
            {
                get
                {
                    int l = GameSettings.Language;
                    if (cache == null || cacheLang != l)
                    {
                        cache = new string[pt.Length];
                        for (int i = 0; i < pt.Length; i++) cache[i] = T(pt[i]);
                        cacheLang = l;
                    }
                    return cache;
                }
            }
        }

        static Dictionary<string, string> dict;
        static Dictionary<string, string> Dict
        {
            get
            {
                if (dict == null) { dict = new Dictionary<string, string>(1024); Fill(dict); }
                return dict;
            }
        }

        static partial void Fill(Dictionary<string, string> d);
    }
}
