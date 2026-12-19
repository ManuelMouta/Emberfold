using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// What <c>person.gdshader</c> needs to draw a person: its material and the
/// four numbers per instance that say what they wear and what they are doing.
/// </summary>
public static class PersonLook
{
    /// <summary>
    /// Clothing colours; a family wears one. Elders wear it faded (index + <see cref="Elder"/>).
    /// The dyes of the time (task 29.3): madder red, woad blue, weld and woad green, weld
    /// yellow, murrey, russet, and undyed grey and fawn wool.
    /// </summary>
    public static readonly Color[] Clothing =
    [
        new(0.60f, 0.25f, 0.19f), new(0.29f, 0.38f, 0.55f), new(0.40f, 0.49f, 0.28f), new(0.70f, 0.58f, 0.30f),
        new(0.48f, 0.25f, 0.31f), new(0.55f, 0.36f, 0.22f), new(0.55f, 0.53f, 0.48f), new(0.70f, 0.62f, 0.48f),
    ];

    public const int Elder = 8;

    private static readonly Color Faded = new(0.62f, 0.6f, 0.56f);

    public static ShaderMaterial Material()
    {
        var palette = new Vector3[2 * Elder];
        for (int i = 0; i < Elder; i++)
        {
            Color fresh = Clothing[i];
            Color faded = fresh.Lerp(Faded, 0.55f);
            palette[i] = new Vector3(fresh.R, fresh.G, fresh.B);
            palette[i + Elder] = new Vector3(faded.R, faded.G, faded.B);
        }

        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/person.gdshader") };
        material.SetShaderParameter("cloth_palette", palette);
        material.SetShaderParameter("poses", PoseLibrary.Texture());
        return material;
    }

    /// <summary>A movement and how far through it, in one number.</summary>
    public static float Pack(PoseClip clip, float phase) => (int)clip + ((phase - MathF.Floor(phase)) * 0.999f);
}
