using System.Runtime.CompilerServices;
using Emberfold.Sim.Core;

namespace Emberfold.Sim.World;

/// <summary>Ground type of a cell. Values are part of the save format.</summary>
public enum TerrainType : byte
{
    Grass = 0,
    Shore = 1,
    Water = 2,
    Mountain = 3,

    /// <summary>Left where a quarry or mine was removed: never walked on or built on again.</summary>
    Pit = 4,
}

/// <summary>Natural object standing on a cell. Values are part of the save format.</summary>
public enum FeatureKind : byte
{
    None = 0,
    Conifer = 1,
    Broadleaf = 2,
    BerryBush = 3,
    Stone = 4,
    IronOre = 5,
}

/// <summary>Finished road on a cell. Values are part of the save format.</summary>
public enum RoadKind : byte
{
    None = 0,
    Dirt = 1,
    WoodenBridge = 2,

    /// <summary>Paved: faster than dirt (task 9.5).</summary>
    Stone = 3,

    /// <summary>Through a mountain; the cells keep their terrain.</summary>
    Tunnel = 4,
}

public enum TreeStage : byte
{
    Sapling = 0,
    Young = 1,
    Mature = 2,
    Old = 3,
}

/// <summary>Rules about natural features that both the simulation and the renderer need.</summary>
public static class Features
{
    public const byte YoungAt = 48;
    public const byte MatureAt = 128;
    public const byte OldAt = 224;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsTree(FeatureKind kind) => kind is FeatureKind.Conifer or FeatureKind.Broadleaf;

    /// <summary>
    /// Trees are drawn in 16 sizes. The simulation only asks for a redraw when
    /// a tree moves from one visual step to the next, not on every growth tick.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int VisualStep(byte growth) => growth >> 4;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TreeStage StageOf(byte growth) => growth switch
    {
        < YoungAt => TreeStage.Sapling,
        < MatureAt => TreeStage.Young,
        < OldAt => TreeStage.Mature,
        _ => TreeStage.Old,
    };
}

/// <summary>
/// The map: one value per cell for every layer, stored as flat arrays
/// (structure of arrays) so that systems touching one layer stay cache friendly.
/// </summary>
/// <remarks>
/// <para>
/// Natural features (trees, bushes, boulders) are cell data, not entities:
/// a 512x512 map holds around 100 000 of them and they need no behaviour.
/// </para>
/// <para>
/// Layers are public for hot loops. Anything that changes what the player sees
/// must also bump the chunk version (use the Set* methods), which is how the
/// renderer learns which chunks to rebuild.
/// </para>
/// </remarks>
public sealed class WorldGrid
{
    public const int ChunkShift = 5;
    public const int ChunkSize = 1 << ChunkShift;
    public const int CellsPerChunk = ChunkSize * ChunkSize;

    /// <summary>Elevation of the water surface, in metres. One cell is one metre wide.</summary>
    public const float WaterLevel = 0f;

    public WorldGrid(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, ChunkSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, ChunkSize);
        if (width % ChunkSize != 0 || height % ChunkSize != 0)
        {
            throw new ArgumentException($"Map size must be a multiple of {ChunkSize}.");
        }

        Width = width;
        Height = height;
        CellCount = width * height;
        ChunksX = width >> ChunkShift;
        ChunksY = height >> ChunkShift;
        ChunkCount = ChunksX * ChunksY;

        Elevation = new float[CellCount];
        Terrain = new byte[CellCount];
        Fertility = new byte[CellCount];
        Feature = new byte[CellCount];
        FeatureData = new byte[CellCount];
        Road = new byte[CellCount];
        TerrainVersion = new uint[ChunkCount];
        FeatureVersion = new uint[ChunkCount];
    }

    public int Width { get; }

    public int Height { get; }

    public int CellCount { get; }

    public int ChunksX { get; }

    public int ChunksY { get; }

    public int ChunkCount { get; }

    /// <summary>Elevation at the cell centre, in metres above <see cref="WaterLevel"/>.</summary>
    public float[] Elevation { get; }

    /// <summary><see cref="TerrainType"/> per cell.</summary>
    public byte[] Terrain { get; }

    /// <summary>Soil fertility per cell, 0..100.</summary>
    public byte[] Fertility { get; }

    /// <summary><see cref="FeatureKind"/> per cell.</summary>
    public byte[] Feature { get; }

    /// <summary>Meaning depends on the feature: tree growth (0..255), berries left, stone or ore left.</summary>
    public byte[] FeatureData { get; }

    /// <summary><see cref="RoadKind"/> per cell (finished roads and bridges).</summary>
    public byte[] Road { get; }

    /// <summary>Incremented whenever the ground of a chunk changes visibly.</summary>
    public uint[] TerrainVersion { get; }

    /// <summary>Incremented whenever the features of a chunk change visibly.</summary>
    public uint[] FeatureVersion { get; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Index(int x, int y) => (y * Width) + x;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ChunkOfCell(int x, int y) => ((y >> ChunkShift) * ChunksX) + (x >> ChunkShift);

    public TerrainType TerrainAt(int x, int y) => (TerrainType)Terrain[Index(x, y)];

    public FeatureKind FeatureAt(int x, int y) => (FeatureKind)Feature[Index(x, y)];

    /// <summary>
    /// Cells with a road. Derived from <see cref="Road"/> (not saved): lets path
    /// finding use a sharper estimate while the map has no roads at all.
    /// </summary>
    public int RoadCellCount { get; private set; }

    /// <summary>Cells with a stone road, derived like <see cref="RoadCellCount"/>.</summary>
    public int StoneRoadCellCount { get; private set; }

    /// <summary>Sets the road of a cell and flags its chunk for redraw.</summary>
    public void SetRoad(int x, int y, RoadKind road)
    {
        int index = Index(x, y);
        RoadCellCount += (road != RoadKind.None ? 1 : 0) - (Road[index] != 0 ? 1 : 0);
        StoneRoadCellCount += (road == RoadKind.Stone ? 1 : 0) - (Road[index] == (byte)RoadKind.Stone ? 1 : 0);
        Road[index] = (byte)road;
        TerrainVersion[ChunkOfCell(x, y)]++;
    }

    /// <summary>Changes the ground of a cell (a pit left by a quarry) and flags its chunk for redraw.</summary>
    public void SetTerrain(int x, int y, TerrainType terrain)
    {
        Terrain[Index(x, y)] = (byte)terrain;
        TerrainVersion[ChunkOfCell(x, y)]++;
    }

    /// <summary>Recomputes derived counters after the layers were loaded.</summary>
    internal void RecountRoads()
    {
        RoadCellCount = Road.Length - Road.AsSpan().Count((byte)0);
        StoneRoadCellCount = Road.AsSpan().Count((byte)RoadKind.Stone);
    }

    /// <summary>Sets the fertility of a cell (0-100) and flags its chunk for redraw.</summary>
    public void SetFertility(int index, int value)
    {
        Fertility[index] = (byte)Math.Clamp(value, 0, 100);
        TerrainVersion[ChunkOfCell(index % Width, index / Width)]++;
    }

    /// <summary>Sets the feature of a cell and flags its chunk for redraw.</summary>
    public void SetFeature(int x, int y, FeatureKind kind, byte data)
    {
        int index = Index(x, y);
        Feature[index] = (byte)kind;
        FeatureData[index] = data;
        FeatureVersion[ChunkOfCell(x, y)]++;
    }

    public void ClearFeature(int x, int y) => SetFeature(x, y, FeatureKind.None, 0);

    /// <summary>Flags every chunk as changed. Used after generation and after loading a save.</summary>
    public void MarkAllChanged()
    {
        for (int i = 0; i < ChunkCount; i++)
        {
            TerrainVersion[i]++;
            FeatureVersion[i]++;
        }
    }

    public int CountTerrain(TerrainType type) => Terrain.AsSpan().Count((byte)type);

    public int CountFeature(FeatureKind kind) => Feature.AsSpan().Count((byte)kind);

    public int CountTrees() => CountFeature(FeatureKind.Conifer) + CountFeature(FeatureKind.Broadleaf);

    internal void AddTo(ref StateHasher hasher) => GetLayers().AddTo(ref hasher);

    /// <summary>The persistent layers, by reference (no copy).</summary>
    internal GridLayers GetLayers() => new(Width, Height, Elevation, Terrain, Fertility, Feature, FeatureData, Road);

    /// <summary>Copies of the persistent layers, safe to read on another thread.</summary>
    internal GridLayers CopyLayers() => new(
        Width,
        Height,
        (float[])Elevation.Clone(),
        (byte[])Terrain.Clone(),
        (byte[])Fertility.Clone(),
        (byte[])Feature.Clone(),
        (byte[])FeatureData.Clone(),
        (byte[])Road.Clone());
}

/// <summary>
/// The layers of the map that define the game state (chunk versions are not
/// included: they only tell the renderer what to redraw). Saving, loading and
/// hashing all go through this single list, so they can never disagree.
/// </summary>
internal sealed record GridLayers(
    int Width,
    int Height,
    float[] Elevation,
    byte[] Terrain,
    byte[] Fertility,
    byte[] Feature,
    byte[] FeatureData,
    byte[] Road)
{
    public void AddTo(ref StateHasher hasher)
    {
        hasher.Add(Width);
        hasher.Add(Height);
        hasher.Add<float>(Elevation);
        hasher.Add<byte>(Terrain);
        hasher.Add<byte>(Fertility);
        hasher.Add<byte>(Feature);
        hasher.Add<byte>(FeatureData);
        hasher.Add<byte>(Road);
    }

    public void WriteTo(Stream stream)
    {
        stream.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Elevation.AsSpan()));
        stream.Write(Terrain);
        stream.Write(Fertility);
        stream.Write(Feature);
        stream.Write(FeatureData);
        stream.Write(Road);
    }

    public void ReadFrom(Stream stream)
    {
        stream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Elevation.AsSpan()));
        stream.ReadExactly(Terrain);
        stream.ReadExactly(Fertility);
        stream.ReadExactly(Feature);
        stream.ReadExactly(FeatureData);
        stream.ReadExactly(Road);
    }
}
