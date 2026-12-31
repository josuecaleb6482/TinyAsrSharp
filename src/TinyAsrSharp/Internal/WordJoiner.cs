using System.Text;

namespace TinyAsrSharp.Internal;

internal static class WordJoiner
{
    /// <summary>Writes words as text: a space before each one unless it is joined to the previous.</summary>
    public static string Join(IEnumerable<TranscribedWord> words)
    {
        var text = new StringBuilder();
        foreach (var word in words)
        {
            if (text.Length > 0 && !word.IsJoinedToPrevious)
            {
                text.Append(' ');
            }

            text.Append(word.Text);
        }

        return text.ToString();
    }
}
