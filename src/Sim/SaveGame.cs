using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim;

/// <summary>
/// Reads and writes save files. The format is versioned binary: a small plain
/// header, a compressed body with every piece of state, and a trailing state
/// hash that is checked on load to detect corruption.
/// </summary>
/// <remarks>
/// The full map is stored (not just the seed) so that old saves keep working
/// when the map generator changes. Bump <see cref="Version"/> on any format
/// change and add a migration path here.
/// </remarks>
public static class SaveGame
{
    public const int Version = 1;

    private const uint Magic = 0x56533242; // "B2SV"

    public static void Save(Simulation simulation, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(stream);

        using (var header = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            header.Write(Magic);
            header.Write(Version);
            header.Write(simulation.ComputeStateHash());
        }

        using var zlib = new ZLibStream(stream, CompressionLevel.Fastest, leaveOpen: true);
        using var writer = new BinaryWriter(zlib, Encoding.UTF8, leaveOpen: true);

        NewGameParams parameters = simulation.Params;
        writer.Write(parameters.Map.Seed);
        writer.Write(parameters.Map.Width);
        writer.Write(parameters.Map.Height);
        writer.Write((byte)parameters.Map.Style);
        writer.Write(parameters.ClimateId);
        writer.Write(parameters.DifficultyId);
        writer.Write(simulation.StartX);
        writer.Write(simulation.StartY);
        writer.Write(simulation.Clock.Tick);

        simulation.Climate.Write(writer);
        simulation.Ecology.Write(writer);

        WorldGrid grid = simulation.Grid;
        writer.Flush();
        zlib.Write(MemoryMarshal.AsBytes<float>(grid.Elevation));
        zlib.Write(grid.Terrain);
        zlib.Write(grid.Fertility);
        zlib.Write(grid.Feature);
        zlib.Write(grid.FeatureData);
    }

    public static Simulation Load(Stream stream, GameData data)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(data);

        ulong expectedHash;
        using (var header = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true))
        {
            if (header.ReadUInt32() != Magic)
            {
                throw new InvalidDataException("Not a Banished 2 save file.");
            }

            int version = header.ReadInt32();
            if (version != Version)
            {
                throw new InvalidDataException($"Unsupported save version {version} (expected {Version}).");
            }

            expectedHash = header.ReadUInt64();
        }

        using var zlib = new ZLibStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var reader = new BinaryReader(zlib, Encoding.UTF8, leaveOpen: true);

        ulong seed = reader.ReadUInt64();
        int width = reader.ReadInt32();
        int height = reader.ReadInt32();
        var style = (TerrainStyle)reader.ReadByte();
        string climateId = reader.ReadString();
        string difficultyId = reader.ReadString();
        int startX = reader.ReadInt32();
        int startY = reader.ReadInt32();
        long tick = reader.ReadInt64();

        if (!data.HasClimate(climateId) || !data.HasDifficulty(difficultyId))
        {
            throw new InvalidDataException("The save refers to a climate or difficulty that no longer exists.");
        }

        var parameters = new NewGameParams(new MapGenParams(seed, width, height, style), climateId, difficultyId);
        var grid = new WorldGrid(width, height);
        Simulation simulation = Simulation.Restore(data, parameters, grid, startX, startY);
        simulation.Clock.Tick = tick;
        simulation.Climate.Read(reader);
        simulation.Ecology.Read(reader);

        zlib.ReadExactly(MemoryMarshal.AsBytes(grid.Elevation.AsSpan()));
        zlib.ReadExactly(grid.Terrain);
        zlib.ReadExactly(grid.Fertility);
        zlib.ReadExactly(grid.Feature);
        zlib.ReadExactly(grid.FeatureData);
        grid.MarkAllChanged();

        if (simulation.ComputeStateHash() != expectedHash)
        {
            throw new InvalidDataException("The save file is corrupted (state hash mismatch).");
        }

        return simulation;
    }
}
