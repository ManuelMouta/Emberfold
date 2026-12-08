using System.Globalization;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game.UI;

/// <summary>The languages of the game (task 11.0). Values are stored in the settings file.</summary>
public enum Language
{
    Portuguese = 0,
    English = 1,
}

/// <summary>
/// The current language: its texts (from <c>res://locale/*.jsonc</c>) and its
/// way of writing numbers. Every text on screen comes through here, by key.
/// </summary>
public static class Lang
{
    private static Dictionary<string, string> _texts = [];
    private static readonly HashSet<string> Missing = [];

    public static Language Current { get; private set; } = Language.Portuguese;

    public static bool English => Current == Language.English;

    /// <summary>Numbers, decimals and thousands as the language writes them.</summary>
    public static CultureInfo Culture { get; private set; } = NumberCulture(Language.Portuguese);

    /// <summary>
    /// The separators are set here, not taken from the system: the project runs with
    /// invariant globalisation, where every named culture formats numbers the same way.
    /// </summary>
    private static CultureInfo NumberCulture(Language language)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = language == Language.English ? "." : ",";
        culture.NumberFormat.NumberGroupSeparator = language == Language.English ? "," : " ";
        return culture;
    }

    public static string FileName(Language language) => language == Language.English ? "en.jsonc" : "pt-PT.jsonc";

    /// <summary>The language of the computer: Portuguese for any pt locale, English otherwise.</summary>
    public static Language FromSystem() =>
        OS.GetLocale().StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? Language.Portuguese : Language.English;

    public static void Use(Language language)
    {
        string path = $"res://locale/{FileName(language)}";
        _texts = LocaleFile.Parse(Godot.FileAccess.GetFileAsString(path));
        Current = language;
        Culture = NumberCulture(language);
        Missing.Clear();
    }

    /// <summary>The text of a key (the key itself, once reported, when it is missing).</summary>
    public static string T(string key)
    {
        if (_texts.TryGetValue(key, out string? text))
        {
            return text;
        }

        if (Missing.Add(key))
        {
            GD.PushError($"Missing text '{key}' in {FileName(Current)}");
        }

        return key;
    }

    /// <summary>A text with its placeholders ({0}, {1}...) filled in the language's way.</summary>
    public static string F(string key, params object[] args) => string.Format(Culture, T(key), args);

    /// <summary>The name of something from the game data, in the current language.</summary>
    public static string Name(ResourceDef def) => English ? def.NameEn : def.Name;

    public static string Name(BuildingDef def) => English ? def.NameEn : def.Name;

    public static string Name(LimitDef def) => English ? def.NameEn : def.Name;

    public static string Name(DemandDef def) => English ? def.NameEn : def.Name;

    public static string Name(SkillNodeDef def) => English ? def.NameEn : def.Name;

    public static string Title(SkillNodeDef def) => English ? def.TitleEn : def.Title;

    public static string Name(SkillComboDef def) => English ? def.NameEn : def.Name;

    public static string Text(SkillComboDef def) => English ? def.TextEn : def.Text;

    public static string Skill(SkillNodeDef def) => English ? def.SkillEn : def.Skill;

    public static string Description(SkillNodeDef def) => English ? def.DescriptionEn : def.Description;

    public static string Name(ClimateDef def) => English ? def.NameEn : def.Name;

    public static string Name(MapSizeDef def) => English ? def.NameEn : def.Name;

    public static string Name(DifficultyDef def) => English ? def.NameEn : def.Name;

    public static string Description(DifficultyDef def) => English ? def.DescriptionEn : def.Description;

    public static string Name(DiseaseDef def) => English ? def.NameEn : def.Name;

    public static string Name(MerchantDef def) => English ? def.NameEn : def.Name;

    public static string Name(AchievementDef def) => English ? def.NameEn : def.Name;

    public static string Description(AchievementDef def) => English ? def.DescriptionEn : def.Description;
}
