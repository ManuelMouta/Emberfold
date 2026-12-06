using Banished2.Sim.Core;
using Banished2.Sim.World;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws trees, bushes and boulders. A map has around 100 000 of them, so
/// they are never individual nodes: each chunk holds one MultiMesh per kind,
/// which the GPU draws in a single call. A chunk is rebuilt only when the
/// simulation bumps its feature version.
/// </summary>
public partial class FeatureView : Node3D
{
    private const int KindCount = 6;
    private const int FloatsPerInstance = 16; // 3x4 transform + colour
    private const int MaxRebuildsPerFrame = 24;

    private readonly int[] _counts = new int[KindCount];
    private readonly int[] _written = new int[KindCount];
    private readonly float[]?[] _buffers = new float[KindCount][];
    private readonly Mesh?[] _meshes = new Mesh[KindCount];

    private WorldGrid _grid = null!;
    private MultiMeshInstance3D?[] _instances = [];
    private uint[] _seenVersion = [];
    private StandardMaterial3D _material = null!;
    private uint _visualSeed;
    private int _scanCursor;

    private readonly Mesh?[] _nearMeshes = new Mesh[KindCount];
    private readonly Mesh?[] _farMeshes = new Mesh[KindCount];
    private bool _farDetail;

    /// <summary>
    /// Switches every tree to a simpler model when the camera is far away.
    /// Because the camera always looks down, everything on screen is at a
    /// similar distance, so one global switch replaces per-object LOD.
    /// </summary>
    public void SetFarDetail(bool far)
    {
        if (far == _farDetail)
        {
            return;
        }

        _farDetail = far;
        Mesh?[] source = far ? _farMeshes : _nearMeshes;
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

    /// <summary>Chunks rebuilt since the game started. Useful for profiling.</summary>
    public long RebuildCount { get; private set; }

    public int InstanceTotal { get; private set; }

    public void Build(WorldGrid grid, uint visualSeed)
    {
        _grid = grid;
        _visualSeed = visualSeed;
        _instances = new MultiMeshInstance3D[grid.ChunkCount * KindCount];
        _seenVersion = new uint[grid.ChunkCount];

        _nearMeshes[(int)FeatureKind.Conifer] = MeshLibrary.Conifer();
        _nearMeshes[(int)FeatureKind.Broadleaf] = MeshLibrary.Broadleaf();
        _nearMeshes[(int)FeatureKind.BerryBush] = MeshLibrary.BerryBush();
        _nearMeshes[(int)FeatureKind.Stone] = MeshLibrary.Rock(new Color(0.55f, 0.55f, 0.53f), 101);
        _nearMeshes[(int)FeatureKind.IronOre] = MeshLibrary.Rock(new Color(0.42f, 0.27f, 0.20f), 202);

        Array.Copy(_nearMeshes, _farMeshes, KindCount);
        _farMeshes[(int)FeatureKind.Conifer] = MeshLibrary.ConiferFar();
        _farMeshes[(int)FeatureKind.Broadleaf] = MeshLibrary.BroadleafFar();
        Array.Copy(_nearMeshes, _meshes, KindCount);

        _material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.95f,
            MetallicSpecular = 0.15f,
        };

        for (int chunk = 0; chunk < grid.ChunkCount; chunk++)
        {
            RebuildChunk(chunk);
        }
    }

    public override void _Process(double delta)
    {
        // Spread the version checks and rebuilds so a burst of changes
        // (loading, a forest fire) never stalls a single frame.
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

        Array.Clear(_counts);
        for (int cy = 0; cy < Size; cy++)
        {
            int row = (originY + cy) * _grid.Width;
            for (int cx = 0; cx < Size; cx++)
            {
                _counts[features[row + originX + cx]]++;
            }
        }

        for (int kind = 1; kind < KindCount; kind++)
        {
            _buffers[kind] = _counts[kind] > 0 ? new float[_counts[kind] * FloatsPerInstance] : null;
            _written[kind] = 0;
        }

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
                    WriteInstance(_buffers[kind]!, _written[kind]++, (FeatureKind)kind, x, y, cx, cy, index);
                }
            }
        }

        for (int kind = 1; kind < KindCount; kind++)
        {
            ApplyBuffer(chunk, kind, originX, originY);
        }

        _seenVersion[chunk] = _grid.FeatureVersion[chunk];
        RebuildCount++;
    }

    private void WriteInstance(float[] buffer, int slot, FeatureKind kind, int x, int y, int localX, int localY, int index)
    {
        uint hash = Hashing.Cell(x, y, _visualSeed);
        float randomA = (hash & 0xFF) / 255f;
        float randomB = ((hash >> 8) & 0xFF) / 255f;
        float randomC = ((hash >> 16) & 0xFF) / 255f;
        float randomD = (hash >> 24) / 255f;

        float scale;
        float brightness;
        if (Features.IsTree(kind))
        {
            float growth = Features.VisualStep(_grid.FeatureData[index]) / 15f;
            scale = (0.22f + (0.78f * Mathf.Pow(growth, 0.8f))) * (0.85f + (0.30f * randomC));
            brightness = 0.82f + (0.30f * randomD);
        }
        else
        {
            scale = 0.8f + (0.5f * randomC);
            brightness = 0.88f + (0.22f * randomD);
        }

        float angle = randomA * Mathf.Tau;
        float cos = Mathf.Cos(angle) * scale;
        float sin = Mathf.Sin(angle) * scale;

        // Positions are relative to the chunk, which keeps the numbers small.
        float px = localX + 0.5f + ((randomA - 0.5f) * 0.5f);
        float py = _grid.Elevation[index] - 0.05f;
        float pz = localY + 0.5f + ((randomB - 0.5f) * 0.5f);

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
        buffer[o + 15] = 1f;
    }

    private void ApplyBuffer(int chunk, int kind, int originX, int originY)
    {
        int slot = (chunk * KindCount) + kind;
        MultiMeshInstance3D? node = _instances[slot];
        float[]? buffer = _buffers[kind];

        if (buffer is null)
        {
            if (node is not null)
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
                    Mesh = _meshes[kind],
                },
                MaterialOverride = _material,
                Position = new Vector3(originX, 0f, originY),
                CastShadow = tree ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _instances[slot] = node;
            AddChild(node);
        }

        int count = buffer.Length / FloatsPerInstance;
        InstanceTotal += count - node.Multimesh.InstanceCount;
        node.Multimesh.InstanceCount = count;
        node.Multimesh.Buffer = buffer;
        node.Visible = true;
    }
}
