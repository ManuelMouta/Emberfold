using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Disasters;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Fire on the map (tasks 13.4 and 27.2): flames, sparks, smoke and firelight on
/// every burning building, flames in the crowns of the trees alight, and a
/// scorched patch where a building burnt down or was blown away, which fades
/// after some days. The fire itself lives in the simulation; the scorch marks
/// only serve the eye, so they are kept here and forgotten when a game is
/// loaded again. The building itself chars and falls in: <see cref="BuildingView"/>.
/// </summary>
/// <remarks>
/// <para>
/// A building's flames fit its model: they sit along its roof (whatever its
/// height and its turn), start at one place and spread along it as the fire
/// grows, lick out of its windows and door, and sink with the roof when it
/// falls in. Every flame has its own size and pace, and broad licks alternate
/// with tall tongues, so no two fires look stamped.
/// </para>
/// <para>
/// The emitters are a fixed pool, reused as fires start and go out, and they are
/// only moved every <see cref="RebuildSeconds"/>; the firelight flickers every frame.
/// A village with more fires than the pool shows the first ones (and every few
/// trees of a big blaze).
/// </para>
/// </remarks>
public partial class FireView : Node3D
{
    private const double RebuildSeconds = 0.2;
    private const int MaxBuildingFires = 24;
    private const int RoofFlames = 6;
    private const int WindowFlames = 3;
    private const int MaxTreeFires = 32;
    private const int MaxMarks = 48;
    private const int FadeDays = 90;

    /// <summary>A building without a model of its own (it should not happen) burns on the ground: flames this high over its footprint.</summary>
    private const float GroundFlameHeight = 0.05f;

    /// <summary>The roof made up for a model without one (reused: no allocation per update).</summary>
    private readonly Art.BuildingModels.Ridge[] _ownRidge = new Art.BuildingModels.Ridge[1];

    /// <summary>
    /// For photographs (the bench): every fire is shown burnt this far, 0 to 1;
    /// below 0, as far as the simulation says.
    /// </summary>
    public static float ShowcaseBurn { get; set; } = -1f;

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private BuildingView _buildings = null!;
    private FeatureView _features = null!;
    private SeasonController _seasons = null!;
    private GpuParticles3D[] _roof = [];
    private ParticleProcessMaterial[] _roofProcess = [];
    private GpuParticles3D[] _windows = [];
    private ParticleProcessMaterial[] _windowProcess = [];
    private GpuParticles3D[] _sparks = [];
    private ParticleProcessMaterial[] _sparkProcess = [];
    private GpuParticles3D[] _smoke = [];
    private ParticleProcessMaterial[] _smokeProcess = [];
    private MultiMeshInstance3D _glow = null!;
    private readonly float[] _glowStrength = new float[MaxBuildingFires];
    private int _glowCount;
    private GpuParticles3D[] _treeFlames = [];
    private ParticleProcessMaterial[] _treeProcess = [];
    private MultiMeshInstance3D _marks = null!;
    private readonly List<Mark> _scorch = [];
    private (int X, int Y, int Width, int Height)[] _rects = [];
    private double _since = RebuildSeconds;
    private float _time;

    private readonly record struct Mark(int X, int Y, int Width, int Height, long Tick);

    /// <summary>How far the n-th fire has burnt its building, 0 to 1.</summary>
    public static float BurnOf(FireSystem fire, int index) =>
        ShowcaseBurn >= 0f ? ShowcaseBurn : fire.ProgressPercent(index) / 100f;

    public void Setup(Simulation simulation, TerrainPicker picker, BuildingView buildings, FeatureView features, SeasonController seasons)
    {
        _seasons = seasons;
        _simulation = simulation;
        _picker = picker;
        _buildings = buildings;
        _features = features;

        // Along the roof, broad licks and tall tongues in turn.
        _roof = new GpuParticles3D[MaxBuildingFires * RoofFlames];
        _roofProcess = new ParticleProcessMaterial[_roof.Length];
        for (int i = 0; i < _roof.Length; i++)
        {
            _roof[i] = Art.Fire.Flames(1.6f, wide: i % 2 == 0);
            _roofProcess[i] = (ParticleProcessMaterial)_roof[i].ProcessMaterial;
            AddChild(_roof[i]);
        }

        _windows = new GpuParticles3D[MaxBuildingFires * WindowFlames];
        _windowProcess = new ParticleProcessMaterial[_windows.Length];
        for (int i = 0; i < _windows.Length; i++)
        {
            _windows[i] = Art.Fire.Flames(0.8f, wide: true);
            _windowProcess[i] = (ParticleProcessMaterial)_windows[i].ProcessMaterial;
            _windowProcess[i].Spread = 18f;
            AddChild(_windows[i]);
        }

        _sparks = new GpuParticles3D[MaxBuildingFires];
        _sparkProcess = new ParticleProcessMaterial[MaxBuildingFires];
        _smoke = new GpuParticles3D[MaxBuildingFires];
        _smokeProcess = new ParticleProcessMaterial[MaxBuildingFires];
        for (int i = 0; i < MaxBuildingFires; i++)
        {
            _sparks[i] = Art.Fire.Sparks();
            _sparkProcess[i] = (ParticleProcessMaterial)_sparks[i].ProcessMaterial;
            AddChild(_sparks[i]);
            _smoke[i] = Art.Fire.Smoke();
            _smokeProcess[i] = (ParticleProcessMaterial)_smoke[i].ProcessMaterial;
            AddChild(_smoke[i]);
        }

        // Firelight: a warm, flickering glow on the ground around each fire. Painted, not
        // lit: real lights cost about a millisecond and a half a frame close up (task 27.2).
        var glow = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/firelight.gdshader") };
        _glow = new MultiMeshInstance3D
        {
            Name = "Firelight",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new PlaneMesh { Size = new Vector2(1f, 1f) },
                InstanceCount = MaxBuildingFires,
                VisibleInstanceCount = 0,
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 4f, simulation.Grid.Height)),
            },
            MaterialOverride = glow,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_glow);

        _treeFlames = new GpuParticles3D[MaxTreeFires];
        _treeProcess = new ParticleProcessMaterial[MaxTreeFires];
        for (int i = 0; i < MaxTreeFires; i++)
        {
            _treeFlames[i] = Art.Fire.Flames(0.7f);
            _treeProcess[i] = (ParticleProcessMaterial)_treeFlames[i].ProcessMaterial;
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
        _time += (float)delta;
        MultiMesh firelight = _glow.Multimesh;
        for (int i = 0; i < _glowCount; i++)
        {
            firelight.SetInstanceColor(i, new Color(1f, 1f, 1f, _glowStrength[i] * Art.Fire.Flicker(_time, i * 2.3f)));
        }

        _since += delta;
        if (_since < RebuildSeconds)
        {
            return;
        }

        _since = 0;
        RememberRects();
        ShowFires();
        ShowTrees();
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
        _glowCount = Math.Min(fire.Count, MaxBuildingFires);
        _glow.Multimesh.VisibleInstanceCount = _glowCount;
        for (int i = 0; i < MaxBuildingFires; i++)
        {
            if (i < fire.Count)
            {
                ShowFire(i, fire.SlotAt(i), BurnOf(fire, i));
            }
            else
            {
                HideFire(i);
            }
        }
    }

    private void HideFire(int i)
    {
        for (int k = 0; k < RoofFlames; k++)
        {
            _roof[(i * RoofFlames) + k].Emitting = false;
        }

        for (int k = 0; k < WindowFlames; k++)
        {
            _windows[(i * WindowFlames) + k].Emitting = false;
        }

        _sparks[i].Emitting = false;
        _smoke[i].Emitting = false;
    }

    /// <summary>The flames, sparks, smoke and firelight of the n-th burning building, burnt <paramref name="burn"/> (0 to 1).</summary>
    private void ShowFire(int i, int slot, float burn)
    {
        BuildingStore buildings = _simulation.Buildings;
        string id = buildings.DefOf(slot).Id;
        Art.BuildingModels.Ridge[] ridges = [];
        if (_buildings.ModelOf(slot, out Transform3D place, out Aabb box))
        {
            ridges = Art.BuildingModels.RidgesOf(id, slot);
        }
        else
        {
            // No model (not expected): the fire burns on the ground of its footprint.
            (int x, int y, int width, int height) = buildings.RectOf(slot);
            float ground = _picker.HeightAt(x + (width * 0.5f), y + (height * 0.5f));
            place = new Transform3D(Basis.Identity, new Vector3(x, ground, y));
            box = new Aabb(Vector3.Zero, new Vector3(width, GroundFlameHeight, height));
        }

        // What burns: the main roof, and any other as big as half of it (the market's stalls).
        // A model with no roof at all burns along the top of its box, on its long side.
        int roofs = 0;
        while (roofs < ridges.Length && ridges[roofs].Area >= ridges[0].Area * 0.5f)
        {
            roofs++;
        }

        if (roofs == 0)
        {
            bool alongX = box.Size.X >= box.Size.Z;
            Vector3 middle = box.GetCenter() with { Y = box.End.Y };
            Vector3 half = alongX ? new Vector3(box.Size.X * 0.5f, 0f, 0f) : new Vector3(0f, 0f, box.Size.Z * 0.5f);
            _ownRidge[0] = new Art.BuildingModels.Ridge(middle - half, middle + half, (alongX ? box.Size.Z : box.Size.X) * 0.5f, box.End.Y);
            ridges = _ownRidge;
            roofs = 1;
        }

        Art.BuildingModels.Ridge main = ridges[0];
        float fallen = Mathf.SmoothStep(0.7f, 1f, burn);
        float standing = MathF.Min(box.End.Y, BuildingView.FallenTo(box.End.Y, main.From.Y, burn));

        // Flames on the roofs, lit one after another from where the fire started. Each one
        // stands on a roof's surface: on one slope or the other, as high as the slope is
        // there (or on the broken walls once the roof has fallen in), never above it.
        float area = 0f;
        for (int r = 0; r < roofs; r++)
        {
            area += ridges[r].Area * 2f;
        }

        int flames = Math.Clamp(Math.Max((int)MathF.Round(area / 6f) + 2, roofs), 3, RoofFlames);
        int start = (int)(Hash(slot, 1) * flames);
        float reach = (flames - 1) * Mathf.SmoothStep(0.02f, 0.55f, burn);
        for (int k = 0; k < RoofFlames; k++)
        {
            GpuParticles3D emitter = _roof[(i * RoofFlames) + k];
            int distance = Math.Abs(k - start);
            if (k >= flames || distance > reach + 0.01f)
            {
                emitter.Emitting = false;
                continue;
            }

            // Which roof (in turn, when there are several) and where along it.
            int r = k % roofs;
            int onRidge = (flames - r + roofs - 1) / roofs;
            Art.BuildingModels.Ridge ridge = ridges[r];
            float length = ridge.From.DistanceTo(ridge.To);
            float segment = length / onRidge;
            Vector3 along = (ridge.To - ridge.From).Normalized();
            var side = new Vector3(-along.Z, 0f, along.X);
            float slope = ridge.HalfWidth > 0.01f ? (ridge.From.Y - ridge.EaveY) / ridge.HalfWidth : 0f;
            Vector3 alongWorld = (place.Basis * along).Normalized();

            // Older flames (nearer the start) are bigger; every flame has its own size and pace.
            float age = Math.Clamp((reach - distance + 1f) / 2f, 0.35f, 1f);
            float own = 0.75f + (0.5f * Hash(slot, 10 + k));
            float offset = ((Hash(slot, 50 + k) * 2f) - 1f) * 0.65f * ridge.HalfWidth * (1f - fallen);
            float surface = ridge.From.Y - (slope * MathF.Abs(offset));
            Vector3 local = ridge.From.Lerp(ridge.To, ((k / roofs) + 0.5f) / onRidge) + (side * offset);
            local.Y = MathF.Min(surface, standing) - 0.04f;
            float size = (0.9f + (1.5f * burn)) * own * age * (1f + (0.2f * fallen)) * MathF.Min(1f, 0.45f + (0.25f * length));
            ParticleProcessMaterial process = _roofProcess[(i * RoofFlames) + k];

            // The emitter is turned with its ridge, so its box lies along it, flat on the roof.
            process.EmissionBoxExtents = new Vector3(segment * 0.42f, 0.03f, 0.1f + (ridge.HalfWidth * 0.5f * fallen));
            process.ScaleMin = size * 0.55f;
            process.ScaleMax = size * 1.5f;
            emitter.SpeedScale = 0.85f + (0.3f * Hash(slot, 20 + k));
            emitter.Position = place * local;
            emitter.Rotation = new Vector3(0f, MathF.Atan2(-alongWorld.Z, alongWorld.X), 0f);
            emitter.AmountRatio = 0.35f + (0.25f * age);
            emitter.Emitting = true;
        }

        // The sparks, smoke and glow cover the roof that burns, or the whole model when several do.
        Vector3 centre;
        float spanLength, spanAcross;
        if (roofs == 1)
        {
            centre = main.From.Lerp(main.To, 0.5f);
            (spanLength, spanAcross) = (main.From.DistanceTo(main.To), main.HalfWidth * 2f);
        }
        else
        {
            centre = box.GetCenter();
            (spanLength, spanAcross) = (MathF.Max(box.Size.X, box.Size.Z), MathF.Min(box.Size.X, box.Size.Z));
        }

        Vector3 spanWorld = roofs == 1 ? place.Basis * (main.To - main.From) : place.Basis * (box.Size.X >= box.Size.Z ? Vector3.Right : Vector3.Back);
        bool worldAlongX = MathF.Abs(spanWorld.X) >= MathF.Abs(spanWorld.Z);

        // Out of the windows and the door, once the fire has taken hold inside.
        Art.BuildingModels.Opening[] openings = Art.BuildingModels.OpeningsOf(id, slot);
        for (int k = 0; k < WindowFlames; k++)
        {
            GpuParticles3D emitter = _windows[(i * WindowFlames) + k];
            if (openings.Length == 0 || burn < 0.15f + (0.12f * k))
            {
                emitter.Emitting = false;
                continue;
            }

            Art.BuildingModels.Opening opening = openings[(int)(Hash(slot, 30 + k) * openings.Length) % openings.Length];
            if (opening.At.Y > standing - 0.2f)
            {
                emitter.Emitting = false;
                continue;
            }

            Vector3 outward = (place.Basis * opening.Out).Normalized();
            ParticleProcessMaterial process = _windowProcess[(i * WindowFlames) + k];
            process.Direction = ((outward * 0.7f) + (Vector3.Up * 0.75f)).Normalized();

            // Thin across the wall, so every flame starts in the opening itself.
            process.EmissionBoxExtents = MathF.Abs(outward.X) > MathF.Abs(outward.Z) ? new Vector3(0.03f, 0.1f, 0.18f) : new Vector3(0.18f, 0.1f, 0.03f);
            float size = (0.45f + (0.45f * burn)) * (0.8f + (0.4f * Hash(slot, 40 + k)));
            process.ScaleMin = size * 0.7f;
            process.ScaleMax = size * 1.3f;
            emitter.Position = (place * opening.At) + (outward * 0.03f);
            emitter.AmountRatio = 0.7f + (0.3f * burn);
            emitter.Emitting = true;
        }

        // Sparks over the whole roof, most of all when it falls in.
        Vector3 top = place * (centre with { Y = MathF.Min(main.From.Y, standing) });
        var roofExtents = new Vector3(spanLength * 0.4f, 0.3f, spanAcross * 0.4f);
        _sparkProcess[i].EmissionBoxExtents = worldAlongX ? roofExtents : new Vector3(roofExtents.Z, roofExtents.Y, roofExtents.X);
        _sparks[i].VisibilityAabb = new Aabb(new Vector3(-spanLength - 2f, -1f, -spanLength - 2f), new Vector3((spanLength * 2f) + 4f, 14f, (spanLength * 2f) + 4f));
        _sparks[i].Position = top;
        _sparks[i].AmountRatio = Math.Clamp((0.25f + burn + fallen) * 0.7f, 0.2f, 1f);
        _sparks[i].Emitting = burn > 0.05f;

        // Smoke: as wide as the building, thicker as it burns.
        float bulk = 0.7f + (0.1f * spanLength);
        _smokeProcess[i].ScaleMin = 1.9f * bulk;
        _smokeProcess[i].ScaleMax = 3.1f * bulk;
        _smoke[i].Position = top + new Vector3(0f, 0.8f, 0f);
        _smoke[i].AmountRatio = 0.45f + (0.55f * burn);
        _smoke[i].Emitting = true;

        // The glow on the ground: wider than the building, strongest at the fire's height.
        Vector3 foot = place * (centre with { Y = 0f });
        float glowLength = (spanLength * 1.7f) + 3f;
        float glowAcross = (spanAcross * 1.7f) + 3f;
        var spread = worldAlongX ? new Vector3(glowLength, 1f, glowAcross) : new Vector3(glowAcross, 1f, glowLength);
        _glow.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(spread), new Vector3(foot.X, _picker.HeightAt(foot.X, foot.Z) + 0.07f, foot.Z)));
        _glowStrength[i] = 0.1f + (0.3f * Mathf.SmoothStep(0f, 0.4f, burn) * (1f - (0.35f * fallen)));
    }

    /// <summary>Trees alight burn in their crowns: a sample of them when there are more than the pool holds.</summary>
    private void ShowTrees()
    {
        FireSystem fire = _simulation.Fire;
        WorldGrid grid = _simulation.Grid;
        int trees = fire.BurningTrees;
        int stride = Math.Max(1, (trees + MaxTreeFires - 1) / MaxTreeFires);
        for (int i = 0; i < MaxTreeFires; i++)
        {
            int index = i * stride;
            if (index >= trees)
            {
                _treeFlames[i].Emitting = false;
                continue;
            }

            int cell = fire.TreeCellAt(index);
            (Vector3 foot, float scale) = _features.PlacementOf(cell);

            // Inside the crown of this very tree (its size grows with it): round and high on a
            // broadleaf in leaf, close round the fork of its bare boughs in winter; a tall cone
            // round a conifer's trunk; low on a bush.
            float leaves = _seasons.Current.Leaves;
            (float height, Vector3 extents, float bulk) = (FeatureKind)grid.Feature[cell] switch
            {
                FeatureKind.Conifer => (2.3f, new Vector3(0.45f, 1.0f, 0.45f), 1f),
                FeatureKind.BerryBush => (0.3f, new Vector3(0.3f, 0.1f, 0.3f), 1f),
                _ => (Mathf.Lerp(2.6f, 3.0f, leaves), new Vector3(0.3f, 0.35f, 0.3f).Lerp(new Vector3(0.8f, 0.45f, 0.8f), leaves), Mathf.Lerp(0.7f, 1f, leaves)),
            };
            height *= scale;
            extents *= scale;
            float own = 0.7f + (0.6f * Hash(cell, 3));
            ParticleProcessMaterial process = _treeProcess[i];
            process.EmissionBoxExtents = extents;
            process.ScaleMin = 0.55f * own * bulk * MathF.Max(0.3f, scale);
            process.ScaleMax = 1.1f * own * bulk * MathF.Max(0.3f, scale);
            _treeFlames[i].SpeedScale = 0.8f + (0.4f * Hash(cell, 5));
            _treeFlames[i].Position = foot + new Vector3(0f, height - (extents.Y * 0.5f), 0f);
            _treeFlames[i].AmountRatio = 0.35f + (0.3f * own);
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

    /// <summary>A repeatable value in 0 to 1 for a fire and a salt (no System.Random: the same fire always looks the same).</summary>
    private static float Hash(int value, int salt)
    {
        unchecked
        {
            uint h = ((uint)value * 2654435761u) ^ ((uint)salt * 2246822519u);
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (h & 0xFFFF) / 65536f;
        }
    }
}
