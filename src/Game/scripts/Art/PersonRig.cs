using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// The skeleton of a person (task 28.2): where the joints are on the models,
/// which tag each mesh piece carries, and how a <see cref="Pose"/> moves them.
/// <c>person.gdshader</c> does the same work on the GPU: keep the two alike.
/// Positions are model space: an adult about 1.05 tall, facing +Z, the "right"
/// side at +X.
/// </summary>
public static class PersonRig
{
    // Tags (UV2.y of the meshes): the limb, plus how far down it the piece hangs.
    public const float LeftLeg = 1f;
    public const float RightLeg = 2f;
    public const float LeftArm = 3f;
    public const float RightArm = 4f;

    /// <summary>A long skirt, with no limb: it follows the legs less than a tunic does.</summary>
    public const float Skirt = 0.25f;

    /// <summary>Added to a limb: below the knee or the elbow.</summary>
    public const float Lower = 0.5f;

    /// <summary>Added to a leg: a shoe under a long skirt, which hides the rest of the leg.</summary>
    public const float Shoe = 0.6f;

    /// <summary>Added to an arm: the hand, and what it holds.</summary>
    public const float Hand = 0.75f;

    /// <summary>Rides on the trunk (a bag at the hip).</summary>
    public const float Trunk = 8f;

    /// <summary>Stands on the ground beside the person and never moves.</summary>
    public const float Ground = 9f;

    /// <summary>How much the foot stays level while the shin turns.</summary>
    public const float AnkleLevel = 0.65f;

    /// <summary>Elders lean forward, and lift their head to make up for it.</summary>
    public const float StoopLean = 0.16f;

    private const float HipHeight = 0.52f;
    private const float KneeHeight = 0.29f;
    private const float AnkleHeight = 0.075f;
    private const float ShoulderHalf = 0.15f;
    private const float ShoulderHeight = 0.83f;

    private static readonly Vector3 HipPivot = new(0f, HipHeight, 0f);
    private static readonly Vector3 KneePivot = new(0f, KneeHeight, 0f);
    private static readonly Vector3 AnklePivot = new(0f, AnkleHeight, 0f);
    private static readonly Vector3 ElbowPivot = new(0f, 0.67f, 0.004f);
    private static readonly Vector3 WristPivot = new(0f, 0.54f, 0.03f);

    /// <summary>The whole body's shift: the drop of a bent knee, a step's weight to one side.</summary>
    public static Vector3 Root(in Pose pose) => new(pose[(int)Joint.RootX], pose[(int)Joint.RootY], pose[(int)Joint.RootZ]);

    /// <summary>Lean, sway and twist of the upper body about the hips (without <see cref="Root"/>).</summary>
    private static Transform3D Bend(in Pose pose, float stoop) =>
        new Transform3D(new Basis(Vector3.Up, pose[(int)Joint.Twist]), Vector3.Zero)
        * About(HipPivot, new Basis(Vector3.Back, -pose[(int)Joint.Sway]))
        * About(HipPivot, new Basis(Vector3.Right, pose[(int)Joint.Lean] + stoop));

    /// <summary>Where the trunk carries what rides on it.</summary>
    public static Transform3D Torso(in Pose pose, float stoop = 0f) =>
        new Transform3D(Basis.Identity, Root(pose)) * Bend(pose, stoop);

    /// <summary>Takes a point of the hand (or of what it holds) from the rest pose to <paramref name="pose"/>.</summary>
    public static Transform3D HandOf(in Pose pose, bool right, float stoop = 0f)
    {
        float shoulder = pose[(int)(right ? Joint.ShoulderR : Joint.ShoulderL)];
        float elbow = pose[(int)(right ? Joint.ElbowR : Joint.ElbowL)];
        float inward = pose[(int)(right ? Joint.InR : Joint.InL)];
        float wrist = pose[(int)(right ? Joint.WristR : Joint.WristL)];
        var joint = new Vector3(right ? ShoulderHalf : -ShoulderHalf, ShoulderHeight, 0f);
        return Torso(pose, stoop)
            * About(joint, new Basis(Vector3.Right, -shoulder))
            * About(joint, new Basis(Vector3.Back, right ? -inward : inward))
            * About(ElbowPivot, new Basis(Vector3.Right, -elbow))
            * About(WristPivot, new Basis(Vector3.Right, -wrist));
    }

    /// <summary>
    /// The height of the lowest corner of the soles with the legs as in
    /// <paramref name="pose"/> and the hips at rest: how far the body must drop
    /// (or rise) for a foot to stay on the ground.
    /// </summary>
    public static float LowestSole(in Pose pose)
    {
        float lowest = float.MaxValue;
        for (int leg = 0; leg < 2; leg++)
        {
            float hip = pose[(int)(leg == 0 ? Joint.HipL : Joint.HipR)];
            float knee = pose[(int)(leg == 0 ? Joint.KneeL : Joint.KneeR)];
            Transform3D foot = About(HipPivot, new Basis(Vector3.Right, -hip))
                * About(KneePivot, new Basis(Vector3.Right, knee))
                * About(AnklePivot, new Basis(Vector3.Right, -AnkleLevel * (knee - hip)));
            lowest = Math.Min(lowest, (foot * new Vector3(0f, 0f, -0.045f)).Y);
            lowest = Math.Min(lowest, (foot * new Vector3(0f, 0f, 0.12f)).Y);
        }

        return lowest;
    }

    private static Transform3D About(Vector3 pivot, Basis turn) => new(turn, pivot - (turn * pivot));
}
