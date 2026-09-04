using System;
using System.Globalization;

namespace ErikwnkCore
{
    /// <summary>
    /// Formats dates according to the currently selected
    /// <see cref="AppLocalization"/>.Language - German's day.month.year
    /// with dots vs. English's year-month-day with dashes (ISO-like,
    /// unambiguous). Unlike <c>AppCurrencyFormatter</c> in ErikwnkWFUI
    /// (deliberately independent of language, since currency and language
    /// really are separate choices), this follows Language directly -
    /// there's no separate "AppDateStyle" to also keep in sync, since date
    /// convention genuinely is a function of language here. Reads
    /// AppLocalization.Language live on every call, so it doesn't need its
    /// own change event the way Language/Currency do.
    /// </summary>
    public static class AppDateFormatter
    {
        /// <summary>
        /// Formats <paramref name="date"/> in the current language's own
        /// convention - "31.12.2025" for German, "2025-12-31" for English.
        /// Pass <paramref name="includeTime"/> to also append "HH:mm".
        /// </summary>
        public static string Format(DateTime date, bool includeTime = false)
        {
            if (AppLocalization.Language == AppLanguage.German)
                return date.ToString(includeTime ? "dd.MM.yyyy HH:mm" : "dd.MM.yyyy", CultureInfo.InvariantCulture);

            return date.ToString(includeTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
