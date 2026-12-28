namespace RimTalk.UI;

/// <summary>Finds line breaks in text that mixes CJK characters, which wrap anywhere, with spaced words.</summary>
internal static class BubbleLineBreaker
{
    // Curly quotes, ellipsis, dash and fullwidth forms are escaped because some look identical to ASCII in editors.
    private const string ClosingPunctuation =
        ".,!?:;)]}%\"'" +
        "\u2019\u201D\u2026\u2014" +
        "\u3001\u3002\u3009\u300B\u300D\u300F\u3011\u3015" +
        "\uFF01\uFF05\uFF09\uFF0C\uFF0E\uFF1A\uFF1B\uFF1F\uFF3D\uFF5D\uFF5E";

    private const string OpeningPunctuation =
        "([{\"'" +
        "\u2018\u201C" +
        "\u3008\u300A\u300C\u300E\u3010\u3014" +
        "\uFF08\uFF3B\uFF5B";

    /// <summary>
    /// Returns the index in <paramref name="current"/> where the next line should start when
    /// <paramref name="next"/> overflows, or -1 if no CJK break exists after the last space.
    /// </summary>
    public static int FindCjkBreak(string current, char next)
    {
        // Hangul text separates words with spaces, so it keeps the regular wrapping.
        if (IsHangul(next)) return -1;

        char after = next;
        for (int i = current.Length; i > 0; i--)
        {
            char before = current[i - 1];
            if (before == ' ' || IsHangul(before)) return -1;

            if ((IsCjk(before) || IsCjk(after)) && !IsClosingPunctuation(after) && !IsOpeningPunctuation(before))
                return i;

            after = before;
        }

        return -1;
    }

    public static bool IsClosingPunctuation(char c) => ClosingPunctuation.IndexOf(c) >= 0;

    private static bool IsOpeningPunctuation(char c) => OpeningPunctuation.IndexOf(c) >= 0;

    private static bool IsCjk(char c) =>
        !IsHangul(c) &&
        (c is >= '\u2E80' and <= '\uA4CF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFFEF');

    private static bool IsHangul(char c) =>
        c is >= '\uAC00' and <= '\uD7FF' or >= '\u1100' and <= '\u11FF' or >= '\u3130' and <= '\u318F';
}
