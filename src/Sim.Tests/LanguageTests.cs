using System.Text.RegularExpressions;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Tests;

/// <summary>Task 11.0: the game in pt-PT and EN, with no text written anywhere but the language files.</summary>
public partial class LanguageTests
{
    private static string GameDirectory() => Path.GetDirectoryName(DataLocator.FindDataDirectory())!;

    private static Dictionary<string, string> Read(string file) =>
        LocaleFile.Parse(File.ReadAllText(Path.Combine(GameDirectory(), "locale", file)));

    [Fact]
    public void BothLanguagesHaveTheSameTextsAndPlaceholders()
    {
        Dictionary<string, string> pt = Read("pt-PT.jsonc");
        Dictionary<string, string> en = Read("en.jsonc");
        Assert.Empty(pt.Keys.Except(en.Keys).Select(k => $"only in pt-PT: {k}"));
        Assert.Empty(en.Keys.Except(pt.Keys).Select(k => $"only in en: {k}"));
        foreach ((string key, string text) in pt)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), $"empty pt-PT text: {key}");
            Assert.False(string.IsNullOrWhiteSpace(en[key]), $"empty en text: {key}");
            Assert.True(
                LocaleFile.Placeholders(text).Distinct().Order().SequenceEqual(LocaleFile.Placeholders(en[key]).Distinct().Order()),
                $"placeholders differ: {key}");
        }
    }

    [Fact]
    public void EverythingFromTheDataHasAnEnglishName()
    {
        GameData data = TestWorld.Data;
        IEnumerable<(string Id, string Name)> names =
            data.Resources.Select(r => (r.Id, r.NameEn))
            .Concat(data.Buildings.Select(b => (b.Id, b.NameEn)))
            .Concat(data.Config.Disease.Diseases.Select(d => (d.Id, d.NameEn)))
            .Concat(data.Config.Achievements.Select(a => (a.Id, a.NameEn)))
            .Concat(data.Config.Achievements.Select(a => (a.Id, a.DescriptionEn)))
            .Concat(data.Difficulties.Select(d => (d.Id, d.NameEn)))
            .Concat(data.Difficulties.Select(d => (d.Id + " description", d.Description)))
            .Concat(data.Difficulties.Select(d => (d.Id + " description (English)", d.DescriptionEn)));
        Assert.Empty(names.Where(n => string.IsNullOrWhiteSpace(n.Name)).Select(n => n.Id));
    }

    [Fact]
    public void EveryCoatHasASingularNameInBothLanguages()
    {
        foreach (string file in (ReadOnlySpan<string>)["pt-PT.jsonc", "en.jsonc"])
        {
            Dictionary<string, string> texts = Read(file);
            foreach (ResourceDef coat in TestWorld.Data.Resources.Where(r => r.Category == ResourceCategory.Clothing))
            {
                Assert.True(texts.ContainsKey($"coat.one.{coat.Id}"), $"{file}: no coat.one.{coat.Id}");
            }
        }
    }

    /// <summary>
    /// No text for the player outside the language files: string literals of
    /// two or more words in the game's scripts, except developer messages
    /// (exceptions, logs, benchmark and tour output) and the language code itself.
    /// </summary>
    [Fact]
    public void NoTextIsWrittenInTheCode()
    {
        string scripts = Path.Combine(GameDirectory(), "scripts");
        // UiTour*.cs and MouseProbe.cs are the developer's interface tour (--ui-tour): their strings are their own checks and logs.
        string[] exempt = ["Texts.cs", "Texts.Panels.cs", "Lang.cs", "UiTour.cs", "UiTour.Mouse.cs", "MouseProbe.cs"];
        string[] developerLines = ["throw new", "GD.Print", "GD.PushError", "GD.PushWarning", "Expect(", "Exception(", "BENCH", "TOUR", "Console.", "// "];
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(scripts, "*.cs", SearchOption.AllDirectories))
        {
            if (exempt.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (developerLines.Any(line.Contains) || line.TrimStart().StartsWith("///", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match literal in Literal().Matches(line))
                {
                    string text = literal.Groups[1].Value;

                    // Resource paths (res://, user://), .NET format patterns and SVG markup drawn
                    // in code (attributes written name=\"value\", StatusIconAtlas) are not texts.
                    if (text.Contains("://", StringComparison.Ordinal)
                        || line.Contains("ToString(" + literal.Value, StringComparison.Ordinal)
                        || text.Contains("=\\\"", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    // What sits in {placeholders} is code, not words: only the text around it counts.
                    if (Words().IsMatch(Holes().Replace(text, string.Empty)))
                    {
                        found.Add($"{Path.GetFileName(file)}:{i + 1}: {literal.Value}");
                    }
                }
            }
        }

        Assert.True(found.Count == 0, $"{found.Count} texts written in the code:\n" + string.Join("\n", found.Take(40)));
    }

    [GeneratedRegex("\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex Literal();

    [GeneratedRegex("\\{[^{}]*\\}")]
    private static partial Regex Holes();

    /// <summary>Two words of letters (any language), or one with a Portuguese accent.</summary>
    [GeneratedRegex("\\p{L}{2,}[ ,.:;!?·]+\\p{L}{2,}|[ãõçáéíóúâêôà]", RegexOptions.IgnoreCase)]
    private static partial Regex Words();
}
