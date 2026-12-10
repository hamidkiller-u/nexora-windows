using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nexora.Core.Configuration;

namespace Nexora.App.Localization;

internal sealed class LabelTranslator
{
    private static readonly Regex Protected = new(@"[a-z][a-z0-9+.-]*://[^\s<>]+|[\p{L}\p{Nd}._%+\-]+@(?:[a-z0-9-]+\.)+[a-z]{2,}|@[^\s|,;()<>]+|(?<![\p{L}\p{Nd}_@.\-])(?:[a-z0-9-]+\.)+[a-z]{2,}(?::\d+)?(?:/[^\s<>]*)?", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly Dictionary<(AppLanguage,string),string> _cache = new();
    private readonly object _cacheGate = new();
    private readonly Dictionary<string, string> _persian = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _english = new(StringComparer.OrdinalIgnoreCase);
    private readonly Regex _toPersian;
    private readonly Regex _toEnglish;

    public LabelTranslator((string English, string Persian)[] words)
    {
        foreach (var pair in words)
        {
            _persian.TryAdd(Normalise(pair.English), pair.Persian);
            _english.TryAdd(Normalise(pair.Persian), pair.English);
        }
        _english["ایرانسل"] = "Irancell";
        _english["همراه اول"] = "MCI";
        _english["نیم بها"] = "Half price";
        _english["بدون تبلیغات"] = "No ads";
        _persian["نیم بها"] = "نیم بها";
        _persian["نیمبها"] = "نیم بها";
        _toPersian = Pattern(_persian.Keys);
        _toEnglish = Pattern(_english.Keys);
    }

    internal static string TransformUnprotected(string value, Func<string, string> transform)
    {
        var result = new System.Text.StringBuilder(value.Length);
        int start = 0;
        foreach (Match match in Protected.Matches(value))
        {
            result.Append(transform(value.Substring(start, match.Index - start)));
            result.Append(match.Value); start = match.Index + match.Length;
        }
        result.Append(transform(value.Substring(start))); return result.ToString();
    }

    internal static string WithoutProtected(string value) => Protected.Replace(value, " ");

    public string Translate(string value)
    {
        var language = Strings.Current.Language;
        lock (_cacheGate) if (_cache.TryGetValue((language,value),out var cached)) return cached;
        bool persian = language == AppLanguage.Persian;
        var words = persian ? _persian : _english;
        var pattern = persian ? _toPersian : _toEnglish;
        var result = new System.Text.StringBuilder(value.Length);
        int start = 0;
        bool hasHandle = false;
        foreach (Match match in Protected.Matches(value))
        {
            result.Append(TranslatePart(value.Substring(start, match.Index - start)));
            result.Append(match.Value);
            hasHandle |= match.Value.StartsWith("@", StringComparison.Ordinal);
            start = match.Index + match.Length;
        }
        result.Append(TranslatePart(value.Substring(start)));
        string hint = Strings.Get("Label.HandleHint");
        if (hasHandle && !value.Contains(hint,StringComparison.Ordinal)) result.Append(' ').Append(hint);
        string translated = result.ToString();
        if (value.Length <= 2048)
            lock (_cacheGate)
            {
                if (_cache.Count >= 1024) _cache.Clear();
                _cache[(language,value)] = translated;
            }
        return translated;

        string TranslatePart(string part) => pattern.Replace(part.Replace('ي','ی').Replace('ك','ک'), m => words[Normalise(m.Value)]);
    }

    internal static string Normalise(string value) => Regex.Replace(value.Replace('ي', 'ی').Replace('ك', 'ک'), @"[\s_\-\u200c]+", " ").Trim();

    private static Regex Pattern(IEnumerable<string> keys) => new(@"(?<![\p{L}])(?:" + string.Join("|", keys.OrderByDescending(s => s.Length).Select(s => Regex.Escape(s).Replace(@"\ ", @"[\s_\-\u200c]+"))) + @")(?![\p{L}])", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
