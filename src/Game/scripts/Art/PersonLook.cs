using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// What <c>person.gdshader</c> needs to draw a person: its material and the
/// four numbers per instance that say what they wear and what they are doing.
/// </summary>
public static class PersonLook
{
    /// <summary>Clothing colours; a family wears one. Elders wear it faded (index + <see cref="Elder"/>).</summary>
    public static readonly Color[] Clothing =
    [
        new(0.55f, 0.27f, 0.20f), new(0.30f, 0.40f, 0.55f), new(0.45f, 0.50f, 0.30f), new(0.62f, 0.52f, 0.33f),
        new(0.40f, 0.30f, 0.45f), new(0.25f, 0.45f, 0.42f), new(0.65f, 0.40f, 0.22f), new(0.50f, 0.48f, 0.45f),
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
