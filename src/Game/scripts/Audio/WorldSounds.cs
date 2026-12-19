using Emberfold.Sim;
using Emberfold.Sim.Disasters;
using Godot;

namespace Emberfold.Game.Audio;

/// <summary>
/// Sounds of the world during a game (task 7.8): the ambience of the season
/// (wind, birds, crickets, the cold wind of winter) and the work of the
/// villagers near the camera (axes, picks, hammers, the anvil, sickles).
/// Disasters (task 14.2): the crackle of fires near the camera and the roar of
/// a tornado on the map, both louder the closer they are.
/// </summary>
/// <remarks>
/// Work sounds use a small pool of positional voices. Each worker strikes on a
/// fixed rhythm per kind of work, from the same clock and offset as the work
/// animation in person.gdshader, so the sound falls on the swing.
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
    private AudioStreamPlayer _crackle = null!;
    private AudioStreamPlayer _roar = null!;
    private float _crackleLevel;
    private float _roarLevel;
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

        // Looping beds that stay playing; their volume follows the disasters (silent until one happens).
        _crackle = new AudioStreamPlayer { Stream = SoundLibrary.Get(Sound.Crackle), Bus = GameAudio.BusName(AudioBus.Effects), VolumeLinear = 0f };
        _roar = new AudioStreamPlayer { Stream = SoundLibrary.Get(Sound.Roar), Bus = GameAudio.BusName(AudioBus.Ambience), VolumeLinear = 0f };
        AddChild(_crackle);
        AddChild(_roar);
        _crackle.Play();
        _roar.Play();
    }

    public override void _Process(double delta)
    {
        UpdateAmbience((float)delta);
        UpdateDisasters((float)delta);
        if (!_runner.Paused)
        {
            UpdateWork();
        }
    }

    /// <summary>
    /// Fire crackle and tornado roar (task 14.2). The crackle is loudest next to the nearest burning building or
    /// tree and grows with how many are alight; the roar is loudest next to the tornado and quiet across the map.
    /// Nothing is allocated: the trees are sampled, not listed.
    /// </summary>
    private void UpdateDisasters(float delta)
    {
        Vector3 ear = _camera.TargetFocus;
        FireSystem fire = _simulation.Fire;
        int trees = fire.BurningTrees;
        int burning = fire.Count + trees;

        float nearest = float.MaxValue;
        for (int i = 0; i < fire.Count; i++)
        {
            (int x, int y, int width, int height) = _simulation.Buildings.RectOf(fire.SlotAt(i));
            nearest = MathF.Min(nearest, DistanceTo(ear, x + (width * 0.5f), y + (height * 0.5f)));
        }

        int gridWidth = _simulation.Grid.Width;
        int stride = Math.Max(1, trees / 16);
        for (int i = 0; i < trees; i += stride)
        {
            int cell = fire.TreeCellAt(i);
            nearest = MathF.Min(nearest, DistanceTo(ear, (cell % gridWidth) + 0.5f, (cell / gridWidth) + 0.5f));
        }

        float crackleTarget = 0f;
        if (burning > 0)
        {
            float close = 1f - Math.Clamp((nearest - 8f) / 70f, 0f, 1f);
            float many = 1f - MathF.Exp(-burning / 5f);
            crackleTarget = close * (0.35f + (0.65f * many)) * 0.8f;
        }

        float roarTarget = 0f;
        TornadoSystem tornado = _simulation.Tornado;
        if (tornado.Active)
        {
            (float x, float z) = tornado.Position;
            float close = 1f - Math.Clamp((DistanceTo(ear, x, z) - 10f) / 120f, 0f, 1f);
            roarTarget = 0.25f + (0.75f * close);
        }

        float follow = 1f - MathF.Exp(-delta * 2f);
        _crackleLevel += (crackleTarget - _crackleLevel) * follow;
        _roarLevel += (roarTarget - _roarLevel) * follow;
        _crackle.VolumeLinear = _crackleLevel;
        _roar.VolumeLinear = _roarLevel;
    }

    private static float DistanceTo(Vector3 ear, float x, float z)
    {
        float dx = ear.X - x;
        float dz = ear.Z - z;
        return MathF.Sqrt((dx * dx) + (dz * dz));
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
        float now = WorkRhythm.Now;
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
            if (motion is WorkMotion.None or WorkMotion.Aim or WorkMotion.Handwork)
            {
                // Quiet work: stalking a deer, sewing, brewing.
                _lastStroke[slot] = 0f; // back at work, the first stroke waits for the swing
                continue;
            }

            // Strike when the swing passes its low point: the same clock as the movement.
            float cycle = MathF.Floor(WorkRhythm.Cycles(motion, slot, now));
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

/// <summary>Rhythm of each kind of work: shared by the sounds and by the movements (PoseLibrary).</summary>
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
        WorkMotion.Aim => 3.2f,
        WorkMotion.Handwork => 1.4f,
        _ => 1.6f,
    };

    /// <summary>
    /// Seconds of work so far: real time that stops while the game is paused,
    /// so a paused worker holds the pose. Advanced by <see cref="VillagerView"/>,
    /// read by the strokes' sounds.
    /// </summary>
    public static float Now { get; set; }

    /// <summary>Per-person offset so a crowd does not work in step.</summary>
    public static float Offset(int slot) => (slot * 0.618034f) % 1f * 3f;

    /// <summary>Some work a little quicker than others: up to 8% either way.</summary>
    public static float Tempo(int slot) => 0.92f + (0.16f * ((slot * 0.754877f) % 1f));

    /// <summary>Strokes this person has made by <paramref name="now"/>; a stroke lands on each whole number.</summary>
    public static float Cycles(WorkMotion motion, int slot, float now) => (now + Offset(slot)) / (Period(motion) * Tempo(slot));

    /// <summary>How far through the stroke (0..1).</summary>
    public static float Phase(WorkMotion motion, int slot, float now)
    {
        float cycles = Cycles(motion, slot, now);
        return cycles - MathF.Floor(cycles);
    }
}
