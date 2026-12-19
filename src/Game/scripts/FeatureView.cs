using Emberfold.Sim.Core;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws trees, bushes and boulders. A map has around 40 000 of them, so they
/// are never individual nodes: each chunk holds one MultiMesh per kind, which
/// the GPU draws in a single call. A chunk is rebuilt only when the simulation
/// bumps its feature version, and rebuilding allocates no managed memory.
/// </summary>
public partial class FeatureView : Node3D
{
    private const int KindCount = 6;
    private const int FloatsPerInstance = 20; // 3x4 transform + colour + custom data
    private const int MaxRebuildsPerFrame = 24;
    public const float MaxModelHeight = 6f;

    private static readonly StringName HoveredOrigin = "hovered_origin";
    private static readonly StringName SelectedOrigin = "selected_origin";
    private static readonly Vector3 Nowhere = new(-1000f, 0f, -1000f);

    private readonly int[] _counts = new int[KindCount];
    private readonly int[] _written = new int[KindCount];
    private readonly Mesh?[] _meshes = new Mesh[KindCount];
    private readonly Mesh?[] _nearMeshes = new Mesh[KindCount];
    private readonly Mesh?[] _farMeshes = new Mesh[KindCount];
    private readonly Mesh?[] _distantMeshes = new Mesh[KindCount];

    // One scratch buffer per kind, big enough for a full chunk; reused forever.
    private readonly float[][] _scratch = new float[KindCount][];

    private WorldGrid _grid = null!;
    private MultiMeshInstance3D?[] _instances = [];
    private uint[] _seenVersion = [];
    private uint _visualSeed;
    private int _scanCursor;
    private int _detail;

    /// <summary>The material shared by every feature; SeasonController drives its parameters.</summary>
    public ShaderMaterial Material { get; private set; } = null!;

    /// <summary>Chunks rebuilt since the game started. Useful for profiling.</summary>
    public long RebuildCount { get; private set; }

    public int InstanceTotal { get; private set; }

    /// <summary>
    /// Tells the view whether a cell is marked for gathering: 0 no, 1 yes,
    /// 2 yes but nobody can reach it. Marked features are tinted.
    /// </summary>
    public Func<int, int>? MarkState { get; set; }

    public void Build(WorldGrid grid, uint visualSeed)
    {
        _grid = grid;
        _visualSeed = visualSeed;
        _instances = new MultiMeshInstance3D[grid.ChunkCount * KindCount];
        _seenVersion = new uint[grid.ChunkCount];
        for (int kind = 0; kind < KindCount; kind++)
        {
            _scratch[kind] = new float[WorldGrid.CellsPerChunk * FloatsPerInstance];
        }

        _nearMeshes[(int)FeatureKind.Conifer] = Art.NatureModels.Conifer();
        _nearMeshes[(int)FeatureKind.Broadleaf] = Art.NatureModels.Broadleaf();
        _nearMeshes[(int)FeatureKind.BerryBush] = Art.NatureModels.BerryBush();
        _nearMeshes[(int)FeatureKind.Stone] = Art.NatureModels.Rock(new Color(0.37f, 0.36f, 0.34f), 101);
        _nearMeshes[(int)FeatureKind.IronOre] = Art.NatureModels.Rock(new Color(0.52f, 0.31f, 0.22f), 202);

        Array.Copy(_nearMeshes, _farMeshes, KindCount);
        _farMeshes[(int)FeatureKind.Conifer] = Art.NatureModels.Conifer(far: true);
        _farMeshes[(int)FeatureKind.Broadleaf] = Art.NatureModels.Broadleaf(far: true);
        Array.Copy(_farMeshes, _distantMeshes, KindCount);
        _distantMeshes[(int)FeatureKind.Broadleaf] = Art.NatureModels.BroadleafDistant();
        Array.Copy(_nearMeshes, _meshes, KindCount);

        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/features.gdshader") };
        Material.SetShaderParameter("albedo_array", Art.TextureLibrary.Albedo);
        Material.SetShaderParameter("normal_array", Art.TextureLibrary.Normal);

        for (int chunk = 0; chunk < grid.ChunkCount; chunk++)
        {
            RebuildChunk(chunk);
        }
    }

    /// <summary>
    /// Switches every tree to a simpler model when the camera is far away.
    /// Because the camera always looks down, everything on screen is at a
    /// similar distance, so one global switch replaces per-object LOD.
    /// </summary>
    public void SetDetail(int detail)
    {
        if (detail == _detail)
        {
            return;
        }

        _detail = detail;
        Mesh?[] source = detail switch { 0 => _nearMeshes, 1 => _farMeshes, _ => _distantMeshes };
        for (int kind = 1; kind < KindCount; kind++)
        {
            _meshes[kind] = source[kind];
        }

        for (int slot = 0; slot < _instances.Length; slot++)
        {
            MultiMeshInstance3D? node = _instances[slot];
            if (node is not null)
            {
                node.Multimesh.Mesh = _meshes[slot % KindCount];
            }
        }
    }

    public override void _Process(double delta)
    {
        // Spread the version checks and rebuilds so a burst of changes
        // (loading, clearing a forest) never stalls a single frame.
        int rebuilt = 0;
        int chunkCount = _grid.ChunkCount;
        uint[] versions = _grid.FeatureVersion;
        for (int i = 0; i < chunkCount && rebuilt < MaxRebuildsPerFrame; i++)
        {
            int chunk = _scanCursor;
            _scanCursor = (_scanCursor + 1) % chunkCount;
            if (_seenVersion[chunk] != versions[chunk])
            {
                RebuildChunk(chunk);
                rebuilt++;
            }
        }
    }

    private void RebuildChunk(int chunk)
    {
        const int Size = WorldGrid.ChunkSize;
        int originX = chunk % _grid.ChunksX * Size;
        int originY = chunk / _grid.ChunksX * Size;
        byte[] features = _grid.Feature;

        Array.Clear(_written);
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        for (int cy = 0; cy < Size; cy++)
        {
            int y = originY + cy;
            int row = y * _grid.Width;
            for (int cx = 0; cx < Size; cx++)
            {
                int x = originX + cx;
                int index = row + x;
                int kind = features[index];
                if (kind != 0)
                {
                    WriteInstance(_scratch[kind], _written[kind]++, (FeatureKind)kind, x, y, cx, cy, index);
                    float elevation = _grid.Elevation[index];
                    minY = Math.Min(minY, elevation);
                    maxY = Math.Max(maxY, elevation);
                }
            }
        }

        // Known bounds: saves the engine from computing them from every instance.
        var bounds = new Aabb(new Vector3(-2f, minY - 1f, -2f), new Vector3(Size + 4f, maxY - minY + MaxModelHeight + 1f, Size + 4f));
        for (int kind = 1; kind < KindCount; kind++)
        {
            ApplyBuffer(chunk, kind, originX, originY, bounds);
        }

        _seenVersion[chunk] = _grid.FeatureVersion[chunk];
        RebuildCount++;
    }

    /// <summary>Where the object of a cell is drawn: from the cell's corner (the height is the world's), how it is turned, and its size.</summary>
    private (Vector3 Offset, float Angle, float Scale) Placement(FeatureKind kind, int x, int y, int index)
    {
        uint hash = Hashing.Cell(x, y, _visualSeed);
        float randomA = (hash & 0xFF) / 255f;
        float randomB = ((hash >> 8) & 0xFF) / 255f;
        float randomC = ((hash >> 16) & 0xFF) / 255f;
        float scale = 0.8f + (0.5f * randomC);
        if (Features.IsTree(kind))
        {
            float growth = Features.VisualStep(_grid.FeatureData[index]) / 15f;
            scale = (0.22f + (0.78f * Mathf.Pow(growth, 0.8f))) * (0.85f + (0.30f * randomC));
        }

        var offset = new Vector3(0.5f + ((randomA - 0.5f) * 0.5f), _grid.Elevation[index] - 0.05f, 0.5f + ((randomB - 0.5f) * 0.5f));
        return (offset, randomA * Mathf.Tau, scale);
    }

    /// <summary>Where a cell's object stands in the world and how big it is drawn (1 for a full-grown tree).</summary>
    public (Vector3 Foot, float Scale) PlacementOf(int cell)
    {
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        (Vector3 offset, float _, float scale) = Placement((FeatureKind)_grid.Feature[cell], x, y, cell);
        return (offset + new Vector3(x, 0f, y), scale);
    }

    /// <summary>Where the foot of a cell's object stands in the world.</summary>
    private Vector3 FootOf(int cell)
    {
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        return Placement((FeatureKind)_grid.Feature[cell], x, y, cell).Offset + new Vector3(x, 0f, y);
    }

    /// <summary>How far along a ray (a unit direction) a tree, bush or rock is hit, or infinity.</summary>
    public float HitBy(int cell, Vector3 origin, Vector3 direction)
    {
        var kind = (FeatureKind)_grid.Feature[cell];
        if (_nearMeshes[(int)kind] is not { } mesh)
        {
            return float.PositiveInfinity;
        }

        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        (Vector3 offset, float angle, float scale) = Placement(kind, x, y, cell);
        Vector3 foot = offset + new Vector3(x, 0f, y);

        // Into the model's space: the ray is scaled whole, so distances along it stay the world's.
        return PickMesh.Of(mesh).HitBy((origin - foot).Rotated(Vector3.Up, -angle) / scale, direction.Rotated(Vector3.Up, -angle) / scale);
    }

    /// <summary>Lights up the object under the cursor and the selected one (cells, or -1).</summary>
    public void Highlight(int hovered, int selected)
    {
        Material.SetShaderParameter(HoveredOrigin, hovered >= 0 ? FootOf(hovered) : Nowhere);
        Material.SetShaderParameter(SelectedOrigin, selected >= 0 ? FootOf(selected) : Nowhere);
    }

    private void WriteInstance(float[] buffer, int slot, FeatureKind kind, int x, int y, int localX, int localY, int index)
    {
        uint hash = Hashing.Cell(x, y, _visualSeed);
        float randomB = ((hash >> 8) & 0xFF) / 255f;
        float randomD = (hash >> 24) / 255f;
        float brightness = Features.IsTree(kind) ? 0.82f + (0.30f * randomD) : 0.88f + (0.22f * randomD);
        (Vector3 offset, float angle, float scale) = Placement(kind, x, y, index);
        float cos = Mathf.Cos(angle) * scale;
        float sin = Mathf.Sin(angle) * scale;

        // Positions are relative to the chunk, which keeps the numbers small.
        float px = localX + offset.X;
        float py = offset.Y;
        float pz = localY + offset.Z;

        int o = slot * FloatsPerInstance;
        buffer[o + 0] = cos;
        buffer[o + 1] = 0f;
        buffer[o + 2] = sin;
        buffer[o + 3] = px;
        buffer[o + 4] = 0f;
        buffer[o + 5] = scale;
        buffer[o + 6] = 0f;
        buffer[o + 7] = py;
        buffer[o + 8] = -sin;
        buffer[o + 9] = 0f;
        buffer[o + 10] = cos;
        buffer[o + 11] = pz;
        buffer[o + 12] = brightness;
        buffer[o + 13] = brightness;
        buffer[o + 14] = brightness * (0.92f + (0.16f * randomB));
        buffer[o + 15] = 1f; // multiplied with the vertex alpha, which marks the model part

        // Custom data: x = gather mark (0 none, 1 marked, 2 marked but unreachable).
        buffer[o + 16] = MarkState?.Invoke(index) ?? 0;
        buffer[o + 17] = 0f;
        buffer[o + 18] = 0f;
        buffer[o + 19] = 0f;
    }

    private void ApplyBuffer(int chunk, int kind, int originX, int originY, Aabb bounds)
    {
        int slot = (chunk * KindCount) + kind;
        MultiMeshInstance3D? node = _instances[slot];
        int count = _written[kind];

        if (count == 0)
        {
            if (node is not null && node.Multimesh.InstanceCount != 0)
            {
                InstanceTotal -= node.Multimesh.InstanceCount;
                node.Multimesh.InstanceCount = 0;
                node.Visible = false;
            }

            return;
        }

        if (node is null)
        {
            bool tree = Features.IsTree((FeatureKind)kind);
            node = new MultiMeshInstance3D
            {
                Name = $"{(FeatureKind)kind}_{chunk}",
                Multimesh = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseColors = true,
                    UseCustomData = true,
                    Mesh = _meshes[kind],
                },
                MaterialOverride = Material,
                Position = new Vector3(originX, 0f, originY),
                CastShadow = tree ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _instances[slot] = node;
            AddChild(node);
        }

        MultiMesh multimesh = node.Multimesh;
        InstanceTotal += count - multimesh.InstanceCount;
        if (multimesh.InstanceCount != count)
        {
            multimesh.InstanceCount = count;
        }

        multimesh.CustomAabb = bounds;
        RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(_scratch[kind], 0, count * FloatsPerInstance));
        node.Visible = true;
    }
}
