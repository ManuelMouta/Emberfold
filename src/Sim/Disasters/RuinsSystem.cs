using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Disasters;

/// <summary>
/// After a disaster the damage is repaired (task 17.2): every building a fire or
/// a tornado destroys leaves a ruin, and the village's builders put a new site on
/// the same spot once the materials are in store (houses first). A ruin that stays
/// blocked or unaffordable for too long is given up. The player can still demolish
/// a rebuilt site like any other.
/// </summary>
/// <remarks>
/// Saved state: the ruins, in the order they appeared.
/// </remarks>
public sealed class RuinsSystem
{
    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly List<Ruin> _ruins = [];

    public RuinsSystem(GameData data, BuildingStore buildings)
    {
        _data = data;
        _buildings = buildings;
    }

    private struct Ruin
    {
        public int Building;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int Rotation;
        public int WaitedDays;
    }

    private RuinsConfig Config => _data.Config.Disasters.Ruins;

    /// <summary>Ruins waiting to be rebuilt.</summary>
    public int Count => _ruins.Count;

    /// <summary>Notes a building about to be destroyed by a disaster.</summary>
    internal void Record(int slot)
    {
        BuildingDef def = _buildings.DefOf(slot);
        if (!def.Buildable || !_buildings.IsComplete(slot) || _ruins.Count >= Config.MaxRuins)
        {
            return;
        }

        (int x, int y, int width, int height) = _buildings.RectOf(slot);
        _ruins.Add(new Ruin { Building = def.Index, X = x, Y = y, Width = width, Height = height, Rotation = _buildings.RotationOf(slot) });
    }

    /// <summary>Daily: puts sites on ruins, houses first, a few at a time.</summary>
    internal void UpdateDay(long tick, EventBuffer events, ConstructionSystem construction)
    {
        if (_ruins.Count == 0)
        {
            return;
        }

        RuinsConfig config = Config;
        int sites = 0;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            sites += _buildings.Slots.IsAlive(b) && !_buildings.IsComplete(b) ? 1 : 0;
        }

        int placed = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < _ruins.Count; i++)
            {
                Ruin ruin = _ruins[i];
                BuildingDef def = _data.Buildings[ruin.Building];
                if (def.IsHouse != (pass == 0))
                {
                    continue;
                }

                bool room = placed < config.PerDay && sites < config.MaxSites;
                if (room && Affordable(def) && _buildings.CheckPlacement(def, ruin.X, ruin.Y, ruin.Width, ruin.Height) == PlacementResult.Ok)
                {
                    int slot = _buildings.Add(def, ruin.X, ruin.Y, ruin.Width, ruin.Height, ruin.Rotation, complete: false).Slot;
                    events.Add(new SimEvent(SimEventType.RuinRebuilt, tick, slot, def.Index));
                    construction.OnPlaced(slot, tick);
                    placed++;
                    sites++;
                    _ruins.RemoveAt(i--);
                    continue;
                }

                ruin.WaitedDays++;
                if (ruin.WaitedDays > config.GiveUpDays)
                {
                    _ruins.RemoveAt(i--);
                }
                else
                {
                    _ruins[i] = ruin;
                }
            }
        }
    }

    /// <summary>The village has every material the building costs.</summary>
    private bool Affordable(BuildingDef def)
    {
        foreach ((string id, int amount) in def.Cost.Items)
        {
            if (_buildings.TotalStock(_data.Resource(id).Index) < amount)
            {
                return false;
            }
        }

        return true;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_ruins.Count);
        foreach (Ruin ruin in _ruins)
        {
            writer.Write(ruin.Building);
            writer.Write(ruin.X);
            writer.Write(ruin.Y);
            writer.Write(ruin.Width);
            writer.Write(ruin.Height);
            writer.Write(ruin.Rotation);
            writer.Write(ruin.WaitedDays);
        }
    }

    internal void Read(BinaryReader reader)
    {
        _ruins.Clear();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            var ruin = new Ruin
            {
                Building = reader.ReadInt32(),
                X = reader.ReadInt32(),
                Y = reader.ReadInt32(),
                Width = reader.ReadInt32(),
                Height = reader.ReadInt32(),
                Rotation = reader.ReadInt32(),
                WaitedDays = reader.ReadInt32(),
            };
            if (ruin.Building < _data.Buildings.Count)
            {
                _ruins.Add(ruin);
            }
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(_ruins.Count);
        foreach (Ruin ruin in _ruins)
        {
            hasher.Add(ruin.Building);
            hasher.Add(ruin.X);
            hasher.Add(ruin.Y);
            hasher.Add(ruin.Width);
            hasher.Add(ruin.Height);
            hasher.Add(ruin.Rotation);
            hasher.Add(ruin.WaitedDays);
        }
    }
}
