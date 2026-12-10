using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws the animals of every pasture (task 8.4). The simulation only counts
/// them; here each one wanders its pasture on its own path: it grazes a while,
/// then walks to another spot, legs swinging (villager shader, as the deer).
/// The paths come from a hash of the pasture and the animal, so they need no state.
/// </summary>
public partial class PastureView : Node3D
{
    private const int Floats = 16; // 3x4 transform + custom data
    private const float SegmentSeconds = 9f;
    private const float Margin = 0.8f;
    private const float SickHeight = 0.5f;

    /// <summary>Sick pastures shown at once (a village has a few pastures; more are left out, not drawn wrongly).</summary>
    private const int MaxSickGrounds = 16;

    /// <summary>Multiplies the animal's clothing colour: greyed and dulled, so a sick animal reads from far away.</summary>
    private static readonly Color SickTint = new(0.40f, 0.42f, 0.32f);

    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D[] _nodes = [];
    private float[][] _buffers = [];
    private int[] _counts = [];
    private Node3D _sickGround = null!;
    private MeshInstance3D[] _grounds = [];
    private int[] _groundPastures = [];
    private Vector4I[] _groundRects = [];
    private int _sickGrounds;
    private float _clock;

    public void Setup(Simulation simulation, SimRunner runner, TerrainPicker picker)
    {
        _simulation = simulation;
        _runner = runner;
        _picker = picker;
        AnimalDef[] animals = simulation.Data.Config.Livestock.Animals;
        _nodes = new MultiMeshInstance3D[animals.Length];
        _buffers = new float[animals.Length][];
        _counts = new int[animals.Length];
        var bounds = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height));
        _sickGround = new Node3D { Name = "SickGround" };
        var groundMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sick_ground.gdshader") };
        _grounds = new MeshInstance3D[MaxSickGrounds];
        _groundPastures = new int[MaxSickGrounds];
        _groundRects = new Vector4I[MaxSickGrounds];
        for (int i = 0; i < MaxSickGrounds; i++)
        {
            _grounds[i] = new MeshInstance3D
            {
                Name = $"Ground{i}",
                MaterialOverride = groundMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            _sickGround.AddChild(_grounds[i]);
            _groundPastures[i] = -1;
        }
        AddChild(_sickGround);
        for (int kind = 0; kind < animals.Length; kind++)
        {
            (float hip, float scale) = animals[kind].Id switch
            {
                "cow" => (0.72f, 1f),
                "sheep" => (0.45f, 1f),
                _ => (0.12f, 1f),
            };
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/villager.gdshader") };
            material.SetShaderParameter("hip_y", hip * scale);
            material.SetShaderParameter("leg_swing", 0.4f);
            _buffers[kind] = [];
            _nodes[kind] = new MultiMeshInstance3D
            {
                Name = $"Animals{kind}",
                Multimesh = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseCustomData = true,
                    Mesh = Art.PeopleModels.Animal(animals[kind].Id),
                    CustomAabb = bounds,
                },
                MaterialOverride = material,
            };
            AddChild(_nodes[kind]);
        }
    }

    public override void _Process(double delta)
    {
        if (_nodes.Length == 0)
        {
            return;
        }

        if (!_runner.Paused)
        {
            _clock += (float)delta;
        }

        BuildingStore buildings = _simulation.Buildings;
        Array.Clear(_counts);
        _sickGrounds = 0;
        for (int pasture = 0; pasture < buildings.Slots.HighWater; pasture++)
        {
            if (!buildings.Slots.IsAlive(pasture) || !buildings.IsComplete(pasture) || !buildings.DefOf(pasture).IsPasture)
            {
                continue;
            }

            int animals = buildings.AnimalsIn(pasture);
            int kind = buildings.CropOf(pasture);
            bool sick = _simulation.Blight.IsSick(pasture);
            EnsureCapacity(kind, _counts[kind] + animals);
            (int x, int y, int width, int height) = buildings.RectOf(pasture);
            for (int animal = 0; animal < animals; animal++)
            {
                Write(kind, pasture, animal, x, y, width, height, sick);
            }

            if (sick && _sickGrounds < MaxSickGrounds)
            {
                ShowSickGround(_sickGrounds++, pasture, x, y, width, height);
            }
        }

        for (int i = _sickGrounds; i < MaxSickGrounds; i++)
        {
            _grounds[i].Visible = false;
        }

        for (int kind = 0; kind < _nodes.Length; kind++)
        {
            MultiMesh multimesh = _nodes[kind].Multimesh;
            multimesh.VisibleInstanceCount = _counts[kind];
            if (_counts[kind] > 0)
            {
                RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(_buffers[kind], 0, multimesh.InstanceCount * Floats));
            }
        }
    }

    /// <summary>
    /// One animal: half of each segment grazing at a spot, half walking to the next. A sick animal
    /// stays where it is, paler and squat, as if lying down (task 13.4).
    /// </summary>
    private void Write(int kind, int pasture, int animal, int x, int y, int width, int height, bool sick)
    {
        uint seed = ((uint)pasture * 73856093u) ^ ((uint)animal * 19349663u);
        float offset = Hash(seed, 0) * SegmentSeconds;
        float time = (_clock + offset) / SegmentSeconds;
        int segment = (int)MathF.Floor(time);
        float t = time - segment;
        Vector2 from = Spot(seed, segment, x, y, width, height);
        Vector2 to = Spot(seed, segment + 1, x, y, width, height);
        float walk = Math.Clamp((t - 0.5f) * 2f, 0f, 1f);
        float eased = walk * walk * (3f - (2f * walk));
        Vector2 at = sick ? from : from.Lerp(to, eased);
        Vector2 heading = to - from;
        float yaw = heading.LengthSquared() > 1e-4f ? MathF.Atan2(heading.X, heading.Y) : Hash(seed, 7) * MathF.Tau;
        bool moving = walk > 0f && walk < 1f && !_runner.Paused && !sick;

        float cos = MathF.Cos(yaw);
        float sin = MathF.Sin(yaw);
        float[] buffer = _buffers[kind];
        int o = _counts[kind]++ * Floats;
        buffer[o + 0] = cos;
        buffer[o + 1] = 0f;
        buffer[o + 2] = sin;
        buffer[o + 3] = at.X;
        buffer[o + 4] = 0f;
        buffer[o + 5] = sick ? SickHeight : 1f;
        buffer[o + 6] = 0f;
        buffer[o + 7] = _picker.HeightAt(at.X, at.Y);
        buffer[o + 8] = -sin;
        buffer[o + 9] = 0f;
        buffer[o + 10] = cos;
        buffer[o + 11] = at.Y;
        buffer[o + 12] = sick ? SickTint.R : 1f;
        buffer[o + 13] = sick ? SickTint.G : 1f;
        buffer[o + 14] = sick ? SickTint.B : 1f;
        buffer[o + 15] = moving ? (animal % 5) / 5f : -1f;
    }

    /// <summary>Shows a patch of sickly, trodden ground over a sick pasture. Its mesh is rebuilt only when the pasture or its place changes.</summary>
    private void ShowSickGround(int index, int pasture, int x, int y, int width, int height)
    {
        var rect = new Vector4I(x, y, width, height);
        if (_groundPastures[index] != pasture || _groundRects[index] != rect)
        {
            _grounds[index].Mesh = BuildSickGround(x, y, width, height);
            _groundPastures[index] = pasture;
            _groundRects[index] = rect;
        }

        _grounds[index].Visible = true;
    }

    /// <summary>
    /// A grid over the pasture's cells, two vertices to a cell, each lifted onto the terrain under it: the patch
    /// follows the slope and covers exactly the pasture (the fence marks its edge). UV runs 0 to 1 across the pasture.
    /// </summary>
    private ArrayMesh BuildSickGround(int x, int y, int width, int height)
    {
        const int PerCell = 2;
        int columns = (width * PerCell) + 1;
        int rows = (height * PerCell) + 1;
        var vertices = new Vector3[columns * rows];
        var normals = new Vector3[columns * rows];
        var uvs = new Vector2[columns * rows];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                float px = x + (column / (float)PerCell);
                float pz = y + (row / (float)PerCell);
                int v = (row * columns) + column;
                vertices[v] = new Vector3(px, _picker.HeightAt(px, pz) + 0.05f, pz);
                normals[v] = Vector3.Up;
                uvs[v] = new Vector2(column / (float)(columns - 1), row / (float)(rows - 1));
            }
        }

        var indices = new int[(columns - 1) * (rows - 1) * 6];
        int n = 0;
        for (int row = 0; row < rows - 1; row++)
        {
            for (int column = 0; column < columns - 1; column++)
            {
                int a = (row * columns) + column;
                int b = a + 1;
                int c = a + columns;
                int d = c + 1;
                indices[n++] = a;
                indices[n++] = c;
                indices[n++] = b;
                indices[n++] = b;
                indices[n++] = c;
                indices[n++] = d;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static Vector2 Spot(uint seed, int segment, int x, int y, int width, int height) => new(
        x + Margin + (Hash(seed, (segment * 2) + 11) * (width - (2 * Margin))),
        y + Margin + (Hash(seed, (segment * 2) + 12) * (height - (2 * Margin))));

    private static float Hash(uint seed, int salt)
    {
        uint h = seed ^ ((uint)salt * 0x9E3779B1u);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        h *= 0x297A2D39u;
        h ^= h >> 15;
        return (h & 0xFFFFFF) / 16777216f;
    }

    private void EnsureCapacity(int kind, int capacity)
    {
        MultiMesh multimesh = _nodes[kind].Multimesh;
        if (multimesh.InstanceCount >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, Math.Max(64, multimesh.InstanceCount * 2));
        float[] grown = new float[size * Floats];
        Array.Copy(_buffers[kind], grown, Math.Min(_buffers[kind].Length, grown.Length));
        _buffers[kind] = grown;
        multimesh.InstanceCount = size;
    }
}
