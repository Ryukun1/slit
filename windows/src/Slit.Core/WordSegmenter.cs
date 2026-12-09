namespace Slit.Core;

/// <summary>
/// Splits a line of text into "reveal words" for the word-by-word slit.
///
/// A reveal word is a whitespace-delimited token, except that standalone
/// punctuation is attached to the word before it. So recognised text like
/// <c>"world ."</c> reveals as one word rather than giving the full stop its
/// own click.
/// </summary>
public static class WordSegmenter
{
    private const string AttachablePunctuation = ".,;:!?…)»”’\"'-—–";

    /// <param name="Text">The word, including any punctuation attached to it.</param>
    /// <param name="Start">Index of its first character in the source line.</param>
    /// <param name="End">Index just past its last character.</param>
    public readonly record struct Word(string Text, int Start, int End);

    public static IReadOnlyList<Word> Words(string line)
    {
        var result = new List<Word>();
        var index = 0;

        while (index < line.Length)
        {
            while (index < line.Length && char.IsWhiteSpace(line[index])) index++;
            if (index >= line.Length) break;

            var start = index;
            while (index < line.Length && !char.IsWhiteSpace(line[index])) index++;
            var token = line[start..index];

            if (IsPunctuationOnly(token) && result.Count > 0)
            {
                var previous = result[^1];
                result[^1] = new Word(line[previous.Start..index], previous.Start, index);
            }
            else
            {
                result.Add(new Word(token, start, index));
            }
        }

        return result;
    }

    /// <summary>Number of reveal words on the line (at least 1).</summary>
    public static int Count(string line) => Math.Max(1, Words(line).Count);

    /// <summary>True if every character of the token attaches to the word before it.</summary>
    public static bool IsPunctuationOnly(string token) =>
        token.Length > 0 && token.All(character => AttachablePunctuation.Contains(character));
}
