using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Fire, smoke, dust and debris (task 13.4), all particles. The emitters are
/// built once and then reused by the views: a burning building or tree only
/// changes its <see cref="GpuParticles3D.AmountRatio"/> and its position.
/// </summary>
public static class Fire
{
    /// <summary>Flame frames in the sheet: the particles cycle through them, so the tongues flicker.</summary>
    private const int FlameFrames = 4;
    private const int FrameWidth = 48;
    private const int FrameHeight = 96;

    private static QuadMesh? _puff;
    private static QuadMesh? _flame;
    private static BoxMesh? _chip;

    /// <summary>
    /// Flames over a building or a tree: tongues of flame, yellow-white at the root, orange, then
    /// red and dark at the tips, flickering through the frames of the sheet. Drawn with alpha
    /// (not light), so they stay orange on bright snow.
    /// </summary>
    public static GpuParticles3D Flames(float size = 1f)
    {
        _flame ??= CreateFlameQuad();
        var fade = new Gradient
        {
            Offsets = [0f, 0.55f, 1f],
            Colors = [new Color(1f, 1f, 1f, 1f), new Color(1f, 0.9f, 0.75f, 0.9f), new Color(0.6f, 0.3f, 0.2f, 0f)],
        };
        return Emitter(
            26,
            0.9,
            _flame,
            new ParticleProcessMaterial
            {
                Direction = new Vector3(0f, 1f, 0f),
                Spread = 10f,
                InitialVelocityMin = 0.7f * size,
                InitialVelocityMax = 1.3f * size,
                Gravity = new Vector3(0f, 0.8f, 0f),
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(0.9f * size, 0.2f, 0.9f * size),
                ScaleMin = 0.7f,
                ScaleMax = 1.2f,
                ScaleCurve = SizeCurve(0.6f, 1f, 0.3f),
                ColorRamp = new GradientTexture1D { Gradient = fade },
                AnimSpeedMin = 2f,
                AnimSpeedMax = 4f,
                AnimOffsetMin = 0f,
                AnimOffsetMax = 1f,
                AngleMin = -12f,
                AngleMax = 12f,
            });
    }

    /// <summary>Smoke rising from a fire: a dark, thick column of grey that climbs, spreads a little and fades.</summary>
    public static GpuParticles3D Smoke() => Plume(new Color(0.11f, 0.10f, 0.10f), amount: 36, lifetime: 5f, size: 2.4f, velocity: 1.4f, spread: 6f);

    /// <summary>Dust thrown up around a tornado's foot: grey-brown, low and wide.</summary>
    public static GpuParticles3D Dust() => Plume(new Color(0.40f, 0.36f, 0.31f), amount: 40, lifetime: 2.2, size: 1.8f, velocity: 2.4f);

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

    private static GpuParticles3D Plume(Color tint, int amount, double lifetime, float size, float velocity, float spread = 14f)
    {
        QuadMesh puff = _puff ??= CreateQuad(Colors.White, 1f, BaseMaterial3D.BlendModeEnum.Mix);
        var fade = new Gradient
        {
            Offsets = [0f, 0.15f, 0.6f, 1f],
            Colors = [WithAlpha(tint, 0f), WithAlpha(tint, 0.6f), WithAlpha(tint, 0.4f), WithAlpha(tint, 0f)],
        };
        return Emitter(
            amount,
            lifetime,
            puff,
            new ParticleProcessMaterial
            {
                Direction = new Vector3(0.2f, 1f, 0.1f),
                Spread = spread,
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

    /// <summary>The flame sheet: <see cref="FlameFrames"/> tongues side by side, each one a little different.</summary>
    private static QuadMesh CreateFlameQuad()
    {
        var image = Image.CreateEmpty(FrameWidth * FlameFrames, FrameHeight, false, Image.Format.Rgba8);
        for (int frame = 0; frame < FlameFrames; frame++)
        {
            for (int y = 0; y < FrameHeight; y++)
            {
                for (int x = 0; x < FrameWidth; x++)
                {
                    image.SetPixel((frame * FrameWidth) + x, y, FlamePixel(frame, x, y));
                }
            }
        }

        var material = new StandardMaterial3D
        {
            AlbedoTexture = ImageTexture.CreateFromImage(image),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true,
            DisableReceiveShadows = true,
            ParticlesAnimHFrames = FlameFrames,
            ParticlesAnimVFrames = 1,
            ParticlesAnimLoop = true,
        };
        return new QuadMesh { Size = new Vector2(0.8f, 1.3f), Material = material };
    }

    /// <summary>
    /// One pixel of a tongue of flame: a shape that is full at the root and narrows to a flickering tip,
    /// yellow-white at the root, orange, then red and dark; the edges redden and fade.
    /// </summary>
    private static Color FlamePixel(int frame, int x, int y)
    {
        float u = ((x + 0.5f) / FrameWidth * 2f) - 1f; // -1 to 1 across the tongue
        float v = 1f - ((y + 0.5f) / FrameHeight);      // 0 at the root, 1 at the tip

        // The half-width is round near the root and closes in a blunt, uneven tip; the wobble differs from frame to frame.
        float wobble = (0.16f * MathF.Sin((v * 9f) + (frame * 1.9f) + (u * 2f))) + (0.3f * (CellNoise(x / 5, y / 10, frame) - 0.5f));
        float half = Math.Clamp(0.8f * MathF.Pow(1f - v, 0.5f) * (1f + wobble), 0.02f, 1f);
        float soft = Math.Clamp((half - MathF.Abs(u)) / 0.3f, 0f, 1f);
        float alpha = soft * Math.Clamp(v / 0.08f, 0f, 1f) * (1f - Math.Clamp((v - 0.8f) / 0.2f, 0f, 1f) * 0.6f);
        if (alpha <= 0f)
        {
            return new Color(1f, 1f, 1f, 0f);
        }

        // Hot and white-yellow in the middle at the root, orange outside, red and dark at the tip and the rim.
        Color hot = new(1f, 0.97f, 0.78f);
        Color orange = new(1f, 0.5f, 0.1f);
        Color tip = new(0.5f, 0.1f, 0.04f);
        Color colour = v < 0.45f ? hot.Lerp(orange, v / 0.45f) : orange.Lerp(tip, Math.Clamp((v - 0.45f) / 0.55f, 0f, 1f));
        float rim = Math.Clamp(MathF.Abs(u) / half, 0f, 1f);
        colour = colour.Lerp(tip, rim * rim * 0.45f);
        float core = 1f - Math.Clamp(rim * 1.5f, 0f, 1f);
        colour = colour.Lerp(hot, core * (1f - v) * 0.6f);
        return new Color(colour.R, colour.G, colour.B, alpha);
    }

    /// <summary>A repeatable pseudo-random value in 0 to 1 for a cell of the flame sheet (no System.Random: the art is the same every run).</summary>
    private static float CellNoise(int x, int y, int salt)
    {
        unchecked
        {
            int h = (x * 374761393) + (y * 668265263) + (salt * 982451653);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0xFFFF) / 65535f;
        }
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
