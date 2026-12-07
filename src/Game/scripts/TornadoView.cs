using Banished2.Sim;
using Banished2.Sim.Disasters;
using Godot;

namespace Banished2.Game;

/// <summary>
/// The tornado (task 13.4): a dusty funnel that turns on the spot, with dust and
/// debris thrown up round its foot, at the place the simulation says it is.
/// Hidden while no tornado is on the map.
/// </summary>
public partial class TornadoView : Node3D
{
    /// <summary>How tall the funnel stands, in world units (about the height of three houses).</summary>
    private const float Height = 14f;

    private Simulation _simulation = null!;
    private MeshInstance3D _funnel = null!;
    private GpuParticles3D _dust = null!;
    private GpuParticles3D _debris = null!;
    private TerrainPicker _picker = null!;
    private bool _shown;
    private float _clock;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/funnel.gdshader") };
        material.SetShaderParameter("noise_tex", Art.TextureLibrary.Noise);
        _funnel = new MeshInstance3D
        {
            Name = "Funnel",
            Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 1f, Height = 1f, RadialSegments = 24, Rings = 6, CapTop = false, CapBottom = false },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0f, Height * 0.5f, 0f),
            Scale = new Vector3(simulation.Tornado.Radius, Height, simulation.Tornado.Radius),
        };
        AddChild(_funnel);

        _dust = Art.Fire.Dust();
        _debris = Art.Fire.Debris();
        ((ParticleProcessMaterial)_debris.ProcessMaterial).EmissionRingRadius = simulation.Tornado.Radius * 0.8f;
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
