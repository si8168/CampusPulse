using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CampusPulse.Helpers;

public static class ContentModeration
{
    public const string PostRejectedMessage =
        "This post contains language that is not allowed. Remove it and try again.";

    public const string CommentRejectedMessage =
        "This comment contains language that is not allowed. Remove it and try again.";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly IReadOnlyList<Regex> FilterPatterns = FilteredWords.Terms
        .Select(CreateFilterPattern)
        .ToArray();

    public static bool ContainsFilteredLanguage(params string?[] values)
    {
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
                continue;

            var normalizedValue = Normalize(value);
            foreach (var pattern in FilterPatterns)
            {
                try
                {
                    if (pattern.IsMatch(normalizedValue))
                        return true;
                }
                catch (RegexMatchTimeoutException)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Regex CreateFilterPattern(string term)
    {
        var normalizedTerm = new string(
            Normalize(term)
                .Where(character => character is >= 'a' and <= 'z')
                .ToArray());

        var characterPatterns = normalizedTerm.Select(character =>
            $"(?:{Regex.Escape(character.ToString())}+|\\?+)");
        var separatedWordPattern = string.Join(
            @"[^\p{L}\p{N}?]*",
            characterPatterns);

        return new Regex(
            $@"(?<![\p{{L}}\p{{N}}?]){separatedWordPattern}(?![\p{{L}}\p{{N}}?])",
            RegexOptions.CultureInvariant,
            MatchTimeout);
    }

    private static string Normalize(string value)
    {
        var decomposedValue = value.Normalize(NormalizationForm.FormD);
        var normalizedValue = new StringBuilder(decomposedValue.Length);

        foreach (var originalCharacter in decomposedValue)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(originalCharacter);
            if (category is UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark or
                UnicodeCategory.EnclosingMark or
                UnicodeCategory.Format)
            {
                continue;
            }

            var character = MapLookalike(char.ToLowerInvariant(originalCharacter));

            if (character is '*' or '#' or '?' or '@' or '%' or '$' or '!' or '&')
            {
                normalizedValue.Append('?');
            }
            else if (TryMapLeetspeak(character, out var mappedCharacter))
            {
                normalizedValue.Append(mappedCharacter);
            }
            else if (char.IsLetter(character))
            {
                normalizedValue.Append(character);
            }
            else
            {
                normalizedValue.Append(' ');
            }
        }

        return normalizedValue.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool TryMapLeetspeak(char character, out char mappedCharacter)
    {
        mappedCharacter = character switch
        {
            '0' => 'o',
            '1' or '|' => 'i',
            '2' => 'z',
            '3' => 'e',
            '4' => 'a',
            '5' => 's',
            '6' or '9' => 'g',
            '7' or '+' => 't',
            '8' => 'b',
            _ => '\0'
        };

        return mappedCharacter != '\0';
    }

    private static char MapLookalike(char character) => character switch
    {
        // Common Cyrillic look-alikes.
        '\u0430' => 'a',
        '\u0432' => 'b',
        '\u0435' => 'e',
        '\u0456' => 'i',
        '\u0458' => 'j',
        '\u043A' => 'k',
        '\u043C' => 'm',
        '\u043D' => 'h',
        '\u043E' => 'o',
        '\u0440' => 'p',
        '\u0441' => 'c',
        '\u0442' => 't',
        '\u0443' => 'y',
        '\u0445' => 'x',

        // Common Greek look-alikes.
        '\u03B1' => 'a',
        '\u03B2' => 'b',
        '\u03B5' => 'e',
        '\u03B9' => 'i',
        '\u03BA' => 'k',
        '\u03BF' => 'o',
        '\u03C1' => 'p',
        '\u03C4' => 't',
        '\u03C5' => 'y',
        '\u03C7' => 'x',
        _ => character
    };
}
