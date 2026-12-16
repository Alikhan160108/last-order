using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LastOrder
{
    public static class Loc
    {
        public const string ResourcePath = "Loc/en";

        static readonly Dictionary<string, string> exact = new Dictionary<string, string>();
        static readonly List<(Regex pattern, string target)> templates = new List<(Regex, string)>();
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        static bool loaded;

        public static bool English => GameSettings.Language == 1;
        public static int Version { get; private set; }

        public static event System.Action Changed;

        public static void Reload()
        {
            cache.Clear();
            Version++;
            Changed?.Invoke();
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null) Parse(asset.text);
        }

        public static void Parse(string text)
        {
            exact.Clear();
            templates.Clear();
            cache.Clear();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                int tab = line.IndexOf('\t');
                if (line.Length == 0 || line[0] == '#' || tab <= 0) continue;
                Add(Unescape(line.Substring(0, tab)), Unescape(line.Substring(tab + 1)));
            }
            loaded = true;
        }

        public static void Add(string ru, string en)
        {
            if (string.IsNullOrEmpty(ru) || en == null) return;
            if (Regex.IsMatch(ru, @"\{\d+\}"))
            {
                var parts = Regex.Split(ru, @"\{(\d+)\}");
                var sb = new StringBuilder("^");
                for (int i = 0; i < parts.Length; i++)
                    sb.Append(i % 2 == 0 ? Regex.Escape(parts[i]) : "(?<a" + parts[i] + ">.*?)");
                sb.Append('$');
                templates.Add((new Regex(sb.ToString(), RegexOptions.Singleline), en));
            }
            else exact[ru] = en;
        }

        static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");

        public static string T(string ru)
        {
            if (string.IsNullOrEmpty(ru) || !English || !HasCyrillic(ru)) return ru;
            EnsureLoaded();
            if (cache.TryGetValue(ru, out var hit)) return hit;
            string result = Translate(ru, 0);
            if (cache.Count > 4000) cache.Clear();
            cache[ru] = result;
            return result;
        }

        public static string Translate(string ru, int depth)
        {
            if (ru.IndexOf('\r') >= 0) ru = ru.Replace("\r\n", "\n");
            if (exact.TryGetValue(ru, out var en)) return en;
            if (depth >= 4) return ru;
            foreach (var (pattern, target) in templates)
            {
                var m = pattern.Match(ru);
                if (!m.Success) continue;
                return Regex.Replace(target, @"\{(\d+)\}", g =>
                {
                    var arg = m.Groups["a" + g.Groups[1].Value];
                    return arg.Success ? Translate(arg.Value, depth + 1) : g.Value;
                });
            }
            if (TrySplit(ru, "\n\n", depth, out en)) return en;
            if (TrySplit(ru, "\n", depth, out en)) return en;
            return ru;
        }

        static bool TrySplit(string ru, string separator, int depth, out string result)
        {
            result = ru;
            if (ru.IndexOf(separator, System.StringComparison.Ordinal) < 0) return false;
            var parts = ru.Split(new[] { separator }, System.StringSplitOptions.None);
            var sb = new StringBuilder();
            bool changed = false;
            for (int i = 0; i < parts.Length;)
            {
                int j = parts.Length - 1;
                while (j > i && !exact.ContainsKey(string.Join(separator, parts, i, j - i + 1))) j--;
                string piece = string.Join(separator, parts, i, j - i + 1);
                string translated = j > i ? exact[piece] : Translate(piece, depth + 1);
                if (translated != piece) changed = true;
                if (i > 0) sb.Append(separator);
                sb.Append(translated);
                i = j + 1;
            }
            result = sb.ToString();
            return changed;
        }

        public static bool HasCyrillic(string s)
        {
            foreach (char c in s)
                if (c >= 'Ѐ' && c <= 'ӿ') return true;
            return false;
        }

        public static string F(string ru, params object[] args) => string.Format(T(ru), args);
    }
}
