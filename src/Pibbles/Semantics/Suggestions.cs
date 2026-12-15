using Pibbles.Syntax;

namespace Pibbles.Semantics;

/// <summary>"Did you mean" suggestions: the closest name to a misspelled one, among the names it could have meant.</summary>
internal static class Suggestions
{
    /// <summary>The most letters a name or candidate can have and still take part in a suggestion.</summary>
    public const int MaxLetters = 256;

    /// <summary>
    /// Finds the candidate closest to <paramref name="name"/>, ignoring case, within <c>max(1, length / 3)</c> edits
    /// and always fewer edits than the name has letters, so a suggestion shares a letter with the name.
    /// Letters are counted, not UTF-16 code units, and full-width letters, digits and <c>＿</c> count as their ASCII forms,
    /// so <c>ｈａｐｐｙ</c>, which isn't read as an identifier in a tag's value, finds <c>happy</c>.
    /// An edit inserts, deletes or replaces a letter, or swaps two letters side by side. Ties go to the earliest candidate.
    /// A name longer than <see cref="MaxLetters"/> letters gets no suggestion and isn't offered as one, so the work stays bounded.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="candidates">The names it could have meant.</param>
    /// <returns>The closest candidate, or <see langword="null"/> if none is close enough.</returns>
    public static string? Closest(string name, IEnumerable<string> candidates)
    {
        int[] letters = Letters(name);
        if (letters.Length > MaxLetters)
            return null;

        int limit = Math.Min(Math.Max(1, letters.Length / 3), letters.Length - 1);
        return candidates
            .Select(candidate => (Candidate: candidate, Letters: Letters(candidate)))
            .Where(match => match.Letters.Length <= MaxLetters && Math.Abs(match.Letters.Length - letters.Length) <= limit)
            .Select(match => (match.Candidate, Distance: Distance(letters, match.Letters)))
            .Where(match => match.Distance <= limit)
            .OrderBy(match => match.Distance)
            .Select(match => match.Candidate)
            .FirstOrDefault();
    }

    private static int[] Letters(string text) =>
        [.. new string([.. text.Select(MarkerForms.Narrow)]).ToLowerInvariant().EnumerateRunes().Select(letter => letter.Value)];

    /// <summary>The optimal string alignment distance: Levenshtein distance, plus swaps of two letters side by side.</summary>
    private static int Distance(int[] a, int[] b)
    {
        int[,] distance = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
            distance[i, 0] = i;
        for (int j = 0; j <= b.Length; j++)
            distance[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                distance[i, j] = Math.Min(Math.Min(distance[i - 1, j] + 1, distance[i, j - 1] + 1), distance[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    distance[i, j] = Math.Min(distance[i, j], distance[i - 2, j - 2] + 1);
            }
        }

        return distance[a.Length, b.Length];
    }
}
