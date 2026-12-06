using Banished2.Sim;
using Banished2.Sim.Animals;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws the deer: one MultiMesh, rebuilt every frame from the simulation
/// (a few hundred at most). A deer glides from its previous cell to its
/// current one over its step beat, facing where it goes.
/// </summary>
public partial class DeerView : Node3D
{
    private const int Floats = 12; // 3x4 transform

    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _node = null!;
    private float[] _buffer = [];
    private float[] _yaw = [];

    public void Setup(Simulation simulation, SimRunner runner, TerrainPicker picker)
    {
        _simulation = simulation;
        _runner = runner;
        _picker = picker;
        _node = new MultiMeshInstance3D
        {
            Name = "Deer",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = MeshLibrary.Deer(),
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
            },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f },
        };
        AddChild(_node);
        EnsureCapacity(simulation.Deer.Slots.Capacity);
    }

    public override void _Process(double delta)
    {
        DeerSystem deer = _simulation.Deer;
        EnsureCapacity(deer.Slots.Capacity);
        int width = _simulation.Grid.Width;
        long tick = _simulation.Clock.Tick;
        float beat = deer.MoveEveryTicks;
        int count = 0;
        for (int slot = 0; slot < deer.Slots.HighWater; slot++)
        {
            if (!deer.Slots.IsAlive(slot))
            {
                continue;
            }

            int from = deer.PreviousCell[slot];
            int to = deer.Cell[slot];
            float fx = (from % width) + 0.5f;
            float fz = (from / width) + 0.5f;
            float tx = (to % width) + 0.5f;
            float tz = (to / width) + 0.5f;

            // Steps happen on (tick + slot) % beat == 0; glide over the beat that follows.
            float phase = Math.Clamp((((tick + slot) % deer.MoveEveryTicks) + _runner.Alpha) / beat, 0f, 1f);
            float x = fx + ((tx - fx) * phase);
            float z = fz + ((tz - fz) * phase);
            if (from != to)
            {
                _yaw[slot] = Mathf.Atan2(tx - fx, tz - fz);
            }

            float cos = Mathf.Cos(_yaw[slot]);
            float sin = Mathf.Sin(_yaw[slot]);
            int o = count * Floats;
            _buffer[o + 0] = cos;
            _buffer[o + 1] = 0f;
            _buffer[o + 2] = sin;
            _buffer[o + 3] = x;
            _buffer[o + 4] = 0f;
            _buffer[o + 5] = 1f;
            _buffer[o + 6] = 0f;
            _buffer[o + 7] = _picker.HeightAt(x, z);
            _buffer[o + 8] = -sin;
            _buffer[o + 9] = 0f;
            _buffer[o + 10] = cos;
            _buffer[o + 11] = z;
            count++;
        }

        MultiMesh multimesh = _node.Multimesh;
        multimesh.VisibleInstanceCount = count;
        if (count > 0)
        {
            RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(_buffer, 0, multimesh.InstanceCount * Floats));
        }
    }

    private void EnsureCapacity(int capacity)
    {
        if (_yaw.Length >= capacity)
        {
            return;
        }

        Array.Resize(ref _yaw, capacity);
        _buffer = new float[capacity * Floats];
        _node.Multimesh.InstanceCount = capacity;
    }
}
