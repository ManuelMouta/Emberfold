using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Fire, smoke, dust and debris (task 13.4), all particles. The emitters are
/// built once and then reused by the views: a burning building or tree only
/// changes its <see cref="GpuParticles3D.AmountRatio"/> and its position.
/// </summary>
public static class Fire
{
    private static QuadMesh? _puff;
    private static BoxMesh? _chip;

    /// <summary>Flames over a building or a tree: yellow at the root, red and then dark as they rise.</summary>
    public static GpuParticles3D Flames(float size = 1f)
    {
        QuadMesh flame = CreateQuad(new Color(1f, 0.85f, 0.45f), 0.9f * size, BaseMaterial3D.BlendModeEnum.Add);
        var fade = new Gradient
        {
            Offsets = [0f, 0.3f, 0.7f, 1f],
            Colors = [new Color(1f, 0.95f, 0.6f, 0.95f), new Color(1f, 0.55f, 0.12f, 0.85f), new Color(0.7f, 0.14f, 0.05f, 0.45f), new Color(0.2f, 0.05f, 0.02f, 0f)],
        };
        return Emitter(
            26,
            0.85,
            flame,
            new ParticleProcessMaterial
            {
                Direction = new Vector3(0f, 1f, 0f),
                Spread = 22f,
                InitialVelocityMin = 0.5f * size,
                InitialVelocityMax = 1.1f * size,
                Gravity = new Vector3(0f, 1.4f, 0f),
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(0.9f * size, 0.2f, 0.9f * size),
                ScaleMin = 0.6f,
                ScaleMax = 1.1f,
                ScaleCurve = SizeCurve(0.55f, 1f, 0.25f),
                ColorRamp = new GradientTexture1D { Gradient = fade },
                AngleMin = 0f,
                AngleMax = 360f,
            });
    }

    /// <summary>Smoke rising from a fire: dark grey puffs that spread and fade.</summary>
    public static GpuParticles3D Smoke() => Plume(new Color(0.22f, 0.21f, 0.20f), amount: 16, lifetime: 4.5, size: 1.2f, velocity: 1.1f);

    /// <summary>Dust thrown up around a tornado's foot: pale brown, low and wide.</summary>
    public static GpuParticles3D Dust() => Plume(new Color(0.62f, 0.56f, 0.46f), amount: 40, lifetime: 2.2, size: 1.8f, velocity: 2.4f);

    /// <summary>Planks and stones spun round the foot of a tornado.</summary>
    public static GpuParticles3D Debris()
    {
        BoxMesh chip = _chip ??= new BoxMesh { Size = new Vector3(0.16f, 0.1f, 0.16f), Material = Material(new Color(0.42f, 0.30f, 0.18f)) };
        return Emitter(
            70,
            1.8,
            chip,
            new ParticleProcessMaterial
            {
                Direction = new Vector3(0f, 1f, 0f),
                Spread = 35f,
                InitialVelocityMin = 3f,
                InitialVelocityMax = 6f,
                Gravity = new Vector3(0f, -4f, 0f),
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingRadius = 1f,
                EmissionRingInnerRadius = 0.6f,
                EmissionRingHeight = 0.5f,
                EmissionRingAxis = Vector3.Up,
                OrbitVelocityMin = 1.5f,
                OrbitVelocityMax = 3f,
                AngularVelocityMin = -300f,
                AngularVelocityMax = 300f,
                ScaleMin = 0.6f,
                ScaleMax = 1.4f,
            });
    }

    /// <summary>The soft alpha of a scorch mark (the colour comes from its shader).</summary>
    public static GradientTexture2D ScorchTexture()
    {
        var gradient = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [new Color(1f, 1f, 1f, 0.92f), new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f)] };
        return new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
        };
    }

    private static GpuParticles3D Plume(Color tint, int amount, double lifetime, float size, float velocity)
    {
        QuadMesh puff = _puff ??= CreateQuad(Colors.White, 1f, BaseMaterial3D.BlendModeEnum.Mix);
        var fade = new Gradient
        {
            Offsets = [0f, 0.15f, 0.6f, 1f],
            Colors = [WithAlpha(tint, 0f), WithAlpha(tint, 0.5f), WithAlpha(tint, 0.3f), WithAlpha(tint, 0f)],
        };
        return Emitter(
            amount,
            lifetime,
            puff,
            new ParticleProcessMaterial
            {
                Direction = new Vector3(0.2f, 1f, 0.1f),
                Spread = 14f,
                InitialVelocityMin = 0.4f * velocity,
                InitialVelocityMax = 0.8f * velocity,
                Gravity = new Vector3(0.1f, 0.2f, 0.05f),
                ScaleMin = 0.8f * size,
                ScaleMax = 1.3f * size,
                ScaleCurve = SizeCurve(0.4f, 1f, 1f),
                ColorRamp = new GradientTexture1D { Gradient = fade },
                AngleMin = 0f,
                AngleMax = 360f,
            });
    }

    private static GpuParticles3D Emitter(int amount, double lifetime, Mesh draw, ParticleProcessMaterial process) => new()
    {
        Amount = amount,
        Lifetime = lifetime,
        Preprocess = lifetime,
        ProcessMaterial = process,
        DrawPass1 = draw,
        LocalCoords = true,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        VisibilityAabb = new Aabb(new Vector3(-4f, -1f, -4f), new Vector3(8f, 12f, 8f)),
        Emitting = false,
    };

    private static QuadMesh CreateQuad(Color colour, float size, BaseMaterial3D.BlendModeEnum blend)
    {
        var gradient = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [WithAlpha(colour, 1f), WithAlpha(colour, 0.45f), WithAlpha(colour, 0f)] };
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
            BlendMode = blend,
            VertexColorUseAsAlbedo = true,
            DisableReceiveShadows = true,
        };
        return new QuadMesh { Size = new Vector2(size, size), Material = material };
    }

    private static StandardMaterial3D Material(Color colour) => new()
    {
        AlbedoColor = colour,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
    };

    private static Color WithAlpha(Color colour, float alpha) => new(colour.R, colour.G, colour.B, alpha);

    /// <summary>A size curve: starts at <paramref name="start"/>, peaks at <paramref name="peak"/> halfway, ends at <paramref name="end"/>.</summary>
    private static CurveTexture SizeCurve(float start, float peak, float end)
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, start));
        curve.AddPoint(new Vector2(0.5f, peak));
        curve.AddPoint(new Vector2(1f, end));
        return new CurveTexture { Curve = curve };
    }
}
