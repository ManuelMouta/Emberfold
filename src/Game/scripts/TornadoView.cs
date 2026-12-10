using Emberfold.Sim;
using Emberfold.Sim.Disasters;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// The tornado (task 13.4): a dusty funnel that turns on the spot, with dust and
/// debris thrown up round its foot, at the place the simulation says it is.
/// Hidden while no tornado is on the map.
/// </summary>
public partial class TornadoView : Node3D
{
    /// <summary>How tall the funnel stands, in world units (about the height of three houses).</summary>
    private const float Height = 14f;

    /// <summary>Rings and sides of the funnel: enough for the flare and the twist to look smooth.</summary>
    private const int FunnelRings = 24;
    private const int FunnelSides = 32;

    /// <summary>Funnel vertices are moved in the shader (flare, twist): this keeps the mesh from being culled.</summary>
    private const float CullMargin = 6f;

    /// <summary>Lumps of the cloud at the top: offset (in tornado radii) and size.</summary>
    private static readonly (float X, float Z, float Size)[] CloudLumps = [(0f, 0f, 0.8f), (0.7f, 0.3f, 0.6f), (-0.55f, 0.45f, 0.6f), (0.15f, -0.6f, 0.65f)];

    private Simulation _simulation = null!;
    private MeshInstance3D _funnel = null!;
    private MeshInstance3D _skirt = null!;
    private Node3D _cloud = null!;
    private GpuParticles3D _dust = null!;
    private GpuParticles3D _debris = null!;
    private TerrainPicker _picker = null!;
    private bool _shown;
    private float _clock;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        float radius = simulation.Tornado.Radius;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/funnel.gdshader") };
        material.SetShaderParameter("noise_tex", Art.TextureLibrary.Noise);
        _funnel = new MeshInstance3D
        {
            Name = "Funnel",
            Mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = FunnelSides, Rings = FunnelRings, CapTop = false, CapBottom = false },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = CullMargin,
            Position = new Vector3(0f, Height * 0.5f, 0f),
            Scale = new Vector3(radius, Height, radius),
        };
        AddChild(_funnel);

        // The dust skirt: a faint disc of dust round the foot, a few cells wide, thinning outwards.
        var skirtMaterial = new ShaderMaterial { Shader = material.Shader };
        skirtMaterial.SetShaderParameter("noise_tex", Art.TextureLibrary.Noise);
        skirtMaterial.SetShaderParameter("skirt", true);
        _skirt = new MeshInstance3D
        {
            Name = "Skirt",
            Mesh = new PlaneMesh { Size = new Vector2(2f, 2f), SubdivideWidth = 12, SubdivideDepth = 12 },
            MaterialOverride = skirtMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = CullMargin,
            Position = new Vector3(0f, 0.25f, 0f),
            Scale = new Vector3(radius * 1.6f, 1f, radius * 1.6f),
        };
        AddChild(_skirt);

        // The cloud at the top: a few dark lumps the funnel grows out of, so the column reads from above.
        var cloudMesh = new SphereMesh
        {
            Radius = 1f,
            Height = 2f,
            RadialSegments = 20,
            Rings = 10,
            Material = new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.21f, 0.21f), Roughness = 1f },
        };
        _cloud = new Node3D { Name = "Cloud", Position = new Vector3(0f, Height * 0.95f, 0f) };
        foreach ((float x, float z, float size) in CloudLumps)
        {
            _cloud.AddChild(new MeshInstance3D
            {
                Mesh = cloudMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                ExtraCullMargin = CullMargin,
                Position = new Vector3(x * radius, 0f, z * radius),
                Scale = new Vector3(radius * size, 0.7f * size, radius * size),
            });
        }

        AddChild(_cloud);

        _dust = Art.Fire.Dust();
        _debris = Art.Fire.Debris();
        ((ParticleProcessMaterial)_debris.ProcessMaterial).EmissionRingRadius = radius * 0.8f;
        AddChild(_dust);
        AddChild(_debris);
        Visible = false;
    }

    public override void _Process(double delta)
    {
        TornadoSystem tornado = _simulation.Tornado;
        if (tornado.Active != _shown)
        {
            _shown = tornado.Active;
            Visible = _shown;
            _dust.Emitting = _shown;
            _debris.Emitting = _shown;
        }

        if (!_shown)
        {
            return;
        }

        (float x, float z) = tornado.Position;
        Position = new Vector3(x, _picker.HeightAt(x, z), z);

        // A slow sway of a few degrees: the funnel leans and turns, so it reads as moving air from above.
        _clock += (float)delta;
        _funnel.Rotation = new Vector3(Mathf.Sin(_clock * 0.9f) * 0.06f, 0f, Mathf.Cos(_clock * 0.7f) * 0.06f);
    }
}
