using Godot;

namespace Emberfold.Game.Audio;

/// <summary>Every sound the game plays.</summary>
public enum Sound
{
    Chop,
    Pick,
    Hammer,
    Anvil,
    Gather,
    Reap,
    Click,
    Place,
    Error,
    Notice,
    Splash,
    WindSoft,
    WindCold,
    Birds,
    Crickets,
    Crackle,
    Roar,
    Alarm,
}

/// <summary>
/// The game's sounds, synthesised in code at start-up (like the textures):
/// no audio files and nothing to license. Mono, 16-bit, 22 050 Hz. The
/// ambience beds are seamless loops.
/// </summary>
public static class SoundLibrary
{
    public const int Rate = 22050;

    private const float LoopSeconds = 12f;

    private static AudioStreamWav?[]? _streams;

    public static AudioStreamWav Get(Sound sound)
    {
        _streams ??= new AudioStreamWav?[Enum.GetValues<Sound>().Length];
        return _streams[(int)sound] ??= Build(sound);
    }

    private static AudioStreamWav Build(Sound sound)
    {
        var random = new Random(1000 + (int)sound);
        float[] samples = sound switch
        {
            Sound.Chop => Chop(random),
            Sound.Pick => Pick(random),
            Sound.Hammer => Hammer(random),
            Sound.Anvil => Anvil(),
            Sound.Gather => Rustle(random, 0.45f, 1800f, 0.35f),
            Sound.Reap => Swish(random),
            Sound.Click => Click(),
            Sound.Place => Place(random),
            Sound.Error => ErrorTone(),
            Sound.Notice => Bell(),
            Sound.Splash => Splash(random),
            Sound.WindSoft => Wind(random, 260f, 0.55f, 0.12f),
            Sound.WindCold => Wind(random, 900f, 0.75f, 0.2f),
            Sound.Birds => Birds(random),
            Sound.Crickets => Crickets(random),
            Sound.Crackle => Crackle(random),
            Sound.Roar => Roar(random),
            Sound.Alarm => Alarm(),
            _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, "No synthesis for this sound."),
        };

        bool loop = sound is Sound.WindSoft or Sound.WindCold or Sound.Birds or Sound.Crickets or Sound.Crackle or Sound.Roar;
        return ToStream(samples, loop);
    }

    // --- Work -----------------------------------------------------------------------

    private static float[] Chop(Random random)
    {
        // A dull blow into wood: a low knock and a short burst of splintering noise.
        float[] s = Buffer(0.32f);
        var low = new OnePole(900f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float body = MathF.Sin(MathF.Tau * (115f - (t * 120f)) * t) * Decay(t, 0.07f);
            float crack = low.Low(Noise(random)) * Decay(t, 0.03f);
            s[i] = (body * 0.8f) + (crack * 1.3f);
        }

        return Normalise(s, 0.9f);
    }

    private static float[] Pick(Random random)
    {
        // Iron on stone: a bright click with a short ring, then grit.
        float[] s = Buffer(0.3f);
        var high = new OnePole(3500f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float ring = (MathF.Sin(MathF.Tau * 1870f * t) + (0.6f * MathF.Sin(MathF.Tau * 2930f * t))) * Decay(t, 0.05f);
            float grit = high.High(Noise(random)) * Decay(t, 0.02f);
            s[i] = (ring * 0.5f) + grit;
        }

        return Normalise(s, 0.8f);
    }

    private static float[] Hammer(Random random)
    {
        // A mallet on a timber: a hollow knock.
        float[] s = Buffer(0.16f);
        var low = new OnePole(1500f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float knock = (MathF.Sin(MathF.Tau * 330f * t) + (0.5f * MathF.Sin(MathF.Tau * 710f * t))) * Decay(t, 0.025f);
            s[i] = knock + (low.Low(Noise(random)) * Decay(t, 0.01f) * 0.8f);
        }

        return Normalise(s, 0.8f);
    }

    private static float[] Anvil()
    {
        // Hammer on an anvil: inharmonic partials that ring for a while.
        float[] s = Buffer(0.9f);
        (float F, float A, float D)[] partials = [(1040f, 1f, 0.35f), (2690f, 0.6f, 0.2f), (4310f, 0.35f, 0.12f), (5880f, 0.2f, 0.08f)];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            foreach ((float f, float a, float d) in partials)
            {
                v += a * MathF.Sin(MathF.Tau * f * t) * Decay(t, d);
            }

            s[i] = v * Attack(t, 0.002f);
        }

        return Normalise(s, 0.7f);
    }

    private static float[] Rustle(Random random, float seconds, float cutoff, float gain)
    {
        // Leaves and stalks: band-limited noise with a few soft swells.
        float[] s = Buffer(seconds);
        var low = new OnePole(cutoff);
        var high = new OnePole(300f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float swell = 0.5f + (0.5f * MathF.Sin(MathF.Tau * 9f * t));
            float envelope = Attack(t, 0.04f) * Fade(t, seconds, 0.12f);
            s[i] = high.High(low.Low(Noise(random))) * swell * envelope;
        }

        return Normalise(s, gain * 2f);
    }

    private static float[] Swish(Random random)
    {
        // A sickle through stalks: noise swept up and back down.
        float[] s = Buffer(0.35f);
        float low = 0f;
        float band = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float cutoff = 600f + (3400f * MathF.Sin(MathF.PI * t / 0.35f));
            float k = 1f - MathF.Exp(-MathF.Tau * cutoff / Rate);
            float n = Noise(random);
            low += k * (n - low);
            band += 0.5f * (low - band);
            s[i] = (low - band) * MathF.Sin(MathF.PI * t / 0.35f);
        }

        return Normalise(s, 0.7f);
    }

    private static float[] Splash(Random random)
    {
        // A net hitting the water: a soft slap, then bubbling and dripping.
        float[] s = Buffer(0.7f);
        var low = new OnePole(1400f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float slap = low.Low(Noise(random)) * Decay(t, 0.05f) * Attack(t, 0.006f);
            float bubbles = MathF.Sin(MathF.Tau * (700f + (300f * MathF.Sin(MathF.Tau * 23f * t))) * t) * MathF.Max(0f, Noise(random)) * Decay(t, 0.22f) * 0.25f;
            s[i] = slap + bubbles;
        }

        return Normalise(s, 0.6f);
    }

    // --- Interface --------------------------------------------------------------------

    private static float[] Click()
    {
        float[] s = Buffer(0.05f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            s[i] = MathF.Sin(MathF.Tau * 1250f * t) * Decay(t, 0.008f);
        }

        return Normalise(s, 0.5f);
    }

    private static float[] Place(Random random)
    {
        // A wooden thud with a soft wooden-chime answer.
        float[] thud = Hammer(random);
        float[] s = Buffer(0.45f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float chime = t > 0.06f
                ? (MathF.Sin(MathF.Tau * 660f * t) + (0.5f * MathF.Sin(MathF.Tau * 990f * t))) * Decay(t - 0.06f, 0.12f) * 0.4f
                : 0f;
            s[i] = (i < thud.Length ? thud[i] * 0.7f : 0f) + chime;
        }

        return Normalise(s, 0.6f);
    }

    private static float[] ErrorTone()
    {
        // Two short low notes, the second lower.
        float[] s = Buffer(0.3f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float f = t < 0.14f ? 233f : 196f;
            float local = t < 0.14f ? t : t - 0.15f;
            s[i] = local < 0f ? 0f : Triangle(f * t) * Attack(local, 0.005f) * Decay(local, 0.06f);
        }

        return Normalise(s, 0.45f);
    }

    private static float[] Bell()
    {
        // A small handbell, two strokes: a gentle "look here".
        float[] s = Buffer(1.0f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float v = Strike(t, 880f) + (t > 0.18f ? Strike(t - 0.18f, 1174.7f) * 0.8f : 0f);
            s[i] = v;
        }

        return Normalise(s, 0.45f);

        static float Strike(float t, float f) =>
            ((MathF.Sin(MathF.Tau * f * t) * 1f) + (MathF.Sin(MathF.Tau * f * 2.76f * t) * 0.3f)) * Attack(t, 0.003f) * Decay(t, 0.3f);
    }

    // --- Disasters (task 14.2) ----------------------------------------------------------

    private static float[] Alarm()
    {
        // A fire bell: a hard metal clang struck four times, the pitch alternating.
        float[] s = Buffer(2.2f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            for (int stroke = 0; stroke < 4; stroke++)
            {
                float local = t - (stroke * 0.5f);
                if (local >= 0f)
                {
                    v += Clang(local, stroke % 2 == 0 ? 1046f : 880f);
                }
            }

            s[i] = v;
        }

        return Normalise(s, 0.6f);

        static float Clang(float t, float f) =>
            (MathF.Sin(MathF.Tau * f * t) + (0.6f * MathF.Sin(MathF.Tau * f * 2.76f * t)) + (0.35f * MathF.Sin(MathF.Tau * f * 5.4f * t))) * Attack(t, 0.002f) * Decay(t, 0.22f);
    }

    private static float[] Crackle(Random random)
    {
        // A fire heard from nearby: a low roar of noise with sharp pops that crack and die away.
        float[] s = Buffer(LoopSeconds + 1f);
        var low = new OnePole(1800f);
        float pop = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            if (random.NextSingle() < 0.0008f)
            {
                pop = 0.5f + (random.NextSingle() * 0.5f);
            }

            pop *= 0.9995f;
            float roar = low.Low(Noise(random)) * 0.35f;
            s[i] = roar + (Noise(random) * pop);
        }

        return Normalise(Loop(s), 0.5f);
    }

    private static float[] Roar(Random random)
    {
        // A tornado close by: a deep, gusting roar, with a whistle that rises and falls in the gusts.
        float[] s = Buffer(LoopSeconds + 1f);
        float low = 0f;
        float lower = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float gust = 0.6f + (0.4f * MathF.Sin(MathF.Tau * 0.21f * t)) + (0.2f * MathF.Sin((MathF.Tau * 0.57f * t) + 1.1f));
            float k = 1f - MathF.Exp(-MathF.Tau * (180f + (200f * gust)) / Rate);
            low += k * (Noise(random) - low);
            lower += k * 0.5f * (low - lower);
            float whistle = MathF.Sin(MathF.Tau * (300f + (120f * MathF.Sin(MathF.Tau * 0.21f * t))) * t) * 0.08f * gust;
            s[i] = (lower * gust) + whistle;
        }

        return Normalise(Loop(s), 0.7f);
    }

    // --- Ambience (seamless loops) ------------------------------------------------------

    private static float[] Wind(Random random, float cutoff, float gain, float gustRate)
    {
        // Low-passed noise whose loudness and brightness drift in slow gusts.
        float[] s = Buffer(LoopSeconds + 1f);
        float low = 0f;
        float lower = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float gust = 0.55f + (0.3f * MathF.Sin(MathF.Tau * gustRate * t)) + (0.15f * MathF.Sin(MathF.Tau * gustRate * 2.7f * t + 1.3f));
            float k = 1f - MathF.Exp(-MathF.Tau * cutoff * (0.6f + (0.8f * gust)) / Rate);
            low += k * (Noise(random) - low);
            lower += k * 0.5f * (low - lower);
            s[i] = lower * gust;
        }

        return Normalise(Loop(s), gain);
    }

    private static float[] Birds(Random random)
    {
        // Songbirds at a distance: short falling and rising chirps in little phrases.
        float[] s = Buffer(LoopSeconds + 1f);
        float t0 = 0.3f;
        while (t0 < LoopSeconds)
        {
            int notes = 2 + random.Next(5);
            float pitch = 2600f + (random.NextSingle() * 2400f);
            float sweep = (random.NextSingle() - 0.5f) * 3000f;
            float level = 0.3f + (random.NextSingle() * 0.7f);
            for (int n = 0; n < notes; n++)
            {
                float length = 0.05f + (random.NextSingle() * 0.07f);
                Chirp(s, t0, length, pitch * (1f + (n % 2 * 0.08f)), sweep, level);
                t0 += length + 0.03f + (random.NextSingle() * 0.08f);
            }

            t0 += 0.4f + (random.NextSingle() * 1.6f);
        }

        return Normalise(Loop(s), 0.35f);
    }

    private static float[] Crickets(Random random)
    {
        // Late summer and early autumn: a soft, steady trill.
        float[] s = Buffer(LoopSeconds + 1f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float pulses = MathF.Max(0f, MathF.Sin(MathF.Tau * 28f * t));
            float bursts = MathF.Max(0f, MathF.Sin((MathF.Tau * 0.9f * t) + (0.6f * MathF.Sin(MathF.Tau * 0.13f * t))));
            s[i] = MathF.Sin(MathF.Tau * 4300f * t) * pulses * bursts * (0.8f + (0.2f * Noise(random)));
        }

        return Normalise(Loop(s), 0.12f);
    }

    private static void Chirp(float[] s, float start, float length, float pitch, float sweep, float level)
    {
        int from = (int)(start * Rate);
        int count = (int)(length * Rate);
        float phase = 0f;
        for (int i = 0; i < count && from + i < s.Length; i++)
        {
            float u = i / (float)count;
            float f = pitch + (sweep * u);
            phase += MathF.Tau * f / Rate;
            s[from + i] += MathF.Sin(phase) * MathF.Sin(MathF.PI * u) * level;
        }
    }

    // --- Helpers -----------------------------------------------------------------------------

    private static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];

    private static float Noise(Random random) => (random.NextSingle() * 2f) - 1f;

    private static float Decay(float t, float time) => t < 0f ? 0f : MathF.Exp(-t / time);

    private static float Attack(float t, float time) => Math.Clamp(t / time, 0f, 1f);

    private static float Fade(float t, float length, float time) => Math.Clamp((length - t) / time, 0f, 1f);

    private static float Triangle(float cycles)
    {
        float x = cycles - MathF.Floor(cycles);
        return (4f * MathF.Abs(x - 0.5f)) - 1f;
    }

    /// <summary>Makes a seamless loop: the extra second at the end is cross-faded into the start.</summary>
    private static float[] Loop(float[] s)
    {
        int length = (int)(LoopSeconds * Rate);
        int overlap = s.Length - length;
        var loop = new float[length];
        Array.Copy(s, loop, length);
        for (int i = 0; i < overlap; i++)
        {
            float w = i / (float)overlap;
            loop[i] = (loop[i] * w) + (s[length + i] * (1f - w));
        }

        return loop;
    }

    private static float[] Normalise(float[] s, float peak)
    {
        float max = 1e-6f;
        foreach (float v in s)
        {
            max = MathF.Max(max, MathF.Abs(v));
        }

        float gain = peak / max;
        for (int i = 0; i < s.Length; i++)
        {
            s[i] *= gain;
        }

        return s;
    }

    private static AudioStreamWav ToStream(float[] samples, bool loop)
    {
        byte[] data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
            data[i * 2] = (byte)(v & 0xFF);
            data[(i * 2) + 1] = (byte)((v >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = Rate,
            Stereo = false,
            Data = data,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
            LoopBegin = 0,
            LoopEnd = loop ? samples.Length : 0,
        };
    }

    /// <summary>A one-pole filter: low-pass, or high-pass as the input minus the low-pass.</summary>
    private sealed class OnePole(float cutoff)
    {
        private readonly float _k = 1f - MathF.Exp(-MathF.Tau * cutoff / Rate);
        private float _state;

        public float Low(float x)
        {
            _state += _k * (x - _state);
            return _state;
        }

        public float High(float x) => x - Low(x);
    }
}
