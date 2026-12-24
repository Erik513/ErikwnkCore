using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ErikwnkCore
{
    /// <summary>The languages the programs have texts for.</summary>
    public enum AppLanguage
    {
        /// <summary>English.</summary>
        English,
        /// <summary>German.</summary>
        German
    }

    /// <summary>
    /// General-purpose text localization for a consumer app's own strings -
    /// separate from ErikwnkWFUI's internal UIStrings, which only covers that
    /// library's own built-in dialogs (title bar tooltips, update prompt).
    /// Lives here rather than in ErikwnkWFUI because it's plain dictionary
    /// lookups with no WinForms dependency at all - usable from a CLI or web
    /// project just as well as a WinForms one. A WinForms app that also uses
    /// ErikwnkWFUI and wants both switched together should use
    /// <c>UIStyles.SetLanguage</c> instead of setting this and
    /// <c>UIStyles.Language</c> separately.
    ///
    /// An app registers one dictionary per language once at startup, then
    /// looks strings up by key. Switching Language raises LanguageChanged so
    /// already-built UI can refresh itself.
    /// </summary>
    public static class AppLocalization
    {
        private static readonly Dictionary<AppLanguage, Dictionary<string, string>> Tables =
            new Dictionary<AppLanguage, Dictionary<string, string>>();

        private static AppLanguage _language = AppLanguage.English;

        /// <summary>The language of the texts; English at the start.</summary>
        public static AppLanguage Language
        {
            get { return _language; }
            set
            {
                if (_language == value)
                    return;

                _language = value;
                LanguageChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Raised when Language changes. UI built before the change has to
        /// re-fetch its strings and re-apply them itself - this event only
        /// signals that it should, it doesn't do that automatically.
        /// </summary>
        public static event EventHandler? LanguageChanged;

        /// <summary>
        /// Adds (or overwrites) the translations for one language. Call once
        /// per language at startup, before building any UI that uses Get.
        /// </summary>
        public static void Register(AppLanguage language, IDictionary<string, string>? translations)
        {
            if (translations == null)
                return;

            Dictionary<string, string>? table;
            if (!Tables.TryGetValue(language, out table))
            {
                table = new Dictionary<string, string>();
                Tables[language] = table;
            }

            foreach (KeyValuePair<string, string> pair in translations)
                table[pair.Key] = pair.Value;
        }

        // The numbers of the placeholders of a text ({0}, {1:N2}), each once, in order: "0,1".
        private static readonly Regex PlaceholderPattern = new Regex(@"\{(\d+)[^}]*\}", RegexOptions.Compiled);

        /// <summary>
        /// What is wrong with the registered translations, one text per problem (empty when all is well): a key that has no text in one of the
        /// registered languages, an empty text, and texts of one key with different placeholders ({0}, {1}). A program calls it once in a test and
        /// asserts that the list is empty.
        /// </summary>
        /// <param name="expectedKeys">
        /// The keys the program has (the constants of its key class, for example): each one must have a text in every language, and a text
        /// whose key is not among them is reported too. None checks the languages against each other only.
        /// </param>
        public static IReadOnlyList<string> FindProblems(IEnumerable<string>? expectedKeys = null)
        {
            var problems = new List<string>();

            // A check before the program has registered its texts would find everything in order.
            if (Tables.Count == 0)
            {
                problems.Add("No translations are registered.");

                return problems;
            }

            AppLanguage[] languages = Tables.Keys.OrderBy(language => language).ToArray();
            var allKeys = new HashSet<string>(Tables.Values.SelectMany(table => table.Keys), StringComparer.Ordinal);
            HashSet<string>? expected = expectedKeys == null ? null : new HashSet<string>(expectedKeys, StringComparer.Ordinal);

            if (expected != null)
                allKeys.UnionWith(expected);

            foreach (string key in allKeys.OrderBy(key => key, StringComparer.Ordinal))
            {
                if (expected != null && !expected.Contains(key))
                    problems.Add("Text without a key of the program: " + key);

                var placeholders = new Dictionary<AppLanguage, string>();

                foreach (AppLanguage language in languages)
                {
                    if (!Tables[language].TryGetValue(key, out string? text))
                    {
                        problems.Add("No " + language + " text: " + key);
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(text))
                    {
                        problems.Add("Empty " + language + " text: " + key);
                        continue;
                    }

                    placeholders[language] = string.Join(",", PlaceholderPattern.Matches(text)
                        .Cast<Match>().Select(match => int.Parse(match.Groups[1].Value)).Distinct().OrderBy(number => number));
                }

                if (placeholders.Values.Distinct().Count() > 1)
                    problems.Add("The placeholders differ (" + string.Join("; ", placeholders.Select(pair => pair.Key + ": {" + pair.Value + "}")) + "): " + key);
            }

            return problems;
        }

        // For the tests: no translations at all.
        internal static void Clear()
        {
            Tables.Clear();
        }

        /// <summary>
        /// Looks up a string in the current language. Falls back to
        /// English, then to the key itself, so a missing translation never
        /// crashes - it just shows the raw key, which is easy to notice.
        /// </summary>
        public static string Get(string? key)
        {
            if (key == null)
                return "";

            string? value;

            Dictionary<string, string>? table;
            if (Tables.TryGetValue(_language, out table) && table.TryGetValue(key, out value))
                return value;

            if (_language != AppLanguage.English &&
                Tables.TryGetValue(AppLanguage.English, out table) &&
                table.TryGetValue(key, out value))
            {
                return value;
            }

            return key;
        }

        /// <summary>
        /// Same as Get, but runs the result through string.Format with the
        /// given arguments - for strings with placeholders like "{0}".
        /// </summary>
        public static string Get(string key, params object[] args)
        {
            return string.Format(Get(key), args);
        }
    }
}
