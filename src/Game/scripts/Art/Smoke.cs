using Godot;

namespace Emberfold.Game.Art;

/// <summary>Chimney smoke: a slow plume of soft puffs that rise, drift, swell and fade.</summary>
public static class Smoke
{
    private static ParticleProcessMaterial? _process;
    private static QuadMesh? _puff;

    public static GpuParticles3D Create()
    {
        _process ??= CreateProcess();
        _puff ??= CreatePuff();
        return new GpuParticles3D
        {
            Amount = 14,
            Lifetime = 5.5,
            Preprocess = 5.5,
            ProcessMaterial = _process,
            DrawPass1 = _puff,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-3f, -0.5f, -3f), new Vector3(6f, 7f, 6f)),
            Emitting = false,
        };
    }

    private static ParticleProcessMaterial CreateProcess()
    {
        var scale = new Curve();
        scale.AddPoint(new Vector2(0f, 0.35f));
        scale.AddPoint(new Vector2(1f, 1f));
        var fade = new Gradient
        {
            Offsets = [0f, 0.15f, 0.6f, 1f],
            Colors = [new Color(0.8f, 0.8f, 0.8f, 0f), new Color(0.82f, 0.82f, 0.82f, 0.36f), new Color(0.9f, 0.9f, 0.9f, 0.2f), new Color(1f, 1f, 1f, 0f)],
        };
        return new ParticleProcessMaterial
        {
            Direction = new Vector3(0.25f, 1f, 0.1f),
            Spread = 9f,
            InitialVelocityMin = 0.45f,
            InitialVelocityMax = 0.7f,
            Gravity = new Vector3(0.12f, 0.04f, 0.05f),
            ScaleMin = 0.9f,
            ScaleMax = 1.5f,
            ScaleCurve = new CurveTexture { Curve = scale },
            ColorRamp = new GradientTexture1D { Gradient = fade },
            AngleMin = 0f,
            AngleMax = 360f,
        };
    }

    private static QuadMesh CreatePuff()
    {
        var gradient = new Gradient { Offsets = [0f, 0.55f, 1f], Colors = [new Color(1f, 1f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.35f), new Color(1f, 1f, 1f, 0f)] };
        var texture = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
        };
        var material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true,
            DisableReceiveShadows = true,
        };
        return new QuadMesh { Size = new Vector2(0.62f, 0.62f), Material = material };
    }
}
