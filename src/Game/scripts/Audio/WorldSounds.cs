using Banished2.Sim;
using Godot;

namespace Banished2.Game.Audio;

/// <summary>
/// Sounds of the world during a game (task 7.8): the ambience of the season
/// (wind, birds, crickets, the cold wind of winter) and the work of the
/// villagers near the camera (axes, picks, hammers, the anvil, sickles).
/// </summary>
/// <remarks>
/// Work sounds use a small pool of positional voices. Each worker strikes on a
/// fixed rhythm per kind of work, from the same clock and offset as the work
/// animation in villager.gdshader, so the sound falls on the swing.
/// Nothing is allocated per frame.
/// </remarks>
public partial class WorldSounds : Node3D
{
    private const int Voices = 10;
    private const float HearingDistance = 70f;

    private static readonly Sound[] Beds = [Sound.WindSoft, Sound.WindCold, Sound.Birds, Sound.Crickets];

    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private VillagerView _villagers = null!;
    private CameraRig _camera = null!;
    private SeasonController _seasons = null!;
    private readonly AudioStreamPlayer[] _beds = new AudioStreamPlayer[Beds.Length];
    private readonly float[] _bedLevels = new float[Beds.Length];
    private readonly AudioStreamPlayer3D[] _voices = new AudioStreamPlayer3D[Voices];
    private float[] _lastStroke = [];
    private int _nextVoice;
    private readonly Random _random = new(7);

    public void Setup(Simulation simulation, SimRunner runner, VillagerView villagers, CameraRig camera, SeasonController seasons)
    {
        _simulation = simulation;
        _runner = runner;
        _villagers = villagers;
        _camera = camera;
        _seasons = seasons;

        for (int i = 0; i < Beds.Length; i++)
        {
            _beds[i] = new AudioStreamPlayer { Stream = SoundLibrary.Get(Beds[i]), Bus = GameAudio.BusName(AudioBus.Ambience), VolumeLinear = 0f };
            AddChild(_beds[i]);
            _beds[i].Play((float)_random.NextDouble() * 10f);
        }

        for (int i = 0; i < Voices; i++)
        {
            _voices[i] = new AudioStreamPlayer3D
            {
                Bus = GameAudio.BusName(AudioBus.Effects),
                UnitSize = 14f,
                MaxDistance = HearingDistance * 1.3f,
                AttenuationFilterCutoffHz = 9000f,
                PanningStrength = 0.8f,
            };
            AddChild(_voices[i]);
        }
    }

    public override void _Process(double delta)
    {
        UpdateAmbience((float)delta);
        if (!_runner.Paused)
        {
            UpdateWork();
        }
    }

    private void UpdateAmbience(float delta)
    {
        (float leaves, float autumn, float winter, float snow, _) = _seasons.Current;
        float near = 1f - Math.Clamp((_camera.Distance - CameraRig.MinDistance) / 150f, 0f, 1f); // 1 close to the ground
        float green = leaves * (1f - winter);

        // Target loudness of each bed (wind soft, wind cold, birds, crickets).
        Span<float> target = stackalloc float[Beds.Length];
        target[0] = (0.35f + (0.35f * (1f - near))) * (1f - (winter * 0.6f));
        target[1] = Math.Max(winter, snow) * (0.45f + (0.35f * (1f - near)));
        target[2] = green * (1f - autumn) * (0.25f + (0.55f * near));
        target[3] = green * autumn * (1f - winter) * (0.2f + (0.4f * near));
        float follow = 1f - MathF.Exp(-delta * 1.5f);
        for (int i = 0; i < Beds.Length; i++)
        {
            _bedLevels[i] += (target[i] - _bedLevels[i]) * follow;
            _beds[i].VolumeLinear = _bedLevels[i];
        }
    }

    private void UpdateWork()
    {
        Sim.Villagers.VillagerStore store = _simulation.Villagers.Store;
        if (_lastStroke.Length < store.Slots.Capacity)
        {
            Array.Resize(ref _lastStroke, store.Slots.Capacity);
        }

        Vector3 ear = _camera.TargetFocus;
        float now = (float)(Time.GetTicksMsec() / 1000.0);
        float reach = HearingDistance * HearingDistance;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            Vector3 position = _villagers.PositionOf(slot);
            if (position.DistanceSquaredTo(ear) > reach)
            {
                continue;
            }

            WorkMotion motion = WorkMotions.Of(_simulation, slot);
            if (motion == WorkMotion.None)
            {
                _lastStroke[slot] = 0f; // back at work, the first stroke waits for the swing
                continue;
            }

            // Strike when the swing passes its low point: same period and offset as the shader.
            float period = WorkRhythm.Period(motion);
            float cycle = MathF.Floor((now + WorkRhythm.Offset(slot)) / period);
            if (cycle == _lastStroke[slot])
            {
                continue;
            }

            bool first = _lastStroke[slot] == 0f;
            _lastStroke[slot] = cycle;
            if (!first)
            {
                Strike(motion, position);
            }
        }
    }

    private void Strike(WorkMotion motion, Vector3 position)
    {
        AudioStreamPlayer3D voice = _voices[_nextVoice];
        if (voice.Playing)
        {
            return; // all voices busy: skip this stroke rather than cut one off
        }

        _nextVoice = (_nextVoice + 1) % Voices;
        voice.Stream = SoundLibrary.Get(motion switch
        {
            WorkMotion.Chop => Sound.Chop,
            WorkMotion.Pick => Sound.Pick,
            WorkMotion.Anvil => Sound.Anvil,
            WorkMotion.Gather => Sound.Gather,
            WorkMotion.Reap => Sound.Reap,
            WorkMotion.Cast => Sound.Splash,
            _ => Sound.Hammer,
        });
        voice.GlobalPosition = position + new Vector3(0f, 0.8f, 0f);
        voice.PitchScale = 0.9f + (_random.NextSingle() * 0.2f);
        voice.VolumeLinear = motion == WorkMotion.Gather ? 0.6f : 0.85f;
        voice.Play();
    }
}

/// <summary>Rhythm of each kind of work: shared by the sounds and by the animation in villager.gdshader.</summary>
public static class WorkRhythm
{
    /// <summary>Seconds per stroke.</summary>
    public static float Period(WorkMotion motion) => motion switch
    {
        WorkMotion.Chop => 1.1f,
        WorkMotion.Pick => 1.25f,
        WorkMotion.Hammer => 0.55f,
        WorkMotion.Anvil => 0.8f,
        WorkMotion.Reap => 1.2f,
        WorkMotion.Cast => 2.4f,
        _ => 1.6f,
    };

    /// <summary>Per-person offset so a crowd does not work in step.</summary>
    public static float Offset(int slot) => (slot * 0.618034f) % 1f * 3f;
}
