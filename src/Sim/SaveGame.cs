using System.IO.Compression;
using System.Text;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

/// <summary>Information shown in the load screen, readable without loading the whole game.</summary>
public sealed record SaveSummary(string VillageName, int Year, int Month, string ClimateId, string DifficultyId, ulong Seed);

/// <summary>
/// Reads and writes save files.
/// </summary>
/// <remarks>
/// <para>
/// Layout: a plain header (magic, version, state hash, summary) followed by a
/// zlib-compressed body with every piece of state and the command log. On load
/// the state hash is recomputed and compared, which detects corruption.
/// </para>
/// <para>
/// The full map is stored (not just the seed) so that saves keep working when
/// the map generator changes. Bump <see cref="Version"/> on any format change.
/// Versions 1 to 6 (Phases 0 to 5, before ages and families) are not supported.
/// Older versions are migrated on load: version 7 gets an empty statistics
/// history (added in 8), versions 7 and 8 get full fish stocks (added in 9),
/// versions before 10 grow wheat everywhere and know their difficulty's seeds,
/// before 11 everyone counts as having eaten every food group on the day of loading,
/// before 12 there are no orchards and the village has its difficulty's saplings,
/// before 13 there are no pastures and the village has its difficulty's livestock,
/// before 14 there are no quarries or mines (and no pits), before 15 no steel tools,
/// before 16 nobody wears a coat, before 17 everyone is fairly content (happiness 70), before 18 no graves and nobody has drunk ale, before 19 nobody has taken herbs, before 20 nobody is ill, before 21 the history has no happiness or health, before 22 there are no vendors, before 23 no trading posts or merchants, before 24 no schooling (and practice was kept in whole units), before 25 the history has no people by stage or inventory, before 26 no nomads, before 27 no disasters (they start switched off), before 28 no tornado, before 29 no blight or livestock sickness (and no years of the same crop counted), before 30 no achievements, before 31 no perishable food (it starts switched off), before 33 no field rests by itself, before 38 the village has not yet been lost (its peak population is what it has on loading), before 39 nobody has been unhappy for a day, before 40 every building is as good as new and nobody is on the way to repair one,
/// and resources and professions added since keep zero amounts and skills.
/// Their state hash is only checked for the current version (the layout of
/// the hashed state changes with the format); a damaged body is still caught by
/// zlib's own checksum, read to the end on every load (F-021, tested on the v12 and v31 reference files).
/// Every supported version has a reference file checked by the compatibility tests.
/// </para>
/// <para>
/// Saving is split in two so the game never stutters: <see cref="Capture"/>
/// copies the state on the game thread (about a millisecond), then
/// <see cref="Snapshot.WriteTo"/> hashes, compresses and writes on any thread.
/// </para>
/// </remarks>
public static class SaveGame
{
    public const int Version = 40;

    /// <summary>Oldest version still loaded (7: before the statistics history).</summary>
    public const int OldestVersion = 7;

    private const uint Magic = 0x56533242; // "B2SV"

    /// <summary>A frozen copy of a game, independent of the live simulation.</summary>
    public sealed class Snapshot
    {
        private readonly byte[] _smallState;
        private readonly GridLayers _layers;
        private readonly StateHasher _partialHash;

        internal Snapshot(byte[] smallState, GridLayers layers, StateHasher partialHash, SaveSummary summary)
        {
            _smallState = smallState;
            _layers = layers;
            _partialHash = partialHash;
            Summary = summary;
        }

        public SaveSummary Summary { get; }

        /// <summary>Writes the complete save file. Safe to call from a background thread.</summary>
        public void WriteTo(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);

            StateHasher hasher = _partialHash;
            _layers.AddTo(ref hasher);

            using (var header = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                header.Write(Magic);
                header.Write(Version);
                header.Write(hasher.Value);
                WriteSummary(header, Summary);
            }

            using var zlib = new ZLibStream(stream, CompressionLevel.Fastest, leaveOpen: true);
            zlib.Write(_smallState);
            _layers.WriteTo(zlib);
        }
    }

    /// <summary>Copies everything needed to save. Call on the thread that runs the simulation.</summary>
    public static Snapshot Capture(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
        {
            NewGameParams parameters = simulation.Params;
            writer.Write(parameters.Map.Seed);
            writer.Write(parameters.Map.Width);
            writer.Write(parameters.Map.Height);
            writer.Write((byte)parameters.Map.Style);
            writer.Write(parameters.ClimateId);
            writer.Write(parameters.DifficultyId);
            writer.Write(parameters.VillageName);
            writer.Write(parameters.Disasters);
            writer.Write(parameters.PerishableFood);
            writer.Write(simulation.StartX);
            writer.Write(simulation.StartY);
            writer.Write(simulation.Clock.Tick);
            writer.Write(simulation.Data.Resources.Count);
            writer.Write(Villagers.VillagerStore.ProfessionKinds);
            simulation.Climate.Write(writer);
            simulation.Ecology.Write(writer);
            simulation.Deer.Write(writer);
            simulation.Fish.Write(writer);
            simulation.Seeds.Write(writer);
            simulation.Buildings.Write(writer);
            simulation.Tasks.Write(writer);
            simulation.Villagers.Write(writer);
            simulation.Commands.WriteLog(writer);
            simulation.Commands.WritePending(writer);
            simulation.Statistics.Write(writer);
            simulation.Trade.Write(writer);
            simulation.Nomads.Write(writer);
            simulation.Fire.Write(writer);
            simulation.Tornado.Write(writer);
            simulation.Blight.Write(writer);
            simulation.Achievements.Write(writer);
            simulation.Spoilage.Write(writer);
            simulation.Ruins.Write(writer);
            simulation.Limits.Write(writer);
            simulation.Unlocks.Write(writer);
            simulation.SkillTree.Write(writer);
            simulation.End.Write(writer);
        }

        var summary = new SaveSummary(
            simulation.Params.VillageName,
            simulation.Clock.Year,
            simulation.Clock.Month,
            simulation.Params.ClimateId,
            simulation.Params.DifficultyId,
            simulation.Params.Map.Seed);

        return new Snapshot(buffer.ToArray(), simulation.Grid.CopyLayers(), simulation.HashSmallState(), summary);
    }

    public static void Save(Simulation simulation, Stream stream) => Capture(simulation).WriteTo(stream);

    /// <summary>Reads only the header of a save file.</summary>
    public static SaveSummary ReadSummary(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        ReadHeader(reader, out _, out _);
        return ReadSummaryBody(reader);
    }

    public static Simulation Load(Stream stream, GameData data)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(data);

        ulong expectedHash;
        int version;
        using (var header = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true))
        {
            ReadHeader(header, out version, out expectedHash);
            ReadSummaryBody(header);
        }

        using var zlib = new ZLibStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var reader = new BinaryReader(zlib, Encoding.UTF8, leaveOpen: true);

        try
        {
            ulong seed = reader.ReadUInt64();
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            var style = (TerrainStyle)reader.ReadByte();
            string climateId = reader.ReadString();
            string difficultyId = reader.ReadString();
            string villageName = reader.ReadString();
            bool disasters = version >= 27 && reader.ReadBoolean();
            bool perishable = version >= 31 && reader.ReadBoolean();
            int startX = reader.ReadInt32();
            int startY = reader.ReadInt32();
            long tick = reader.ReadInt64();
            SaveFormat.Version = version;
            SaveFormat.ResourceCount = version >= 9 ? reader.ReadInt32() : 8;
            SaveFormat.ProfessionKinds = version >= 9 ? reader.ReadInt32() : 8;
            if (SaveFormat.ResourceCount > data.Resources.Count || SaveFormat.ProfessionKinds > Villagers.VillagerStore.ProfessionKinds)
            {
                throw new InvalidDataException("The save was made with resources or professions this version does not know.");
            }

            if (!data.HasClimate(climateId) || !data.HasDifficulty(difficultyId))
            {
                throw new InvalidDataException("The save refers to a climate or difficulty that no longer exists.");
            }

            var parameters = new NewGameParams(new MapGenParams(seed, width, height, style), climateId, difficultyId, villageName, disasters, perishable);
            var grid = new WorldGrid(width, height);
            Simulation simulation = Simulation.Restore(data, parameters, grid, startX, startY);
            simulation.Clock.Tick = tick;
            simulation.Climate.Read(reader);
            simulation.Ecology.Read(reader);
            simulation.Deer.Read(reader);
            if (version >= 9)
            {
                simulation.Fish.Read(reader);
            }

            if (version >= 10)
            {
                simulation.Seeds.Read(reader);
                if (version < 12)
                {
                    simulation.Seeds.StartTreesWith(data.Config, data.Difficulty(difficultyId));
                }

                if (version < 13)
                {
                    simulation.Seeds.StartAnimalsWith(data.Config, data.Difficulty(difficultyId));
                }
            }
            else
            {
                simulation.Seeds.StartWith(data.Config, data.Difficulty(difficultyId));
            }
            simulation.Buildings.Read(reader);
            simulation.Tasks.Read(reader);
            simulation.Villagers.Read(reader);
            simulation.Villagers.SetNow(tick);
            simulation.Commands.ReadLog(reader);
            simulation.Commands.ReadPending(reader);
            if (version >= 8)
            {
                simulation.Statistics.Read(reader);
            }

            if (version >= 23)
            {
                simulation.Trade.Read(reader);
            }

            if (version >= 26)
            {
                simulation.Nomads.Read(reader);
            }

            if (version >= 27)
            {
                simulation.Fire.Read(reader);
            }

            if (version >= 28)
            {
                simulation.Tornado.Read(reader);
            }

            if (version >= 29)
            {
                simulation.Blight.Read(reader);
            }

            if (version >= 30)
            {
                simulation.Achievements.Read(reader);
            }

            if (version >= 31)
            {
                simulation.Spoilage.Read(reader);
            }

            if (version >= 32)
            {
                simulation.Ruins.Read(reader);
            }

            if (version >= 34)
            {
                simulation.Limits.Read(reader);
            }

            if (version >= 35)
            {
                simulation.Unlocks.Read(reader);
            }
            else
            {
                // Saved before the rules (task 21.4): what the village has stays open, and so does what it meets.
                simulation.Unlocks.OpenWhatIsBuilt();
                simulation.Unlocks.UpdateDay(simulation.Villagers.Store.Slots.Count, simulation.Clock.Tick, null);
            }

            if (version >= 36)
            {
                simulation.SkillTree.Read(reader, version);
            }
            else
            {
                // Saved before the tree (task 21.8): the growth so far earns its tokens.
                simulation.SkillTree.UpdateDay(simulation.Villagers.Store.Slots.Count, simulation.Clock.Tick, null);
            }

            if (version >= 38)
            {
                simulation.End.Read(reader);
            }
            else
            {
                // Saved before the end of the game (task 32.1): the village as it is now is its peak.
                simulation.End.StartFrom(simulation.Villagers.Store.Slots.Count);
            }

            grid.GetLayers().ReadFrom(zlib);

            // Reading on to the end makes zlib check the body's own checksum (Adler-32),
            // which catches damage in every version, also those whose hash is not checked.
            if (zlib.ReadByte() != -1)
            {
                throw new InvalidDataException("The save file has data after the end of the game.");
            }

            grid.RecountRoads();
            simulation.Fish.Initialize(grid, fill: version < 9);
            grid.MarkAllChanged();

            if (version == Version && simulation.ComputeStateHash() != expectedHash)
            {
                throw new InvalidDataException("The save file is corrupted (state hash mismatch).");
            }

            return simulation;
        }
        catch (Exception e) when (IsDamage(e))
        {
            throw new InvalidDataException("The save file is truncated or damaged.", e);
        }
    }

    /// <summary>
    /// What reading wrong bytes can throw. Callers only expect
    /// <see cref="InvalidDataException"/> (or an I/O error) from a damaged file.
    /// </summary>
    private static bool IsDamage(Exception e) =>
        e is EndOfStreamException or ArgumentException or FormatException or OverflowException or IndexOutOfRangeException;

    private static void ReadHeader(BinaryReader reader, out int version, out ulong stateHash)
    {
        try
        {
            if (reader.ReadUInt32() != Magic)
            {
                throw new InvalidDataException("Not an Emberfold save file.");
            }

            version = reader.ReadInt32();
            if (version < OldestVersion || version > Version)
            {
                throw new InvalidDataException($"Unsupported save version {version} (expected {OldestVersion} to {Version}).");
            }

            stateHash = reader.ReadUInt64();
        }
        catch (Exception e) when (IsDamage(e))
        {
            throw new InvalidDataException("Not an Emberfold save file.", e);
        }
    }

    private static void WriteSummary(BinaryWriter writer, SaveSummary summary)
    {
        writer.Write(summary.VillageName);
        writer.Write(summary.Year);
        writer.Write(summary.Month);
        writer.Write(summary.ClimateId);
        writer.Write(summary.DifficultyId);
        writer.Write(summary.Seed);
    }

    private static SaveSummary ReadSummaryBody(BinaryReader reader)
    {
        try
        {
            return new SaveSummary(
                reader.ReadString(),
                reader.ReadInt32(),
                reader.ReadInt32(),
                reader.ReadString(),
                reader.ReadString(),
                reader.ReadUInt64());
        }
        catch (Exception e) when (IsDamage(e))
        {
            throw new InvalidDataException("The save file header is damaged.", e);
        }
    }
}

/// <summary>
/// Layout of the save being read, for the parts whose size depends on the
/// game data: how many resources and professions it was written with.
/// </summary>
internal static class SaveFormat
{
    [ThreadStatic]
    private static int _version;

    [ThreadStatic]
    private static int _resourceCount;

    [ThreadStatic]
    private static int _professionKinds;

    public static int Version
    {
        get => _version;
        set => _version = value;
    }

    public static int ResourceCount
    {
        get => _resourceCount;
        set => _resourceCount = value;
    }

    public static int ProfessionKinds
    {
        get => _professionKinds;
        set => _professionKinds = value;
    }
}
