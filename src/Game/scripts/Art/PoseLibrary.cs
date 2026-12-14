using System.Runtime.CompilerServices;
using Godot;

namespace Emberfold.Game.Art;

/// <summary>Every movement a person can make: one row of the pose texture each.</summary>
public enum PoseClip
{
    Walk,
    WalkChest,
    WalkShoulder,
    WalkBucket,
    Stand,
    StandChest,
    StandShoulder,
    StandBucket,
    Chop,
    Pick,
    Hammer,
    Anvil,
    Gather,
    Sow,
    Milk,
    Reap,
    Cast,
    Aim,
    Handwork,
    WalkSack,
    StandSack,
}

/// <summary>How a load is carried, which decides what the arms do.</summary>
public enum Load
{
    None,

    /// <summary>Held against the chest with both hands: stone, iron.</summary>
    Chest,

    /// <summary>On the right shoulder, steadied by that hand: logs.</summary>
    Shoulder,

    /// <summary>Hanging from the right hand: a bucket.</summary>
    Bucket,

    /// <summary>Slung down the back, its neck held over the right shoulder.</summary>
    Sack,
}

/// <summary>
/// The channels of a pose, in the order of the texels of the pose texture.
/// Positive means: thigh forward, knee bent, arm forward and up, elbow bent,
/// hands towards the middle, leaning forward, chest turned or leaning to the
/// right, looking down.
/// </summary>
public enum Joint
{
    HipL,
    KneeL,
    HipR,
    KneeR,
    ShoulderL,
    ElbowL,
    ShoulderR,
    ElbowR,
    InL,
    InR,
    WristL,
    WristR,
    Lean,
    Twist,
    Sway,
    RootY,
    HeadPitch,
    HeadYaw,
    RootZ,
    RootX,
}

/// <summary>One instant of a body: a value per <see cref="Joint"/>, angles in radians.</summary>
[InlineArray(PoseLibrary.Channels)]
public struct Pose
{
    private float _value;
}

/// <summary>
/// The movements of people (tasks 28.3 and 28.4), written as keyframes per
/// joint and sampled into a texture that <c>person.gdshader</c> reads. A clip
/// runs from phase 0 to 1 and round again. For work, phase 0 is the moment the
/// stroke lands, which is when its sound plays (<see cref="Audio.WorkRhythm"/>).
/// </summary>
public static class PoseLibrary
{
    public const int Channels = 20;

    /// <summary>Samples per clip; the texture repeats the first at the end so it can be filtered.</summary>
    public const int Samples = 48;

    private const int Texels = Channels / 4;
    private const int Columns = Texels * (Samples + 1);

    public static readonly int ClipCount = (int)PoseClip.StandSack + 1;

    private static float[]? _baked;
    private static ImageTexture? _texture;

    private static float[] Baked => _baked ??= Bake();

    public static PoseClip ClipOf(WorkMotion motion, HeldTool tool) => motion switch
    {
        WorkMotion.Chop => PoseClip.Chop,
        WorkMotion.Pick => PoseClip.Pick,
        WorkMotion.Hammer => PoseClip.Hammer,
        WorkMotion.Anvil => PoseClip.Anvil,
        WorkMotion.Gather when tool == HeldTool.SeedBag => PoseClip.Sow,
        WorkMotion.Gather when tool == HeldTool.Pail => PoseClip.Milk,
        WorkMotion.Gather => PoseClip.Gather,
        WorkMotion.Reap => PoseClip.Reap,
        WorkMotion.Cast => PoseClip.Cast,
        WorkMotion.Aim => PoseClip.Aim,
        WorkMotion.Handwork => PoseClip.Handwork,
        _ => PoseClip.Stand,
    };

    public static PoseClip Walking(Load load) => load switch
    {
        Load.Chest => PoseClip.WalkChest,
        Load.Shoulder => PoseClip.WalkShoulder,
        Load.Bucket => PoseClip.WalkBucket,
        Load.Sack => PoseClip.WalkSack,
        _ => PoseClip.Walk,
    };

    public static PoseClip Standing(Load load) => load switch
    {
        Load.Chest => PoseClip.StandChest,
        Load.Shoulder => PoseClip.StandShoulder,
        Load.Bucket => PoseClip.StandBucket,
        Load.Sack => PoseClip.StandSack,
        _ => PoseClip.Stand,
    };

    /// <summary>The pose of a clip at a phase (0..1), as the shader reads it.</summary>
    public static Pose Sample(PoseClip clip, float phase)
    {
        float[] data = Baked;
        float at = (phase - MathF.Floor(phase)) * Samples;
        int low = Math.Min((int)at, Samples - 1);
        float t = at - low;
        var pose = default(Pose);
        for (int channel = 0; channel < Channels; channel++)
        {
            int x = ((channel / 4) * (Samples + 1)) + low;
            int o = ((((int)clip * Columns) + x) * 4) + (channel % 4);
            pose[channel] = data[o] + ((data[o + 4] - data[o]) * t);
        }

        return pose;
    }

    /// <summary>Part of the way from one pose to another: <paramref name="weight"/> 1 is all of the second.</summary>
    public static Pose Blend(in Pose from, in Pose to, float weight)
    {
        var pose = default(Pose);
        for (int channel = 0; channel < Channels; channel++)
        {
            pose[channel] = from[channel] + ((to[channel] - from[channel]) * weight);
        }

        return pose;
    }

    /// <summary>The texture <c>person.gdshader</c> samples: a row per clip.</summary>
    public static ImageTexture Texture()
    {
        if (_texture is not null)
        {
            return _texture;
        }

        float[] data = Baked;
        Image image = Image.CreateEmpty(Columns, ClipCount, false, Image.Format.Rgbah);
        for (int y = 0; y < ClipCount; y++)
        {
            for (int x = 0; x < Columns; x++)
            {
                int o = ((y * Columns) + x) * 4;
                image.SetPixel(x, y, new Color(data[o], data[o + 1], data[o + 2], data[o + 3]));
            }
        }

        _texture = ImageTexture.CreateFromImage(image);
        return _texture;
    }

    private static float[] Bake()
    {
        var data = new float[Columns * ClipCount * 4];
        for (int c = 0; c < ClipCount; c++)
        {
            Clip clip = Define((PoseClip)c);
            for (int s = 0; s <= Samples; s++)
            {
                float phase = (s % Samples) / (float)Samples;
                var pose = default(Pose);
                for (int channel = 0; channel < Channels; channel++)
                {
                    var joint = (Joint)channel;
                    float value = clip.Evaluate(joint, phase);
                    pose[channel] = joint is Joint.RootX or Joint.RootY or Joint.RootZ ? value : Mathf.DegToRad(value);
                }

                // The body drops or rises so that the lower foot stays on the ground.
                pose[(int)Joint.RootY] -= PersonRig.LowestSole(pose);
                for (int channel = 0; channel < Channels; channel++)
                {
                    int x = ((channel / 4) * (Samples + 1)) + s;
                    data[(((c * Columns) + x) * 4) + (channel % 4)] = pose[channel];
                }
            }
        }

        return data;
    }

    /// <summary>How a key is reached from the one before it.</summary>
    private enum Ease
    {
        /// <summary>A curve through the keys, without overshooting them.</summary>
        Smooth,

        /// <summary>Speeding up all the way: a blow.</summary>
        In,

        /// <summary>Quick at first, settling: a recoil, a throw's follow-through.</summary>
        Out,
    }

    private readonly record struct Key(float At, float Value, Ease Ease = Ease.Smooth)
    {
        public static implicit operator Key((float At, float Value) key) => new(key.At, key.Value);

        public static implicit operator Key((float At, float Value, Ease Ease) key) => new(key.At, key.Value, key.Ease);
    }

    /// <summary>The keys of one movement, joint by joint (degrees, or units for the root).</summary>
    private sealed class Clip
    {
        private readonly Key[]?[] _keys = new Key[]?[Channels];

        /// <summary>Keys of a joint, in order of phase.</summary>
        public Clip Set(Joint joint, params Key[] keys)
        {
            _keys[(int)joint] = keys;
            return this;
        }

        public Clip Hold(Joint joint, float value) => Set(joint, (0f, value));

        /// <summary>The same on both sides.</summary>
        public Clip Both(Joint left, Joint right, params Key[] keys) => Set(left, keys).Set(right, keys);

        /// <summary>The other side does the same, <paramref name="later"/> of a cycle behind, shifted by <paramref name="add"/>.</summary>
        public Clip Echo(Joint from, Joint to, float later, float add = 0f)
        {
            Key[] keys = _keys[(int)from]!;
            var copy = new Key[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                float at = keys[i].At + later;
                copy[i] = keys[i] with { At = at - MathF.Floor(at), Value = keys[i].Value + add };
            }

            Array.Sort(copy, static (a, b) => a.At.CompareTo(b.At));
            return Set(to, copy);
        }

        public Clip Copy()
        {
            var copy = new Clip();
            Array.Copy(_keys, copy._keys, _keys.Length);
            return copy;
        }

        public float Evaluate(Joint joint, float phase)
        {
            Key[]? keys = _keys[(int)joint];
            if (keys is null)
            {
                return 0f;
            }

            int count = keys.Length;
            if (count == 1)
            {
                return keys[0].Value;
            }

            int to = 0;
            while (to < count && keys[to].At <= phase)
            {
                to++;
            }

            int from = (to + count - 1) % count;
            to %= count;
            float span = Gap(keys[from].At, keys[to].At);
            float t = Gap(keys[from].At, phase);
            if (keys[from].At == phase)
            {
                return keys[from].Value;
            }

            float u = t / span;
            float a = keys[from].Value;
            float b = keys[to].Value;
            switch (keys[to].Ease)
            {
                case Ease.In:
                    return a + ((b - a) * u * u);
                case Ease.Out:
                    return a + ((b - a) * (1f - ((1f - u) * (1f - u) * (1f - u))));
                default:
                    float m0 = Slope(keys, from) * span;
                    float m1 = Slope(keys, to) * span;
                    float u2 = u * u;
                    float u3 = u2 * u;
                    return (((2f * u3) - (3f * u2) + 1f) * a) + ((u3 - (2f * u2) + u) * m0)
                        + (((-2f * u3) + (3f * u2)) * b) + ((u3 - u2) * m1);
            }
        }

        /// <summary>Phase from one key to the next, going forwards round the cycle.</summary>
        private static float Gap(float from, float to)
        {
            float gap = to - from;
            return gap < 0f ? gap + 1f : gap;
        }

        /// <summary>Speed through a key: none at a turning point, so nothing overshoots.</summary>
        private static float Slope(Key[] keys, int index)
        {
            int count = keys.Length;
            Key before = keys[(index + count - 1) % count];
            Key here = keys[index];
            Key after = keys[(index + 1) % count];
            float arriving = (here.Value - before.Value) / Math.Max(1e-3f, Gap(before.At, here.At));
            float leaving = (after.Value - here.Value) / Math.Max(1e-3f, Gap(here.At, after.At));
            return arriving * leaving <= 0f ? 0f : 2f * arriving * leaving / (arriving + leaving);
        }
    }

    private static Clip Define(PoseClip clip) => clip switch
    {
        PoseClip.Walk => Walk(),
        PoseClip.WalkChest => AgainstChest(Walk()).Hold(Joint.Lean, -4f),
        PoseClip.WalkShoulder => OnShoulder(Walk()),
        PoseClip.WalkBucket => WithBucket(Walk()),
        PoseClip.Stand => Stand(),
        PoseClip.StandChest => AgainstChest(Stand()).Hold(Joint.Lean, -5f),
        PoseClip.StandShoulder => OnShoulder(Stand()),
        PoseClip.StandBucket => WithBucket(Stand()),
        PoseClip.WalkSack => WithSack(Walk()).Set(Joint.Lean, (0f, 15f), (0.25f, 12.5f), (0.5f, 15f), (0.75f, 12.5f)),
        PoseClip.StandSack => WithSack(Stand()).Hold(Joint.Lean, 10f),
        PoseClip.Chop => Chop(),
        PoseClip.Pick => PickSwing(),
        PoseClip.Hammer => HammerStrokes(),
        PoseClip.Anvil => AnvilStrokes(),
        PoseClip.Gather => Gather(),
        PoseClip.Sow => Sow(),
        PoseClip.Milk => Milk(),
        PoseClip.Reap => Reap(),
        PoseClip.Cast => Cast(),
        PoseClip.Aim => Aim(),
        _ => Handwork(),
    };

    // Phase 0 is the right heel touching the ground.
    private static Clip Walk() => new Clip()
        .Set(Joint.HipR, (0f, 30f), (0.12f, 22f), (0.30f, 3f), (0.50f, -21f), (0.62f, -13f), (0.74f, 10f), (0.88f, 32f))
        .Set(Joint.KneeR, (0f, 6f), (0.12f, 18f), (0.30f, 4f), (0.47f, 8f), (0.62f, 44f), (0.74f, 66f), (0.88f, 24f))
        .Echo(Joint.HipR, Joint.HipL, 0.5f)
        .Echo(Joint.KneeR, Joint.KneeL, 0.5f)
        .Set(Joint.ShoulderR, (0f, -22f), (0.25f, -1f), (0.5f, 23f), (0.75f, 1f))
        .Set(Joint.ElbowR, (0f, 10f), (0.25f, 14f), (0.56f, 30f), (0.75f, 18f))
        .Echo(Joint.ShoulderR, Joint.ShoulderL, 0.5f)
        .Echo(Joint.ElbowR, Joint.ElbowL, 0.5f)
        .Both(Joint.InL, Joint.InR, (0f, -3f))
        .Set(Joint.Lean, (0f, 7f), (0.25f, 4.5f), (0.5f, 7f), (0.75f, 4.5f))
        .Set(Joint.Twist, (0f, 8f), (0.5f, -8f))
        .Set(Joint.Sway, (0.28f, 2.8f), (0.78f, -2.8f))
        .Set(Joint.RootX, (0.28f, 0.017f), (0.78f, -0.017f))
        .Set(Joint.HeadPitch, (0f, -3f), (0.25f, -5f), (0.5f, -3f), (0.75f, -5f))
        .Set(Joint.HeadYaw, (0f, -6f), (0.5f, 6f));

    // Eight seconds: the weight goes from one leg to the other, four breaths, a look around.
    private static Clip Stand() => new Clip()
        .Set(Joint.Sway, (0f, -3.2f), (0.42f, -3.2f), (0.55f, 3.2f), (0.90f, 3.2f))
        .Set(Joint.RootX, (0f, -0.026f), (0.42f, -0.026f), (0.55f, 0.026f), (0.90f, 0.026f))
        .Set(Joint.HipL, (0f, 1f), (0.42f, 1f), (0.55f, 7f), (0.90f, 7f))
        .Set(Joint.KneeL, (0f, 2f), (0.42f, 2f), (0.55f, 18f), (0.90f, 18f))
        .Set(Joint.HipR, (0f, 7f), (0.42f, 7f), (0.55f, 1f), (0.90f, 1f))
        .Set(Joint.KneeR, (0f, 18f), (0.42f, 18f), (0.55f, 2f), (0.90f, 2f))
        .Set(Joint.Lean, (0f, 1f), (0.125f, 3f), (0.25f, 1f), (0.375f, 3f), (0.5f, 1f), (0.625f, 3f), (0.75f, 1f), (0.875f, 3f))
        .Both(Joint.ShoulderL, Joint.ShoulderR, (0f, 3f), (0.25f, 6f), (0.5f, 2f), (0.75f, 6f))
        .Both(Joint.ElbowL, Joint.ElbowR, (0f, 12f), (0.3f, 19f), (0.6f, 10f), (0.8f, 17f))
        .Both(Joint.InL, Joint.InR, (0f, -3f), (0.25f, -5f), (0.5f, -3f), (0.75f, -5f))
        .Set(Joint.HeadYaw, (0f, 0f), (0.14f, 0f), (0.22f, 26f), (0.36f, 26f), (0.45f, 0f), (0.60f, 0f), (0.68f, -22f), (0.78f, -22f), (0.87f, 0f))
        .Set(Joint.HeadPitch, (0f, 0f), (0.25f, 6f), (0.5f, -3f), (0.75f, 4f));

    private static Clip AgainstChest(Clip below) => below.Copy()
        .Both(Joint.ShoulderL, Joint.ShoulderR, (0f, 19f), (0.25f, 22f), (0.5f, 19f), (0.75f, 22f))
        .Both(Joint.ElbowL, Joint.ElbowR, (0f, 62f), (0.25f, 58f), (0.5f, 62f), (0.75f, 58f))
        .Both(Joint.InL, Joint.InR, (0f, 11f))
        .Both(Joint.WristL, Joint.WristR, (0f, 12f))
        .Hold(Joint.HeadPitch, 3f);

    private static Clip OnShoulder(Clip below) => below.Copy()
        .Set(Joint.ShoulderR, (0f, 56f), (0.25f, 60f), (0.5f, 56f), (0.75f, 60f))
        .Hold(Joint.ElbowR, 126f)
        .Hold(Joint.InR, 5f)
        .Hold(Joint.Sway, -3.5f)
        .Hold(Joint.HeadYaw, -7f)
        .Hold(Joint.HeadPitch, 4f);

    // Bent forward under it, the fist at the chest.
    private static Clip WithSack(Clip below) => below.Copy()
        .Set(Joint.ShoulderR, (0f, 15f), (0.25f, 18f), (0.5f, 15f), (0.75f, 18f))
        .Hold(Joint.ElbowR, 120f)
        .Hold(Joint.InR, 5f)
        .Hold(Joint.Sway, -2f)
        .Hold(Joint.HeadPitch, -6f);

    private static Clip WithBucket(Clip below) => below.Copy()
        .Hold(Joint.ShoulderR, 3f)
        .Hold(Joint.ElbowR, 6f)
        .Hold(Joint.InR, -9f)
        .Hold(Joint.Sway, -5f);

    // Both hands on the axe: hauled out of the wood, up over the shoulder, a held breath, down.
    private static Clip Chop() => new Clip()
        .Set(Joint.ShoulderR, (0f, 72f, Ease.In), (0.07f, 77f, Ease.Out), (0.22f, 66f), (0.52f, 112f), (0.74f, 150f, Ease.Out), (0.83f, 156f))
        .Echo(Joint.ShoulderR, Joint.ShoulderL, 0f, -4f)
        .Set(Joint.ElbowR, (0f, 12f, Ease.In), (0.07f, 16f), (0.22f, 34f), (0.55f, 70f), (0.76f, 94f), (0.86f, 86f))
        .Echo(Joint.ElbowR, Joint.ElbowL, 0f, 7f)
        .Both(Joint.InL, Joint.InR, (0f, 26f), (0.5f, 24f), (0.8f, 18f))
        .Set(Joint.WristR, (0f, 20f, Ease.In), (0.1f, 14f), (0.3f, 0f), (0.78f, -35f), (0.90f, -30f))
        .Set(Joint.Lean, (0f, 30f, Ease.In), (0.08f, 27f), (0.24f, 20f), (0.60f, -3f), (0.76f, -12f), (0.86f, -5f))
        .Set(Joint.Twist, (0f, -9f, Ease.In), (0.3f, -2f), (0.72f, 20f), (0.84f, 15f))
        .Set(Joint.HipL, (0f, 24f, Ease.In), (0.3f, 20f), (0.75f, 14f))
        .Set(Joint.KneeL, (0f, 30f, Ease.In), (0.3f, 20f), (0.75f, 9f), (0.87f, 15f))
        .Set(Joint.HipR, (0f, -15f), (0.75f, -10f))
        .Set(Joint.KneeR, (0f, 12f), (0.75f, 22f))
        .Set(Joint.RootZ, (0f, 0.05f, Ease.In), (0.3f, 0.02f), (0.75f, -0.04f))
        .Set(Joint.HeadPitch, (0f, 16f), (0.3f, 12f), (0.76f, 2f))
        .Set(Joint.HeadYaw, (0f, 6f), (0.72f, -14f));

    // Heavier and lower than the axe: it sticks, is worked loose, and goes right up.
    private static Clip PickSwing() => new Clip()
        .Set(Joint.ShoulderR, (0f, 73f, Ease.In), (0.08f, 78f, Ease.Out), (0.19f, 68f), (0.27f, 73f), (0.58f, 112f), (0.78f, 155f, Ease.Out), (0.86f, 160f))
        .Echo(Joint.ShoulderR, Joint.ShoulderL, 0f, -4f)
        .Set(Joint.ElbowR, (0f, 8f, Ease.In), (0.28f, 26f), (0.60f, 62f), (0.82f, 72f))
        .Echo(Joint.ElbowR, Joint.ElbowL, 0f, 8f)
        .Both(Joint.InL, Joint.InR, (0f, 26f), (0.5f, 24f), (0.82f, 18f))
        .Set(Joint.WristR, (0f, 24f, Ease.In), (0.25f, 8f), (0.80f, -26f))
        .Set(Joint.Lean, (0f, 46f, Ease.In), (0.09f, 44f), (0.20f, 40f), (0.28f, 44f), (0.62f, 4f), (0.79f, -9f), (0.88f, 0f))
        .Set(Joint.Twist, (0f, -5f, Ease.In), (0.75f, 12f))
        .Set(Joint.HipL, (0f, 34f, Ease.In), (0.35f, 28f), (0.80f, 20f))
        .Set(Joint.KneeL, (0f, 48f, Ease.In), (0.35f, 38f), (0.80f, 16f))
        .Set(Joint.HipR, (0f, -4f, Ease.In), (0.80f, -10f))
        .Set(Joint.KneeR, (0f, 38f, Ease.In), (0.35f, 30f), (0.80f, 14f))
        .Set(Joint.RootZ, (0f, 0.02f, Ease.In), (0.80f, -0.04f))
        .Set(Joint.HeadPitch, (0f, 8f), (0.62f, 10f), (0.80f, -6f));

    // Short quick blows at waist height, crouched over the work; the left hand steadies it.
    private static Clip HammerStrokes() => new Clip()
        .Set(Joint.ShoulderR, (0f, 61f, Ease.In), (0.14f, 68f, Ease.Out), (0.56f, 98f), (0.72f, 102f))
        .Set(Joint.ElbowR, (0f, 28f, Ease.In), (0.14f, 44f, Ease.Out), (0.56f, 104f), (0.76f, 108f))
        .Set(Joint.WristR, (0f, 18f, Ease.In), (0.16f, 0f), (0.62f, -26f))
        .Hold(Joint.InR, 8f)
        .Set(Joint.ShoulderL, (0f, 58f), (0.12f, 55f), (0.5f, 57f))
        .Set(Joint.ElbowL, (0f, 36f), (0.12f, 42f), (0.5f, 38f))
        .Hold(Joint.InL, 16f)
        .Set(Joint.Lean, (0f, 27f, Ease.In), (0.16f, 24f), (0.62f, 19f))
        .Set(Joint.Twist, (0f, -7f, Ease.In), (0.64f, 9f))
        .Hold(Joint.HipL, 34f)
        .Set(Joint.KneeL, (0f, 52f), (0.5f, 46f))
        .Hold(Joint.HipR, -2f)
        .Set(Joint.KneeR, (0f, 34f), (0.5f, 28f))
        .Set(Joint.HeadPitch, (0f, 18f), (0.5f, 14f));

    // The smith: a big blow, the hammer's bounce off the anvil, and up again.
    private static Clip AnvilStrokes() => new Clip()
        .Set(Joint.ShoulderR, (0f, 60f, Ease.In), (0.10f, 76f, Ease.Out), (0.20f, 62f, Ease.In), (0.62f, 128f, Ease.Out), (0.76f, 133f))
        .Set(Joint.ElbowR, (0f, 30f, Ease.In), (0.10f, 56f, Ease.Out), (0.20f, 40f, Ease.In), (0.64f, 96f))
        .Set(Joint.WristR, (0f, 20f, Ease.In), (0.10f, -2f), (0.20f, 14f), (0.70f, -28f))
        .Hold(Joint.InR, 6f)
        .Set(Joint.ShoulderL, (0f, 55f), (0.1f, 52f), (0.5f, 55f))
        .Set(Joint.ElbowL, (0f, 36f), (0.1f, 44f), (0.3f, 38f))
        .Hold(Joint.InL, 16f)
        .Set(Joint.Lean, (0f, 20f, Ease.In), (0.10f, 16f), (0.64f, 3f))
        .Set(Joint.Twist, (0f, -9f, Ease.In), (0.66f, 17f))
        .Hold(Joint.HipL, 15f)
        .Set(Joint.KneeL, (0f, 22f), (0.6f, 10f))
        .Hold(Joint.HipR, -12f)
        .Set(Joint.KneeR, (0f, 8f), (0.6f, 14f))
        .Set(Joint.HeadPitch, (0f, 18f), (0.6f, 8f));

    // Down on one knee: the right hand plucks, the left takes it to the basket.
    private static Clip Gather() => new Clip()
        .Set(Joint.HipL, (0f, 78f), (0.5f, 74f))
        .Set(Joint.KneeL, (0f, 108f), (0.5f, 104f))
        .Set(Joint.HipR, (0f, 18f), (0.5f, 14f))
        .Set(Joint.KneeR, (0f, 108f), (0.5f, 104f))
        .Hold(Joint.RootZ, -0.06f)
        .Set(Joint.Lean, (0f, 34f), (0.25f, 42f), (0.55f, 30f), (0.8f, 36f))
        .Set(Joint.ShoulderR, (0f, 66f), (0.22f, 86f), (0.34f, 82f), (0.55f, 48f), (0.72f, 44f))
        .Set(Joint.ElbowR, (0f, 36f), (0.22f, 12f), (0.34f, 30f), (0.55f, 82f), (0.75f, 62f))
        .Set(Joint.WristR, (0.2f, -18f), (0.32f, 24f), (0.7f, 0f))
        .Set(Joint.InR, (0f, 8f), (0.55f, 20f))
        .Set(Joint.ShoulderL, (0f, 40f), (0.3f, 52f), (0.55f, 70f), (0.78f, 50f))
        .Set(Joint.ElbowL, (0f, 70f), (0.3f, 40f), (0.6f, 16f), (0.8f, 46f))
        .Set(Joint.InL, (0f, 10f), (0.3f, 4f), (0.62f, -16f))
        .Set(Joint.Twist, (0.25f, -9f), (0.65f, 12f))
        .Set(Joint.Sway, (0.25f, 2f), (0.65f, -3f))
        .Set(Joint.HeadPitch, (0f, 18f), (0.3f, 26f), (0.65f, 14f))
        .Set(Joint.HeadYaw, (0.2f, 8f), (0.65f, -18f));

    // Walking the furrow in place: a handful from the bag at the hip, thrown in a wide arc.
    private static Clip Sow() => new Clip()
        .Set(Joint.ShoulderR, (0f, 66f, Ease.Out), (0.18f, 40f), (0.45f, 30f), (0.64f, 24f), (0.82f, 46f))
        .Set(Joint.ElbowR, (0f, 12f, Ease.Out), (0.18f, 30f), (0.45f, 82f), (0.66f, 62f), (0.82f, 34f))
        .Set(Joint.InR, (0f, -18f), (0.18f, -30f), (0.45f, 34f), (0.64f, 24f), (0.82f, -6f))
        .Set(Joint.WristR, (0f, 26f, Ease.Out), (0.3f, 0f), (0.8f, -24f))
        .Hold(Joint.ShoulderL, 16f)
        .Set(Joint.ElbowL, (0f, 70f), (0.45f, 78f))
        .Hold(Joint.InL, 6f)
        .Set(Joint.Twist, (0f, 14f), (0.2f, 24f), (0.5f, -18f), (0.82f, -2f, Ease.In))
        .Set(Joint.Lean, (0f, 12f), (0.45f, 7f))
        .Set(Joint.HipL, (0f, 16f), (0.5f, 8f))
        .Set(Joint.KneeL, (0f, 18f), (0.5f, 6f))
        .Set(Joint.HipR, (0f, -8f), (0.5f, -3f))
        .Set(Joint.KneeR, (0f, 6f), (0.5f, 14f))
        .Set(Joint.Sway, (0f, -3f), (0.5f, 3f))
        .Set(Joint.RootX, (0f, -0.02f), (0.5f, 0.02f))
        .Set(Joint.HeadYaw, (0.15f, 20f), (0.55f, -16f))
        .Set(Joint.HeadPitch, (0f, 6f), (0.5f, 14f));

    // Squatting by the pail, the hands pulling in turns.
    private static Clip Milk() => new Clip()
        .Hold(Joint.HipL, 82f)
        .Hold(Joint.KneeL, 114f)
        .Hold(Joint.HipR, 66f)
        .Hold(Joint.KneeR, 112f)
        .Hold(Joint.RootZ, -0.09f)
        .Set(Joint.Lean, (0f, 34f), (0.25f, 37f), (0.5f, 34f), (0.75f, 37f))
        .Set(Joint.ShoulderR, (0f, 76f), (0.5f, 66f))
        .Set(Joint.ElbowR, (0f, 30f), (0.5f, 62f))
        .Set(Joint.WristR, (0f, 14f), (0.5f, -10f))
        .Echo(Joint.ShoulderR, Joint.ShoulderL, 0.5f)
        .Echo(Joint.ElbowR, Joint.ElbowL, 0.5f)
        .Echo(Joint.WristR, Joint.WristL, 0.5f)
        .Both(Joint.InL, Joint.InR, (0f, 10f))
        .Set(Joint.Sway, (0f, 2f), (0.5f, -2f))
        .Set(Joint.HeadPitch, (0f, 12f), (0.6f, 18f));

    // The scythe swings from the right round to the left: fast through the crop, slow back.
    private static Clip Reap() => new Clip()
        .Set(Joint.Twist, (0f, 0f), (0.18f, -38f, Ease.Out), (0.52f, -4f), (0.82f, 38f))
        .Set(Joint.RootX, (0f, 0f), (0.18f, -0.045f), (0.82f, 0.045f))
        .Set(Joint.Sway, (0f, 0f), (0.18f, -5f), (0.82f, 5f))
        .Set(Joint.Lean, (0f, 34f), (0.3f, 28f), (0.82f, 26f))
        .Set(Joint.ShoulderR, (0f, 70f), (0.18f, 64f), (0.55f, 58f), (0.82f, 66f))
        .Set(Joint.ElbowR, (0f, 14f), (0.18f, 24f), (0.82f, 26f))
        .Set(Joint.ShoulderL, (0f, 66f), (0.18f, 60f), (0.55f, 56f), (0.82f, 70f))
        .Set(Joint.ElbowL, (0f, 30f), (0.18f, 44f), (0.82f, 22f))
        .Hold(Joint.InR, 14f)
        .Hold(Joint.InL, 28f)
        .Hold(Joint.WristR, 6f)
        .Set(Joint.HipL, (0f, 20f), (0.18f, 24f), (0.82f, 14f))
        .Set(Joint.KneeL, (0f, 28f), (0.18f, 38f), (0.82f, 18f))
        .Set(Joint.HipR, (0f, -10f), (0.18f, -12f), (0.82f, -4f))
        .Set(Joint.KneeR, (0f, 22f), (0.18f, 14f), (0.82f, 34f))
        .Set(Joint.HeadPitch, (0f, 14f))
        .Set(Joint.HeadYaw, (0f, 0f), (0.18f, 12f), (0.82f, -12f));

    // The line has just landed: wait, feel for a bite, then draw back and cast again.
    private static Clip Cast() => new Clip()
        .Set(Joint.ShoulderR, (0f, 62f, Ease.In), (0.12f, 50f), (0.28f, 56f), (0.36f, 51f), (0.55f, 55f), (0.82f, 146f, Ease.Out), (0.89f, 150f))
        .Set(Joint.ElbowR, (0f, 16f, Ease.In), (0.25f, 40f), (0.55f, 40f), (0.82f, 92f), (0.92f, 64f))
        .Set(Joint.WristR, (0f, 12f, Ease.In), (0.2f, 0f), (0.55f, 0f), (0.82f, -32f))
        .Hold(Joint.InR, 10f)
        .Set(Joint.ShoulderL, (0f, 40f), (0.3f, 34f), (0.55f, 36f), (0.82f, 92f), (0.92f, 60f))
        .Set(Joint.ElbowL, (0f, 56f), (0.55f, 62f), (0.82f, 84f))
        .Hold(Joint.InL, 22f)
        .Set(Joint.Lean, (0f, 16f, Ease.In), (0.2f, 5f), (0.55f, 4f), (0.83f, -10f))
        .Set(Joint.Twist, (0f, -6f, Ease.In), (0.5f, 0f), (0.83f, 24f))
        .Set(Joint.HipL, (0f, 20f, Ease.In), (0.5f, 14f), (0.83f, 10f))
        .Set(Joint.KneeL, (0f, 24f, Ease.In), (0.5f, 10f), (0.83f, 5f))
        .Set(Joint.HipR, (0f, -12f), (0.83f, -8f))
        .Set(Joint.KneeR, (0f, 8f), (0.83f, 24f))
        .Set(Joint.RootZ, (0f, 0.05f, Ease.In), (0.5f, 0.01f), (0.83f, -0.045f))
        .Set(Joint.HeadPitch, (0f, 6f), (0.5f, 8f), (0.83f, -8f))
        .Set(Joint.HeadYaw, (0f, 0f), (0.3f, 8f), (0.83f, -16f));

    // The archer stands side on: raise, draw to the cheek, hold the breath, loose as the cycle wraps.
    private static Clip Aim() => new Clip()
        .Set(Joint.ShoulderL, (0f, 92f), (0.05f, 84f), (0.26f, 50f), (0.55f, 90f), (0.80f, 92f))
        .Set(Joint.ElbowL, (0f, 2f), (0.26f, 18f), (0.55f, 4f))
        .Set(Joint.InL, (0f, -30f), (0.26f, -14f), (0.55f, -30f))
        .Set(Joint.ShoulderR, (0f, 96f), (0.08f, 70f), (0.30f, 58f), (0.74f, 94f, Ease.Out), (0.97f, 95f))
        .Set(Joint.ElbowR, (0f, 138f, Ease.Out), (0.14f, 70f), (0.30f, 40f), (0.74f, 148f, Ease.Out), (0.97f, 152f))
        .Set(Joint.InR, (0f, 4f), (0.30f, 26f), (0.74f, 22f))
        .Set(Joint.Twist, (0f, 34f), (0.26f, 18f), (0.55f, 34f))
        .Set(Joint.Lean, (0f, -3f), (0.26f, 5f), (0.6f, -3f))
        .Hold(Joint.HipL, 18f)
        .Set(Joint.KneeL, (0f, 12f), (0.3f, 18f), (0.7f, 10f))
        .Hold(Joint.HipR, -15f)
        .Hold(Joint.KneeR, 8f)
        .Set(Joint.HeadYaw, (0f, -30f), (0.26f, -14f), (0.55f, -30f))
        .Set(Joint.HeadPitch, (0f, 2f), (0.26f, 10f), (0.6f, 3f));

    // At the bench: the hands work round each other, a little unevenly, head bent to it.
    private static Clip Handwork() => new Clip()
        .Set(Joint.ShoulderR, (0f, 34f), (0.22f, 46f), (0.45f, 36f), (0.7f, 28f))
        .Set(Joint.ElbowR, (0f, 80f), (0.25f, 68f), (0.5f, 90f), (0.75f, 76f))
        .Set(Joint.WristR, (0f, 10f), (0.2f, -14f), (0.4f, 12f), (0.65f, -10f), (0.85f, 6f))
        .Echo(Joint.ShoulderR, Joint.ShoulderL, 0.37f)
        .Echo(Joint.ElbowR, Joint.ElbowL, 0.37f)
        .Echo(Joint.WristR, Joint.WristL, 0.53f)
        .Both(Joint.InL, Joint.InR, (0f, 13f), (0.5f, 17f))
        .Set(Joint.Lean, (0f, 10f), (0.3f, 13f), (0.65f, 9f))
        .Set(Joint.Twist, (0.2f, -5f), (0.7f, 6f))
        .Set(Joint.Sway, (0f, 1.6f), (0.5f, -1.6f))
        .Hold(Joint.KneeL, 8f)
        .Hold(Joint.HipL, 4f)
        .Set(Joint.HeadPitch, (0f, 22f), (0.4f, 27f), (0.75f, 18f))
        .Set(Joint.HeadYaw, (0.2f, -7f), (0.7f, 9f));
}
