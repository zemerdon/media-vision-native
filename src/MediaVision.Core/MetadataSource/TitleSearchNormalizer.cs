using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaVision.Core.MetadataSource
{
    // Shared Series/Movies IMDb title lookup input normalization. Not a
    // release parser, automatic identity matcher or title-specific exemption.
    public static class TitleSearchNormalizer
    {
        public static string NormalizeQuery(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return string.Empty;
            }

            var decomposed = title.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(decomposed.Length);
            foreach (var c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            // Convert punctuation consistently. Apostrophes in contractions
            // are removed rather than inserted as separators (King's =>
            // Kings); all other punctuation becomes token boundaries.
            var conjunctions = builder.ToString().Replace("&", " and ");
            var apostrophes = Regex.Replace(
                conjunctions, @"['’‘](?=\p{L})", "", RegexOptions.CultureInvariant);
            var separators = Regex.Replace(
                apostrophes, @"[\p{P}\p{S}]+", " ", RegexOptions.CultureInvariant);
            return Regex.Replace(separators, @"\s+", " ").Trim();
        }
    }
}
