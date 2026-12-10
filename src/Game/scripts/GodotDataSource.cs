using Emberfold.Sim.Data;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Reads the game data through Godot's virtual file system, so it works both
/// in the editor and inside an exported .app (where res:// is a packed file,
/// not a folder on disk).
/// </summary>
public sealed class GodotDataSource(string root = "res://data") : IDataSource
{
    public string ReadText(string fileName)
    {
        string path = $"{root}/{fileName}";
        if (!Godot.FileAccess.FileExists(path))
        {
            throw new FileNotFoundException($"Game data file not found: {path}", path);
        }

        return Godot.FileAccess.GetFileAsString(path);
    }
}
