using Godot;

namespace Banished2.Game.Audio;

/// <summary>The mixer buses; the options screen sets their volumes.</summary>
public enum AudioBus
{
    Master,
    Ambience,
    Effects,
    Interface,
}

/// <summary>
/// Buses and the interface sounds. <see cref="Attach"/> once at start-up with a
/// node that lives for the whole run (the menus play sounds too).
/// </summary>
public static class GameAudio
{
    private const int InterfaceVoices = 4;

    private static readonly StringName[] BusNames = ["Master", "Ambience", "Effects", "Interface"];
    private static readonly AudioStreamPlayer[] Voices = new AudioStreamPlayer[InterfaceVoices];
    private static int _next;

    public static StringName BusName(AudioBus bus) => BusNames[(int)bus];

    /// <summary>Creates the buses (once) and the interface voices under <paramref name="host"/>.</summary>
    public static void Attach(Node host)
    {
        for (int bus = 1; bus < BusNames.Length; bus++)
        {
            if (AudioServer.GetBusIndex(BusNames[bus]) < 0)
            {
                AudioServer.AddBus();
                int index = AudioServer.BusCount - 1;
                AudioServer.SetBusName(index, BusNames[bus]);
                AudioServer.SetBusSend(index, BusNames[0]);
            }
        }

        for (int i = 0; i < InterfaceVoices; i++)
        {
            Voices[i] = new AudioStreamPlayer { Name = $"InterfaceVoice{i}", Bus = BusNames[(int)AudioBus.Interface] };
            host.AddChild(Voices[i]);
        }
    }

    /// <summary>Linear volume, 0 to 1.</summary>
    public static void SetVolume(AudioBus bus, float linear)
    {
        int index = AudioServer.GetBusIndex(BusNames[(int)bus]);
        if (index >= 0)
        {
            AudioServer.SetBusVolumeLinear(index, Math.Clamp(linear, 0f, 1f));
            AudioServer.SetBusMute(index, linear <= 0.001f);
        }
    }

    public static float GetVolume(AudioBus bus)
    {
        int index = AudioServer.GetBusIndex(BusNames[(int)bus]);
        return index < 0 ? 1f : AudioServer.GetBusVolumeLinear(index);
    }

    /// <summary>Plays an interface sound (clicks, notices). Safe to call before <see cref="Attach"/>: it is then silent.</summary>
    public static void Play(Sound sound)
    {
        AudioStreamPlayer? voice = Voices[_next];
        if (voice is null || !GodotObject.IsInstanceValid(voice))
        {
            return;
        }

        _next = (_next + 1) % InterfaceVoices;
        voice.Stream = SoundLibrary.Get(sound);
        voice.Play();
    }
}
