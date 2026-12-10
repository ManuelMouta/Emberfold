using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Disasters;

/// <summary>
/// Crop blight and livestock sickness (task 13.3), once a day. An infested
/// field or orchard loses health every day until this year's crop is dead;
/// the blight jumps to nearby fields with the same crop, and comes more
/// often to a field that grows the same crop year after year. A sick pasture
/// loses animals for some days, and the sickness jumps to nearby pastures
/// with the same animal.
/// </summary>
/// <remarks>
/// State per building slot, with the generation it belongs to, so a building
/// placed in a freed slot starts clean.
/// </remarks>
public sealed class BlightSystem
{
    /// <summary>The difficulty's share of the base chance of starting (task 18.5); nothing here is saved.</summary>
    internal int FrequencyPercent { get; set; } = 100;

    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private Rng _rng;

    /// <summary>Generation + 1 of the building the state belongs to (0: never used).</summary>
    private int[] _generation = [];

    /// <summary>1 while this year's crop is infested.</summary>
    private byte[] _blighted = [];

    /// <summary>Years in a row the field has grown its crop (0: first year).</summary>
    private byte[] _repeatYears = [];

    /// <summary>The crop grown last year (-1: none).</summary>
    private int[] _lastCrop = [];

    /// <summary>Days of sickness left in a pasture.</summary>
    private int[] _sickDays = [];

    public BlightSystem(GameData data, BuildingStore buildings, bool enabled, ulong worldSeed)
    {
        _data = data;
        _buildings = buildings;
        Enabled = enabled;
        _rng = Rng.ForStream(worldSeed, RngStream.Blight);
    }

    public bool Enabled { get; }

    /// <summary>Nothing starts by itself before this tick (task 17.1).</summary>
    private long Grace => _data.Config.Disasters.GraceTicks(_data.Config.Time);

    private BlightConfig Config => _data.Config.Blight;

    public bool IsBlighted(int slot) => Owns(slot) && _blighted[slot] != 0;

    public bool IsSick(int slot) => Owns(slot) && _sickDays[slot] > 0;

    /// <summary>Years in a row a field has grown the same crop.</summary>
    public int RepeatYears(int slot) => Owns(slot) ? _repeatYears[slot] : 0;

    private bool Owns(int slot) => slot < _generation.Length && _generation[slot] == _buildings.Slots.IdOf(slot).Generation + 1;

    /// <summary>Makes sure the slot's state belongs to the building there now.</summary>
    private void Claim(int slot)
    {
        if (_generation.Length <= slot)
        {
            int capacity = Math.Max(64, Math.Max(slot + 1, _generation.Length * 2));
            Array.Resize(ref _generation, capacity);
            Array.Resize(ref _blighted, capacity);
            Array.Resize(ref _repeatYears, capacity);
            Array.Resize(ref _lastCrop, capacity);
            Array.Resize(ref _sickDays, capacity);
        }

        int generation = _buildings.Slots.IdOf(slot).Generation + 1;
        if (_generation[slot] != generation)
        {
            _generation[slot] = generation;
            _blighted[slot] = 0;
            _repeatYears[slot] = 0;
            _lastCrop[slot] = -1;
            _sickDays[slot] = 0;
        }
    }

    /// <summary>
    /// Once a day, after the fields, orchards and pastures have moved on.
    /// The years of the same crop are counted even with disasters off, so
    /// the state does not depend on the option.
    /// </summary>
    internal Progress.SkillTree? Tree { get; set; }

    internal void UpdateDay(long tick, bool startOfYear, EventBuffer events)
    {
        BlightConfig config = Config;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b))
            {
                continue;
            }

            BuildingDef def = _buildings.DefOf(b);
            if (!def.IsField && !def.IsOrchard && !def.IsPasture)
            {
                continue;
            }

            Claim(b);
            if (def.IsPasture)
            {
                UpdatePasture(b, tick, events);
                continue;
            }

            if (startOfYear)
            {
                _blighted[b] = 0;
                if (def.IsField)
                {
                    int crop = _buildings.CropOf(b);
                    _repeatYears[b] = (byte)(crop == _lastCrop[b] && !_buildings.IsFallow(b) ? Math.Min(100, _repeatYears[b] + 1) : 0);
                    _lastCrop[b] = _buildings.IsFallow(b) ? -1 : crop;
                }
            }

            if (!Standing(b))
            {
                _blighted[b] = 0;
                continue;
            }

            if (_blighted[b] == 0)
            {
                long odds = (long)config.ChancePerDay * (100 + (config.RepeatPercent * _repeatYears[b])) / 100;
                if (Enabled && tick >= Grace && _rng.NextInt(100_000) * 100L < odds * FrequencyPercent)
                {
                    Infest(b, tick, events);
                }

                continue;
            }

            // Infested: the crop withers, and the blight jumps to its neighbours.
            int health = Math.Max(0, _buildings.CropHealth(b) - config.DamagePerDay);
            _buildings.SetCrop(b, health == 0 ? CropStage.Done : _buildings.CropStageOf(b), _buildings.CropGrowth(b), _buildings.CropPlanted(b), _buildings.CropHarvested(b), health);
            for (int other = 0; other < _buildings.Slots.HighWater; other++)
            {
                if (other != b && _buildings.Slots.IsAlive(other) && _buildings.IsComplete(other)
                    && _buildings.DefOf(other).IsField == def.IsField && _buildings.DefOf(other).IsOrchard == def.IsOrchard
                    && _buildings.CropOf(other) == _buildings.CropOf(b) && Near(b, other) && Standing(other)
                    && !IsBlighted(other) && _rng.NextInt(100) < config.SpreadPercent)
                {
                    Claim(other);
                    Infest(other, tick, events);
                }
            }
        }
    }

    /// <summary>Sets a field or orchard's crop withering (also used by tests and the tour).</summary>
    internal bool Infest(int slot, long tick, EventBuffer events)
    {
        // Task 21.8: fields that no longer catch blight.
        if (!_buildings.Slots.IsAlive(slot) || !Standing(slot) || (_buildings.DefOf(slot).IsField && Tree?.Of(SkillEffect.NoFieldBlight) > 0))
        {
            return false;
        }

        Claim(slot);
        _blighted[slot] = 1;
        events.Add(new SimEvent(SimEventType.Blight, tick, slot, _buildings.CropOf(slot)));
        return true;
    }

    /// <summary>Makes a pasture's animals sick (also used by tests and the tour).</summary>
    internal bool Sicken(int slot, long tick, EventBuffer events)
    {
        if (!_buildings.Slots.IsAlive(slot) || !_buildings.DefOf(slot).IsPasture || _buildings.AnimalsIn(slot) == 0)
        {
            return false;
        }

        Claim(slot);
        _sickDays[slot] = Config.SickDays;
        events.Add(new SimEvent(SimEventType.LivestockSick, tick, slot, _buildings.CropOf(slot)));
        return true;
    }

    private void UpdatePasture(int pasture, long tick, EventBuffer events)
    {
        BlightConfig config = Config;
        int animals = _buildings.AnimalsIn(pasture);
        if (_sickDays[pasture] == 0)
        {
            if (Enabled && tick >= Grace && animals > 0 && _rng.NextInt(100_000) * 100L < (long)config.SicknessChancePerDay * FrequencyPercent)
            {
                Sicken(pasture, tick, events);
            }

            return;
        }

        _sickDays[pasture]--;
        if (animals > 0)
        {
            int lost = Math.Min(animals, Math.Max(1, animals * config.SickLossPercent / 100));
            _buildings.SetLivestock(pasture, animals - lost, _buildings.BreedingOf(pasture), _buildings.ProductsOf(pasture));
        }

        for (int other = 0; other < _buildings.Slots.HighWater; other++)
        {
            if (other != pasture && _buildings.Slots.IsAlive(other) && _buildings.IsComplete(other) && _buildings.DefOf(other).IsPasture
                && _buildings.CropOf(other) == _buildings.CropOf(pasture) && _buildings.AnimalsIn(other) > 0
                && Near(pasture, other) && !IsSick(other) && _rng.NextInt(100) < config.SpreadPercent)
            {
                Sicken(other, tick, events);
            }
        }
    }

    /// <summary>A crop or fruit standing in the field or on the trees.</summary>
    private bool Standing(int slot)
    {
        CropStage stage = _buildings.CropStageOf(slot);
        return _buildings.DefOf(slot).IsOrchard
            ? stage is CropStage.Growing or CropStage.Ripe
            : _buildings.CropPlanted(slot) > _buildings.CropHarvested(slot) && stage is CropStage.Sowing or CropStage.Growing or CropStage.Ripe;
    }

    private bool Near(int a, int b)
    {
        (int ax, int ay, int aw, int ah) = _buildings.RectOf(a);
        (int bx, int by, int bw, int bh) = _buildings.RectOf(b);
        int gapX = Math.Max(0, Math.Max(bx - (ax + aw), ax - (bx + bw)));
        int gapY = Math.Max(0, Math.Max(by - (ay + ah), ay - (by + bh)));
        return Math.Max(gapX, gapY) <= Config.SpreadRadius;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        int count = _generation.Length;
        writer.Write(count);
        for (int i = 0; i < count; i++)
        {
            writer.Write(_generation[i]);
            writer.Write(_blighted[i]);
            writer.Write(_repeatYears[i]);
            writer.Write(_lastCrop[i]);
            writer.Write(_sickDays[i]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        int count = reader.ReadInt32();
        _generation = new int[count];
        _blighted = new byte[count];
        _repeatYears = new byte[count];
        _lastCrop = new int[count];
        _sickDays = new int[count];
        for (int i = 0; i < count; i++)
        {
            _generation[i] = reader.ReadInt32();
            _blighted[i] = reader.ReadByte();
            _repeatYears[i] = reader.ReadByte();
            _lastCrop[i] = reader.ReadInt32();
            _sickDays[i] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_generation.Length);
        hasher.Add<int>(_generation);
        hasher.Add<byte>(_blighted);
        hasher.Add<byte>(_repeatYears);
        hasher.Add<int>(_lastCrop);
        hasher.Add<int>(_sickDays);
    }
}
