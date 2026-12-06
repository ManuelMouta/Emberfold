using System.Text.Json;

namespace Banished2.Sim.Data;

/// <summary>
/// A language file of the interface (task 11.0): one flat JSON object of
/// key to text, with comments allowed. The simulation never shows text; this
/// lives here so the game and the tests read the files the same way.
/// </summary>
public static class LocaleFile
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static Dictionary<string, string> Parse(string text)
    {
        using JsonDocument document = JsonDocument.Parse(text, Options);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            texts[property.Name] = property.Value.GetString() ?? string.Empty;
        }

        return texts;
    }

    /// <summary>The placeholders a text uses ({0}, {1:N0}...), as their indices, in order.</summary>
    public static IEnumerable<int> Placeholders(string text)
    {
        for (int i = 0; i < text.Length - 1; i++)
        {
            if (text[i] == '{' && text[i + 1] == '{')
            {
                i++;
                continue;
            }

            if (text[i] == '{' && char.IsAsciiDigit(text[i + 1]))
            {
                int end = i + 1;
                while (end < text.Length && char.IsAsciiDigit(text[end]))
                {
                    end++;
                }

                yield return int.Parse(text.AsSpan(i + 1, end - i - 1), System.Globalization.CultureInfo.InvariantCulture);
                i = end;
            }
        }
    }
}
