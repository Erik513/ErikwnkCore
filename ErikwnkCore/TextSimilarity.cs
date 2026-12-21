using System.Globalization;
using System.Text;

namespace ErikwnkCore
{
    /// <summary>Comparing texts that mean the same but are not written the same: accents, case, punctuation, small typing differences.</summary>
    public static class TextSimilarity
    {
        /// <summary>
        /// The text without accents ("é" becomes "e"), also the letters that are no accented ones: æ→ae, œ→oe, ø→o, ß→ss, đ→d, ł→l, þ→th. Case stays.
        /// </summary>
        public static string FoldDiacritics(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            var folded = new StringBuilder(text!.Length);

            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;

                switch (c)
                {
                    case 'æ': folded.Append("ae"); break;
                    case 'Æ': folded.Append("AE"); break;
                    case 'œ': folded.Append("oe"); break;
                    case 'Œ': folded.Append("OE"); break;
                    case 'ø': folded.Append('o'); break;
                    case 'Ø': folded.Append('O'); break;
                    case 'ß': folded.Append("ss"); break;
                    case 'đ': folded.Append('d'); break;
                    case 'Đ': folded.Append('D'); break;
                    case 'ł': folded.Append('l'); break;
                    case 'Ł': folded.Append('L'); break;
                    case 'þ': folded.Append("th"); break;
                    case 'Þ': folded.Append("Th"); break;
                    default: folded.Append(c); break;
                }
            }

            return folded.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>
        /// A text to compare with another one: without accents, in lower case, only letters and digits (one space between the words is gone too). A text
        /// that has no letter or digit at all (a title of signs) is kept as it is, lower case, so that it is still told from another one.
        /// </summary>
        public static string Normalize(string? text)
        {
            string folded = FoldDiacritics(text).ToLowerInvariant();
            var kept = new StringBuilder(folded.Length);

            foreach (char c in folded)
            {
                if (char.IsLetterOrDigit(c))
                    kept.Append(c);
            }

            return kept.Length > 0 ? kept.ToString() : folded.Trim();
        }

        /// <summary>The number of single-letter changes (insert, delete, replace) that make one text the other (the Levenshtein distance).</summary>
        public static int LevenshteinDistance(string? first, string? second)
        {
            string a = first ?? "";
            string b = second ?? "";

            if (a.Length == 0)
                return b.Length;

            if (b.Length == 0)
                return a.Length;

            int[] previous = new int[b.Length + 1];
            int[] current = new int[b.Length + 1];

            for (int j = 0; j <= b.Length; j++)
                previous[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                current[0] = i;

                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
                }

                int[] swap = previous;
                previous = current;
                current = swap;
            }

            return previous[b.Length];
        }

        /// <summary>How alike two texts are, from 0 (nothing) to 1 (the same): one minus the distance by the length of the longer one. Two empty texts are the same.</summary>
        /// <param name="normalize">Whether the texts are put through <see cref="Normalize"/> first (the default).</param>
        public static double SimilarityRatio(string? first, string? second, bool normalize = true)
        {
            string a = normalize ? Normalize(first) : first ?? "";
            string b = normalize ? Normalize(second) : second ?? "";
            int longest = Math.Max(a.Length, b.Length);

            return longest == 0 ? 1.0 : 1.0 - (double)LevenshteinDistance(a, b) / longest;
        }
    }
}
