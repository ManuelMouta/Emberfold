using Emberfold.Sim;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Turns the simulation's calendar and weather into the handful of numbers
/// the shaders need (leaf amount, autumn colour, snow, ice). Everything is a
/// smooth function of the position in the year, so seasons change gradually
/// and nothing on the map has to be rebuilt.
/// </summary>
public sealed class SeasonController(Simulation simulation, ShaderMaterial terrain, ShaderMaterial features, ShaderMaterial water)
{
    // Cached names: passing a plain string allocates a new StringName on every call.
    private static readonly StringName AutumnAmount = "autumn_amount";
    private static readonly StringName WinterAmount = "winter_amount";
    private static readonly StringName SnowAmount = "snow_amount";
    private static readonly StringName LeafAmount = "leaf_amount";
    private static readonly StringName IceAmount = "ice_amount";

    private const float SnowFollowRate = 1.5f;
    private const float IceFollowRate = 0.6f;

    private float _snow = -1f;
    private float _ice = -1f;

    /// <summary>Current values, for the debug panel.</summary>
    public (float Leaves, float Autumn, float Winter, float Snow, float Ice) Current { get; private set; }

    /// <summary>Jumps straight to the current targets (after loading or fast-forwarding).</summary>
    public void Snap()
    {
        _snow = -1f;
        _ice = -1f;
        Update(0);
    }

    public void Update(double delta)
    {
        float month = simulation.Clock.YearProgress * 12f;

        float leaves = Leaves(month);
        float autumn = Smooth(6f, 7.6f, month) * (1f - Smooth(9.6f, 10.6f, month));
        float winter = month >= 9f ? Smooth(9f, 10f, month) : 1f - Smooth(0f, 1.2f, month);

        float snowTarget = simulation.Climate.SnowDepth;
        float iceTarget = Math.Clamp((-simulation.Climate.TemperatureC - 2f) / 8f, 0f, 0.7f);
        _snow = _snow < 0f ? snowTarget : Follow(_snow, snowTarget, SnowFollowRate, delta);
        _ice = _ice < 0f ? iceTarget : Follow(_ice, iceTarget, IceFollowRate, delta);

        terrain.SetShaderParameter(AutumnAmount, autumn);
        terrain.SetShaderParameter(WinterAmount, winter);
        terrain.SetShaderParameter(SnowAmount, _snow);
        features.SetShaderParameter(AutumnAmount, autumn);
        features.SetShaderParameter(LeafAmount, leaves);
        features.SetShaderParameter(SnowAmount, _snow);
        water.SetShaderParameter(IceAmount, _ice);
        Art.ArtMaterials.Model.SetShaderParameter(SnowAmount, _snow);

        Current = (leaves, autumn, winter, _snow, _ice);
    }

    /// <summary>
    /// Bare at the start of spring, budding over the first month, full from
    /// late spring to early autumn, falling during the middle of autumn.
    /// </summary>
    private static float Leaves(float month) =>
        month < 7.5f
            ? Mathf.Lerp(0.15f, 1f, Smooth(0f, 1.3f, month))
            : 1f - Smooth(7.5f, 9.3f, month);

    private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(from, to, value);

    private static float Follow(float current, float target, float rate, double delta) =>
        current + ((target - current) * (1f - Mathf.Exp(-rate * (float)delta)));
}
