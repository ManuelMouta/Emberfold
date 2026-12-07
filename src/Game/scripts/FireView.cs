using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Disasters;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Fire on the map (task 13.4): flames and smoke on every burning building and
/// on the trees alight, and a scorched patch where a building burnt down or was
/// blown away, which fades after some days. The fire itself lives in the
/// simulation; the scorch marks only serve the eye, so they are kept here and
/// forgotten when a game is loaded again.
/// </summary>
/// <remarks>
/// The emitters are a fixed pool, reused as fires start and go out, and they are
/// only touched every <see cref="RebuildSeconds"/>. A village with more fires
/// than the pool shows the first ones (and every few trees of a big blaze).
/// </remarks>
public partial class FireView : Node3D
{
    private const double RebuildSeconds = 0.2;
    private const int MaxBuildingFires = 24;
    private const int FlamesPerBuilding = 3;
    private const int MaxTreeFires = 32;
    private const int MaxMarks = 48;
    private const int FadeDays = 90;
    private const float RoofHeight = 2.4f;
    private const float BuildingFlameSize = 2f;

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private GpuParticles3D[] _flames = [];
    private GpuParticles3D[] _smoke = [];
    private ParticleProcessMaterial[] _flameProcess = [];
    private GpuParticles3D[] _treeFlames = [];
    private MultiMeshInstance3D _marks = null!;
    private readonly List<Mark> _scorch = [];
    private (int X, int Y, int Width, int Height)[] _rects = [];
    private double _since = RebuildSeconds;

    private readonly record struct Mark(int X, int Y, int Width, int Height, long Tick);

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        // Three flame emitters per burning building, spread along its long side, and one smoke plume.
        _flames = new GpuParticles3D[MaxBuildingFires * FlamesPerBuilding];
        _flameProcess = new ParticleProcessMaterial[_flames.Length];
        for (int i = 0; i < _flames.Length; i++)
        {
            _flames[i] = Art.Fire.Flames(BuildingFlameSize);
            _flameProcess[i] = (ParticleProcessMaterial)_flames[i].ProcessMaterial;
            AddChild(_flames[i]);
        }

        _smoke = new GpuParticles3D[MaxBuildingFires];
        for (int i = 0; i < MaxBuildingFires; i++)
        {
            _smoke[i] = Art.Fire.Smoke();
            AddChild(_smoke[i]);
        }

        _treeFlames = new GpuParticles3D[MaxTreeFires];
        for (int i = 0; i < MaxTreeFires; i++)
        {
            _treeFlames[i] = Art.Fire.Flames(0.5f);
            AddChild(_treeFlames[i]);
        }

        var scorch = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/scorch.gdshader") };
        scorch.SetShaderParameter("mark_tex", Art.Fire.ScorchTexture());
        _marks = new MultiMeshInstance3D
        {
            Name = "ScorchMarks",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new PlaneMesh { Size = new Vector2(1f, 1f) },
                InstanceCount = MaxMarks,
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 4f, simulation.Grid.Height)),
            },
            MaterialOverride = scorch,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_marks);
    }

    /// <summary>
    /// Called when the simulation has taken a building away while it burnt or the tornado passed: the
    /// building is gone, so its place was remembered at the last check.
    /// </summary>
    public void Scorch(int slot, long tick)
    {
        if (slot < 0 || slot >= _rects.Length || _rects[slot].Width <= 0)
        {
            return;
        }

        if (_scorch.Count == MaxMarks)
        {
            _scorch.RemoveAt(0);
        }

        (int x, int y, int width, int height) = _rects[slot];
        _scorch.Add(new Mark(x, y, width, height, tick));
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_since < RebuildSeconds)
        {
            return;
        }

        _since = 0;
        RememberRects();
        ShowFires();
        ShowMarks();
    }

    /// <summary>Where every building stands now, so a building that is removed later still has its place.</summary>
    private void RememberRects()
    {
        BuildingStore buildings = _simulation.Buildings;
        int count = buildings.Slots.HighWater;
        if (_rects.Length < count)
        {
            Array.Resize(ref _rects, Math.Max(count, _rects.Length * 2));
        }

        for (int slot = 0; slot < count; slot++)
        {
            if (buildings.Slots.IsAlive(slot))
            {
                _rects[slot] = buildings.RectOf(slot);
            }
        }
    }

    private void ShowFires()
    {
        FireSystem fire = _simulation.Fire;
        BuildingStore buildings = _simulation.Buildings;
        for (int i = 0; i < MaxBuildingFires; i++)
        {
            if (i >= fire.Count)
            {
                for (int k = 0; k < FlamesPerBuilding; k++)
                {
                    _flames[(i * FlamesPerBuilding) + k].Emitting = false;
                }

                _smoke[i].Emitting = false;
                continue;
            }

            (int x, int y, int width, int height) = buildings.RectOf(fire.SlotAt(i));
            float cx = x + (width * 0.5f);
            float cz = y + (height * 0.5f);
            float ground = _picker.HeightAt(cx, cz);

            // The fire grows as it burns: bigger and fuller flames, and more smoke, as the percentage rises.
            float burnt = fire.ProgressPercent(i) / 100f;
            bool alongX = width >= height;
            float length = Math.Max(width, height);
            float across = Math.Min(width, height);
            for (int k = 0; k < FlamesPerBuilding; k++)
            {
                int flame = (i * FlamesPerBuilding) + k;
                float along = (k - 1) * 0.3f * length;
                Vector3 at = alongX
                    ? new Vector3(cx + along, ground + RoofHeight, cz)
                    : new Vector3(cx, ground + RoofHeight, cz + along);
                _flameProcess[flame].EmissionBoxExtents = alongX
                    ? new Vector3(length * 0.25f, 0.2f, across * 0.4f)
                    : new Vector3(across * 0.4f, 0.2f, length * 0.25f);
                _flameProcess[flame].ScaleMin = 0.7f + (0.6f * burnt);
                _flameProcess[flame].ScaleMax = 1.2f + (1.2f * burnt);
                _flames[flame].Position = at;
                _flames[flame].AmountRatio = 0.6f + (0.4f * burnt);
                _flames[flame].Emitting = true;
            }

            _smoke[i].Position = new Vector3(cx, ground + RoofHeight + 1f, cz);
            _smoke[i].AmountRatio = 0.5f + (0.5f * burnt);
            _smoke[i].Emitting = true;
        }

        // Trees alight: a sample of them when there are more than the pool holds.
        int trees = fire.BurningTrees;
        int stride = Math.Max(1, (trees + MaxTreeFires - 1) / MaxTreeFires);
        int gridWidth = _simulation.Grid.Width;
        for (int i = 0; i < MaxTreeFires; i++)
        {
            int index = i * stride;
            if (index >= trees)
            {
                _treeFlames[i].Emitting = false;
                continue;
            }

            int cell = fire.TreeCellAt(index);
            float x = (cell % gridWidth) + 0.5f;
            float z = (cell / gridWidth) + 0.5f;
            _treeFlames[i].Position = new Vector3(x, _picker.HeightAt(x, z) + 0.1f, z);
            _treeFlames[i].Emitting = true;
        }
    }

    private void ShowMarks()
    {
        long now = _simulation.Clock.Tick;
        long fade = (long)_simulation.Data.Config.Time.TicksPerDay * FadeDays;
        for (int i = _scorch.Count - 1; i >= 0; i--)
        {
            if (now - _scorch[i].Tick >= fade)
            {
                _scorch.RemoveAt(i);
            }
        }

        MultiMesh multimesh = _marks.Multimesh;
        for (int i = 0; i < _scorch.Count; i++)
        {
            Mark mark = _scorch[i];
            float alpha = 1f - ((float)(now - mark.Tick) / fade);

            // A little larger than the footprint, so the edges of the burnt ground show.
            float width = mark.Width + 1.2f;
            float depth = mark.Height + 1.2f;
            float cx = mark.X + (mark.Width * 0.5f);
            float cz = mark.Y + (mark.Height * 0.5f);
            var basis = Basis.Identity.Scaled(new Vector3(width, 1f, depth));
            multimesh.SetInstanceTransform(i, new Transform3D(basis, new Vector3(cx, _picker.HeightAt(cx, cz) + 0.06f, cz)));
            multimesh.SetInstanceColor(i, new Color(1f, 1f, 1f, 0.9f * alpha));
        }

        multimesh.VisibleInstanceCount = _scorch.Count;
    }
}
