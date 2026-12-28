using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace KinetikNotes.Core
{
    /// <summary>
    /// Lightweight UI text catalog. Two JSON files are embedded in the executable (no extra files or
    /// runtime dependencies), English is the fallback for any missing translation, and switching the
    /// language raises Changed so open windows can update in place.
    /// </summary>
    public static class Loc
    {
        public const string SystemDefault = "system";
        public const string English = "en-US";
        public const string ChineseSimplified = "zh-CN";

        public static readonly string[] Languages = { English, ChineseSimplified };
        public static readonly string[] Preferences = { SystemDefault, ChineseSimplified, English };

        static readonly Dictionary<string, Dictionary<string, string>> catalogs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        /// <summary>The saved preference: "system", "zh-CN" or "en-US".</summary>
        public static string Preference { get; private set; } = SystemDefault;
        /// <summary>The language in use after resolving the preference: "en-US" or "zh-CN".</summary>
        public static string CurrentLanguage { get; private set; } = English;
        public static CultureInfo Culture => CultureInfo.GetCultureInfo(CurrentLanguage);

        /// <summary>Raised after the language actually changes. Handlers run on the thread that called Apply (the UI thread in the app).</summary>
        public static event Action? Changed;

        public static string NormalizePreference(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return SystemDefault;
            var v = value.Trim();
            if (v.Equals(SystemDefault, StringComparison.OrdinalIgnoreCase)) return SystemDefault;
            if (v.Equals(ChineseSimplified, StringComparison.OrdinalIgnoreCase) || v.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) || v.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)) return ChineseSimplified;
            if (v.Equals(English, StringComparison.OrdinalIgnoreCase) || v.Equals("en", StringComparison.OrdinalIgnoreCase)) return English;
            return SystemDefault;
        }

        public static string ResolveLanguage(string? preference) => ResolveLanguage(preference, CultureInfo.InstalledUICulture);

        /// <summary>Resolves a preference against the given Windows display language. Unsupported languages fall back to English.</summary>
        public static string ResolveLanguage(string? preference, CultureInfo? systemCulture)
        {
            var pref = NormalizePreference(preference);
            if (pref == ChineseSimplified) return ChineseSimplified;
            if (pref == English) return English;
            return IsSimplifiedChinese(systemCulture) ? ChineseSimplified : English;
        }

        /// <summary>True for Simplified Chinese Windows display languages (zh-CN, zh-SG, zh-Hans…), false for Traditional Chinese and all others.</summary>
        public static bool IsSimplifiedChinese(CultureInfo? culture)
        {
            if (culture == null) return false;
            var name = culture.Name ?? "";
            if (name.Length == 0 || !name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return false;
            if (name.IndexOf("Hant", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) || name.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) || name.Equals("zh-MO", StringComparison.OrdinalIgnoreCase) || name.Equals("zh-CHT", StringComparison.OrdinalIgnoreCase)) return false;
            // zh, zh-CN, zh-SG, zh-CHS and zh-Hans* are Simplified Chinese.
            return true;
        }

        /// <summary>Applies a saved preference, resolves it, and updates both UI and formatting cultures. Raises Changed when the result differs.</summary>
        public static void Apply(string? preference, CultureInfo? systemCulture = null)
        {
            var pref = NormalizePreference(preference);
            var lang = ResolveLanguage(pref, systemCulture ?? CultureInfo.InstalledUICulture);
            bool changed = pref != Preference || lang != CurrentLanguage;
            Preference = pref;
            CurrentLanguage = lang;
            var culture = CultureInfo.GetCultureInfo(lang);
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            if (changed) Changed?.Invoke();
        }

        public static string T(string key) => Lookup(key, CurrentLanguage);

        public static string T(string key, params object[] args) => string.Format(Culture, Lookup(key, CurrentLanguage), args);

        /// <summary>Looks up a key, falling back to the given text instead of returning the key itself for open-ended values such as colour names.</summary>
        public static string TOr(string key, string fallback)
        {
            var text = LookupOrNull(key, CurrentLanguage) ?? LookupOrNull(key, English);
            return text ?? fallback;
        }

        /// <summary>Formats a date or time using a named, locale-specific pattern from the catalog (for example "shortDate" or "dayTime").</summary>
        public static string FormatDate(string kind, DateTime value)
        {
            var key = "Format." + kind;
            var pattern = LookupOrNull(key, CurrentLanguage) ?? LookupOrNull(key, English);
            if (pattern == null)
            {
                // Defensive fallback for a missing Format.* entry in both catalogs.
                pattern = kind switch
                {
                    "weekday" => "ddd",
                    "shortDate" => "d MMM",
                    "weekdayDate" => "ddd d MMM",
                    "fullDate" => "ddd d MMM yyyy",
                    "dayTime" => "ddd HH:mm",
                    "shortDateTime" => "d MMM HH:mm",
                    _ => "d MMM",
                };
            }
            return value.ToString(pattern, Culture);
        }

        static string Lookup(string key, string language)
        {
            EnsureCatalogs();
            return Fallback(key,
                catalogs.TryGetValue(language, out var preferred) ? preferred : null,
                catalogs.TryGetValue(English, out var english) ? english : null);
        }

        static string? LookupOrNull(string key, string language)
        {
            EnsureCatalogs();
            if (catalogs.TryGetValue(language, out var catalog) && catalog.TryGetValue(key, out var value) && value.Length > 0) return value;
            return null;
        }

        /// <summary>Missing keys fall through to English; if both catalogs lack the key, the key itself is returned so the gap is visible.</summary>
        internal static string Fallback(string key, IReadOnlyDictionary<string, string>? preferred, IReadOnlyDictionary<string, string>? english)
        {
            if (preferred != null && preferred.TryGetValue(key, out var value) && value.Length > 0) return value;
            if (english != null && english.TryGetValue(key, out var fallback) && fallback.Length > 0) return fallback;
            return key;
        }

        static void EnsureCatalogs()
        {
            if (loaded) return;
            lock (catalogs)
            {
                if (loaded) return;
                foreach (var language in Languages) catalogs[language] = LoadCatalog(language);
                loaded = true;
            }
        }

        static Dictionary<string, string> LoadCatalog(string language)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                using var stream = typeof(Loc).Assembly.GetManifestResourceStream("KinetikNotes.Locales." + language + ".json");
                if (stream == null) return result;
                using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
                foreach (var prop in doc.RootElement.EnumerateObject())
                    if (prop.Value.ValueKind == JsonValueKind.String) result[prop.Name] = prop.Value.GetString() ?? "";
            }
            catch (JsonException) { }
            catch (IOException) { }
            return result;
        }

        internal static IReadOnlyDictionary<string, string>? Catalog(string language)
        {
            EnsureCatalogs();
            return catalogs.TryGetValue(language, out var catalog) ? catalog : null;
        }

        /// <summary>Test hook: forgets loaded catalogs so they are read again from the embedded resources.</summary>
        internal static void ResetForTests()
        {
            lock (catalogs) { catalogs.Clear(); loaded = false; }
        }
    }
}
