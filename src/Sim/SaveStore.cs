using Emberfold.Sim.Data;

namespace Emberfold.Sim;

/// <summary>A save file on disk with its summary.</summary>
public sealed record SaveEntry(string Name, string Path, DateTime LastWriteUtc, SaveSummary? Summary, string? Error);

/// <summary>
/// The folder of save files. Writes are atomic: the file is written under a
/// temporary name and then renamed, so a crash or power cut while saving
/// never destroys the previous save.
/// </summary>
public sealed class SaveStore
{
    public const string Extension = ".b2save";
    public const string AutosaveName = "autosave";

    public SaveStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
    }

    public string Directory { get; }

    /// <summary>
    /// The file of a save. A file that already has exactly this name wins: it may
    /// have been renamed by hand, or written before names had to suit Windows.
    /// </summary>
    public string PathFor(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (System.IO.Path.GetFileName(name) == name)
        {
            string asIs = System.IO.Path.Combine(Directory, name + Extension);
            if (File.Exists(asIs))
            {
                return asIs;
            }
        }

        return System.IO.Path.Combine(Directory, Sanitize(name) + Extension);
    }

    /// <summary>Writes a snapshot to disk. Safe to call from a background thread.</summary>
    public void Write(SaveGame.Snapshot snapshot, string name)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        System.IO.Directory.CreateDirectory(Directory);

        string finalPath = PathFor(name);
        string temporaryPath = finalPath + ".tmp";
        using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
        {
            snapshot.WriteTo(stream);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporaryPath, finalPath, overwrite: true);
    }

    public Simulation Load(string name, GameData data)
    {
        using var stream = new FileStream(PathFor(name), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        return SaveGame.Load(stream, data);
    }

    public bool Exists(string name) => File.Exists(PathFor(name));

    public void Delete(string name) => File.Delete(PathFor(name));

    /// <summary>
    /// The save name for a game: the village's name, or with a number after it
    /// when that file is the autosave or holds another game. Two games are told
    /// apart by the name, the map seed, the climate and the difficulty, all in the
    /// header, so "Vila" and "vila", "a/b" and "a_b", or two villages of the same
    /// name on different maps never write over each other.
    /// </summary>
    public string NameFor(NewGameParams game)
    {
        ArgumentNullException.ThrowIfNull(game);
        string wanted = Sanitize(game.VillageName);
        string before = NameBeforeWindowsRules(game.VillageName);
        string? free = null;

        // The game's own file may have a number even after the plain name was freed.
        for (int number = 1; number <= 20 || free is null; number++)
        {
            string name = number == 1 ? wanted : $"{wanted}-{number}";
            if (string.Equals(name, AutosaveName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // A game saved before names had to suit Windows keeps its file.
            string old = number == 1 ? before : $"{before}-{number}";
            string? oldPath = ExistingFile(old);
            if (old != name && oldPath is not null && Holds(oldPath, game))
            {
                return System.IO.Path.GetFileNameWithoutExtension(oldPath);
            }

            string? existing = ExistingFile(name);
            if (existing is null)
            {
                free ??= name;
            }
            else if (Holds(existing, game))
            {
                return System.IO.Path.GetFileNameWithoutExtension(existing);
            }
        }

        return free;
    }

    /// <summary>
    /// The file that a name refers to, comparing names without regard to case:
    /// whether "Vila" and "vila" are the same file depends on the computer
    /// (Windows and a default Mac say yes, Linux says no), but a save copied
    /// between computers must never collide with another game's file.
    /// </summary>
    private string? ExistingFile(string name)
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return null;
        }

        foreach (string path in System.IO.Directory.EnumerateFiles(Directory, "*" + Extension))
        {
            if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }

        return null;
    }

    private bool Holds(string path, NewGameParams game)
    {
        try
        {
            using var stream = File.OpenRead(path);
            SaveSummary summary = SaveGame.ReadSummary(stream);
            return summary.VillageName == game.VillageName && summary.Seed == game.Map.Seed
                && summary.ClimateId == game.ClimateId && summary.DifficultyId == game.DifficultyId;
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            return false; // damaged or unreadable: leave it as it is
        }
    }

    /// <summary>All saves, most recent first. Damaged files are listed with an error instead of failing.</summary>
    public IReadOnlyList<SaveEntry> List()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        var entries = new List<SaveEntry>();
        foreach (string path in System.IO.Directory.EnumerateFiles(Directory, "*" + Extension))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            DateTime lastWrite = File.GetLastWriteTimeUtc(path);
            try
            {
                using var stream = File.OpenRead(path);
                entries.Add(new SaveEntry(name, path, lastWrite, SaveGame.ReadSummary(stream), null));
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                entries.Add(new SaveEntry(name, path, lastWrite, null, e.Message));
            }
        }

        entries.Sort((a, b) => b.LastWriteUtc.CompareTo(a.LastWriteUtc));
        return entries;
    }

    /// <summary>
    /// Turns a village name into a safe file name. The rules are Windows's, the
    /// strictest, on every system, so a save can be copied from one to another.
    /// </summary>
    public static string Sanitize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var chars = name.Trim().Select(c => c < ' ' || "<>:\"/\\|?*.".Contains(c) ? '_' : c).ToArray();
        string result = new(chars);
        if (result.Length == 0)
        {
            return "jogo";
        }

        return IsDeviceName(result) ? result + "_" : result;
    }

    /// <summary>The file name of version 1.0.0, which only replaced what this system refuses.</summary>
    private static string NameBeforeWindowsRules(string name)
    {
        char[] invalid = System.IO.Path.GetInvalidFileNameChars();
        string result = new(name.Trim().Select(c => invalid.Contains(c) || c == '.' ? '_' : c).ToArray());
        return result.Length == 0 ? "jogo" : result;
    }

    /// <summary>CON, NUL, COM1 and the like are devices to Windows, even with an extension.</summary>
    private static bool IsDeviceName(string name)
    {
        string upper = name.ToUpperInvariant();
        return upper is "CON" or "PRN" or "AUX" or "NUL"
            || (upper.Length == 4 && char.IsAsciiDigit(upper[3])
                && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)));
    }
}
