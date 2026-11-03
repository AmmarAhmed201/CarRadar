using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CarRadar.Normalization;

/// <summary>Text helpers for Egyptian Arabic and English listing text.</summary>
public static partial class ArabicText
{
    /// <summary>
    /// Replaces Arabic-Indic (٠-٩) and Persian (۰-۹) digits with 0-9, the Arabic decimal separator (٫) with '.'
    /// and the Arabic thousands separator (٬) with ','. Everything else is left as is.
    /// </summary>
    public static string ToLatinDigits(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(c switch
            {
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                '٫' => '.',
                '٬' => ',',
                _ => c
            });
        }

        return sb.ToString();
    }

    /// <summary>
    /// Light normalization that keeps punctuation (for number parsing): Latin digits, lower case,
    /// no diacritics or tatweel, one alef form, non-breaking spaces as spaces.
    /// </summary>
    public static string Prepare(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in ToLatinDigits(text))
        {
            if (IsDiacritic(c) || c == 'ـ')
            {
                continue;
            }

            sb.Append(c switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                ' ' or ' ' or ' ' => ' ',
                _ => char.ToLowerInvariant(c)
            });
        }

        return sb.ToString();
    }

    /// <summary>
    /// Aggressive normalization for matching names and aliases: <see cref="Prepare"/>, then ة→ه, ى→ي, ئ→ي, ؤ→و,
    /// "6th"→"6", every other non letter/digit becomes a space, spaces collapsed.
    /// "مدينة 6 أكتوبر", "مدينه ٦ اكتوبر" and "6th of October" fold to comparable forms.
    /// </summary>
    public static string Fold(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(text.Length);
        foreach (var c in Prepare(text))
        {
            var mapped = c switch
            {
                'ة' => 'ه',
                'ى' or 'ئ' => 'ي',
                'ؤ' => 'و',
                _ => c
            };
            sb.Append(char.IsLetterOrDigit(mapped) ? mapped : ' ');
        }

        var folded = OrdinalSuffix().Replace(sb.ToString(), "$1");
        return MultiSpace().Replace(folded, " ").Trim();
    }

    private static bool IsDiacritic(char c) =>
        c is >= 'ً' and <= 'ٟ' or 'ٰ' ||
        CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark;

    [GeneratedRegex(@"\b(\d+)(st|nd|rd|th)\b")]
    private static partial Regex OrdinalSuffix();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpace();
}
