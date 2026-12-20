using Emberfold.Game.Audio;
using Godot;

namespace Emberfold.Game;

/// <summary>Graphics quality presets (task 7.4).</summary>
/// <summary>How big the status icons over the map are drawn; in the order the options list them.</summary>
public enum IconSize
{
    Hidden,
    Small,
    Normal,
    Large,
}

public enum GraphicsQuality
{
    /// <summary>No contact shadows, two shadow cascades, 3D drawn at 75% resolution.</summary>
    Low = 0,

    /// <summary>No contact shadows; shadow cascades adapt to the zoom.</summary>
    Medium = 1,

    /// <summary>Everything: contact shadows close up and four cascades close up.</summary>
    High = 2,
}

/// <summary>
/// The player's settings: graphics, volumes and keys. Kept in
/// user://settings.cfg (not in the saves: they belong to the computer, not to a village).
/// </summary>
public sealed class GameSettings
{
    /// <summary>Where the settings live; automated runs point it at their own file (--settings=PATH).</summary>
    public static string FilePath { get; set; } = "user://settings.cfg";

    public static GameSettings Current { get; private set; } = new();

    public GraphicsQuality Quality { get; set; } = GraphicsQuality.High;

    public bool Fullscreen { get; set; }

    public bool VSync { get; set; } = true;

    /// <summary>Size of the status icons over the map, or none (task 24.5).</summary>
    public IconSize Icons { get; set; } = IconSize.Normal;

    /// <summary>How much a size scales the normal icon.</summary>
    public static float ScaleOf(IconSize size) => size switch { IconSize.Small => 0.7f, IconSize.Large => 1.45f, _ => 1f };

    /// <summary>Language of the game (task 11.0); the computer's when there is no settings file.</summary>
    public UI.Language Language { get; set; } = UI.Lang.FromSystem();

    /// <summary>Linear volume per <see cref="AudioBus"/>.</summary>
    public float[] Volumes { get; } = [0.8f, 0.7f, 0.8f, 0.6f];

    /// <summary>Physical key codes per action, for the actions the player rebound.</summary>
    public Dictionary<string, long[]> Keys { get; } = [];

    /// <summary>
    /// The achievements won in any game (task 14.3), by id. Kept here, in the player's profile, never in a save,
    /// so that a new village can show what was won before. Automated runs keep it in their own file.
    /// </summary>
    public HashSet<string> WonAchievements { get; } = [];

    /// <summary>
    /// The best legacy score (task 32.1) reached in a lost village, by difficulty and climate. In the player's
    /// profile, never in a save, like the achievements.
    /// </summary>
    public Dictionary<string, int> BestScores { get; } = [];

    public static string ScoreKey(string difficultyId, string climateId) => $"{difficultyId}.{climateId}";

    /// <summary>The best score for a level and climate (0: none yet).</summary>
    public int BestScore(string difficultyId, string climateId) => BestScores.GetValueOrDefault(ScoreKey(difficultyId, climateId));

    /// <summary>Keeps the score when it beats the best; true when it did.</summary>
    public bool RecordScore(string difficultyId, string climateId, int score)
    {
        string key = ScoreKey(difficultyId, climateId);
        if (score <= BestScores.GetValueOrDefault(key))
        {
            return false;
        }

        BestScores[key] = score;
        Save();
        return true;
    }

    /// <summary>Reads the settings file (missing or damaged: defaults) and applies it.</summary>
    public static void Load(Viewport viewport)
    {
        var settings = new GameSettings();
        var file = new ConfigFile();
        if (file.Load(FilePath) == Error.Ok)
        {
            settings.Quality = (GraphicsQuality)Math.Clamp((int)file.GetValue("graphics", "quality", (int)settings.Quality), 0, 2);
            settings.Fullscreen = (bool)file.GetValue("graphics", "fullscreen", settings.Fullscreen);
            settings.VSync = (bool)file.GetValue("graphics", "vsync", settings.VSync);
            settings.Icons = (IconSize)Math.Clamp((int)file.GetValue("general", "icons", (int)settings.Icons), 0, 3);
            settings.Language = (UI.Language)Math.Clamp((int)file.GetValue("general", "language", (int)settings.Language), 0, 1);
            for (int bus = 0; bus < settings.Volumes.Length; bus++)
            {
                settings.Volumes[bus] = Math.Clamp((float)file.GetValue("audio", ((AudioBus)bus).ToString(), settings.Volumes[bus]), 0f, 1f);
            }

            if (file.HasSection("achievements"))
            {
                foreach (string id in file.GetSectionKeys("achievements"))
                {
                    settings.WonAchievements.Add(id);
                }
            }

            if (file.HasSection("scores"))
            {
                foreach (string key in file.GetSectionKeys("scores"))
                {
                    settings.BestScores[key] = Math.Max(0, (int)file.GetValue("scores", key, 0));
                }
            }

            if (file.HasSection("keys"))
            {
                foreach (string action in file.GetSectionKeys("keys"))
                {
                    if (InputMap.HasAction(action))
                    {
                        settings.Keys[action] = (long[])file.GetValue("keys", action);
                    }
                }
            }
        }

        Current = settings;
        settings.Apply(viewport);
    }

    /// <summary>False in automated runs (benchmark, interface tour): they must not change the player's settings.</summary>
    public static bool Persist { get; set; } = true;

    public void Save()
    {
        if (!Persist)
        {
            return;
        }

        var file = new ConfigFile();
        file.SetValue("graphics", "quality", (int)Quality);
        file.SetValue("graphics", "fullscreen", Fullscreen);
        file.SetValue("graphics", "vsync", VSync);
        file.SetValue("general", "language", (int)Language);
        file.SetValue("general", "icons", (int)Icons);
        for (int bus = 0; bus < Volumes.Length; bus++)
        {
            file.SetValue("audio", ((AudioBus)bus).ToString(), Volumes[bus]);
        }

        foreach ((string action, long[] keys) in Keys)
        {
            file.SetValue("keys", action, keys);
        }

        foreach (string id in WonAchievements)
        {
            file.SetValue("achievements", id, true);
        }

        foreach ((string key, int score) in BestScores)
        {
            file.SetValue("scores", key, score);
        }

        file.Save(FilePath);
    }

    /// <summary>Remembers an achievement won in a game, and saves the profile the first time.</summary>
    public void RecordAchievement(string id)
    {
        if (WonAchievements.Add(id))
        {
            Save();
        }
    }

    public void Apply(Viewport viewport)
    {
        for (int bus = 0; bus < Volumes.Length; bus++)
        {
            GameAudio.SetVolume((AudioBus)bus, Volumes[bus]);
        }

        viewport.Scaling3DScale = Quality == GraphicsQuality.Low ? 0.75f : 1f;
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        DisplayServer.WindowMode wanted = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() is var mode && (mode == DisplayServer.WindowMode.Fullscreen || mode == DisplayServer.WindowMode.ExclusiveFullscreen) != Fullscreen)
        {
            DisplayServer.WindowSetMode(wanted);
        }

        foreach ((string action, long[] keys) in Keys)
        {
            InputMap.ActionEraseEvents(action);
            foreach (long key in keys)
            {
                InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = (Key)key });
            }
        }
    }

    /// <summary>Binds <paramref name="key"/> to <paramref name="action"/> alone, taking it away from any other action.</summary>
    public void Bind(string action, Key key)
    {
        foreach ((string other, _) in Texts())
        {
            if (other != action && Uses(other, key))
            {
                long[] left = KeysOf(other).Where(k => k != (long)key).ToArray();
                Keys[other] = left;
                InputMap.ActionEraseEvents(other);
                foreach (long k in left)
                {
                    InputMap.ActionAddEvent(other, new InputEventKey { PhysicalKeycode = (Key)k });
                }
            }
        }

        Keys[action] = [(long)key];
        InputMap.ActionEraseEvents(action);
        InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }

    /// <summary>Back to the default keys for every action.</summary>
    public void ResetKeys()
    {
        Keys.Clear();
        foreach ((string action, _) in Texts())
        {
            InputMap.ActionEraseEvents(action);
        }

        InputActions.RegisterDefaults();
    }

    private static (string Action, string Label)[] Texts() => UI.Texts.ActionLabels;

    private static bool Uses(string action, Key key) => KeysOf(action).Contains((long)key);

    private static long[] KeysOf(string action)
    {
        var keys = new List<long>();
        foreach (InputEvent e in InputMap.ActionGetEvents(action))
        {
            if (e is InputEventKey k)
            {
                keys.Add((long)(k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode));
            }
        }

        return [.. keys];
    }
}
