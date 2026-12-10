using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Trade;

namespace Emberfold.Sim;

/// <summary>How many of a resource the traders keep at a trading post (task 11.2).</summary>
public sealed record SetTradeTargetCommand(int Slot, int Generation, int Resource, int Amount) : SimCommand
{
    public override CommandType Type => CommandType.SetTradeTarget;

    internal override void Apply(Simulation simulation)
    {
        if (TradeCommands.Post(simulation, Slot, Generation) && Resource >= 0 && Resource < simulation.Data.Resources.Count
            && simulation.Data.Resources[Resource].TradeValue > 0)
        {
            simulation.Trade.SetTarget(Slot, Resource, Amount);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Resource);
        writer.Write(Amount);
    }

    internal static SetTradeTargetCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>
/// A barter with the merchant at a trading post (task 11.2): goods from the
/// post's stock for lines of the merchant's offer. It goes through only when
/// the merchant takes what is given and its value covers what is taken.
/// </summary>
public sealed record TradeCommand(int Slot, int Generation, int[] GiveResources, int[] GiveAmounts, int[] TakeLines, int[] TakeAmounts) : SimCommand
{
    public int[] GiveAmounts { get; init; } = Paired(GiveResources, GiveAmounts);

    public int[] TakeAmounts { get; init; } = Paired(TakeLines, TakeAmounts);

    public override CommandType Type => CommandType.Trade;

    /// <summary>
    /// Each resource or offer line goes with its amount. A command that cannot
    /// be written to a save must not exist, even one that would be refused.
    /// </summary>
    private static int[] Paired(int[] keys, int[] amounts)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(amounts);
        return keys.Length == amounts.Length && keys.Length <= TradeCommands.MaxPairs
            ? amounts
            : throw new ArgumentException("A barter needs one amount for each resource or offer line.", nameof(amounts));
    }

    internal override void Apply(Simulation simulation)
    {
        if (TradeCommands.Check(simulation, Slot, Generation, GiveResources, GiveAmounts, TakeLines, TakeAmounts) is not null)
        {
            return;
        }

        BuildingStore buildings = simulation.Buildings;
        TradeSystem trade = simulation.Trade;
        long value = 0;
        for (int i = 0; i < GiveResources.Length; i++)
        {
            value += (long)GiveAmounts[i] * simulation.Data.Resources[GiveResources[i]].TradeValue;
            buildings.Withdraw(Slot, GiveResources[i], GiveAmounts[i]);
        }

        simulation.Achievements.AddTraded(value); // goods traded, by what was given

        for (int i = 0; i < TakeLines.Length; i++)
        {
            int line = TakeLines[i];
            int amount = TakeAmounts[i];
            int index = trade.OfferIndex(Slot, line);
            switch (trade.OfferKindOf(Slot, line))
            {
                case OfferKind.Goods:
                    buildings.Deposit(Slot, index, amount);
                    break;
                case OfferKind.Seeds:
                    simulation.Seeds.Learn(index);
                    break;
                case OfferKind.Saplings:
                    simulation.Seeds.LearnTree(index);
                    break;
                case OfferKind.Animals:
                    simulation.Seeds.LearnAnimal(index);
                    TradeCommands.PutInPastures(simulation, index, amount);
                    break;
            }

            trade.TakeFromOffer(Slot, line, amount);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        TradeCommands.WritePairs(writer, GiveResources, GiveAmounts);
        TradeCommands.WritePairs(writer, TakeLines, TakeAmounts);
    }

    internal static TradeCommand ReadBody(BinaryReader reader)
    {
        int slot = reader.ReadInt32();
        int generation = reader.ReadInt32();
        (int[] giveResources, int[] giveAmounts) = TradeCommands.ReadPairs(reader);
        (int[] takeLines, int[] takeAmounts) = TradeCommands.ReadPairs(reader);
        return new TradeCommand(slot, generation, giveResources, giveAmounts, takeLines, takeAmounts);
    }
}

/// <summary>Sends the merchant at a trading post away (task 11.2).</summary>
public sealed record DismissMerchantCommand(int Slot, int Generation) : SimCommand
{
    public override CommandType Type => CommandType.DismissMerchant;

    internal override void Apply(Simulation simulation)
    {
        if (TradeCommands.Post(simulation, Slot, Generation))
        {
            simulation.Trade.Dismiss(Slot, simulation.Clock.Tick, simulation.Events);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
    }

    internal static DismissMerchantCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>
/// Orders something for the next merchant's visit to a trading post (task 11.3):
/// it comes on top of the merchant's own goods, at the order markup. One order
/// per post; a new one replaces it, an amount of 0 cancels it.
/// </summary>
public sealed record PlaceOrderCommand(int Slot, int Generation, OfferKind Kind, int Index, int Amount) : SimCommand
{
    public override CommandType Type => CommandType.PlaceOrder;

    internal override void Apply(Simulation simulation)
    {
        if (!TradeCommands.Post(simulation, Slot, Generation) || Amount < 0 || Amount > 9999)
        {
            return;
        }

        SimConfig config = simulation.Data.Config;
        bool valid = Kind switch
        {
            OfferKind.Goods => Index >= 0 && Index < simulation.Data.Resources.Count && simulation.Data.Resources[Index].TradeValue > 0,
            OfferKind.Seeds => Index >= 0 && Index < config.Farming.Crops.Length && Amount <= 1,
            OfferKind.Saplings => Index >= 0 && Index < config.Orchard.Trees.Length && Amount <= 1,
            OfferKind.Animals => Index >= 0 && Index < config.Livestock.Animals.Length,
            _ => false,
        };
        if (valid)
        {
            simulation.Trade.PlaceOrder(Slot, Kind, Index, Amount);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write((byte)Kind);
        writer.Write(Index);
        writer.Write(Amount);
    }

    internal static PlaceOrderCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), (OfferKind)reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>Checks shared by the trade commands, also used by the interface to explain a refusal.</summary>
public static class TradeCommands
{
    /// <summary>Why a barter would not go through.</summary>
    public enum Refusal
    {
        NoMerchant,
        NotAccepted,
        NotEnough,
        NoRoom,
        NoPasture,
        TooLittle,
    }

    /// <summary>The longest list of goods a saved barter may have.</summary>
    internal const int MaxPairs = 256;

    internal static bool Post(Simulation simulation, int slot, int generation) =>
        simulation.Buildings.Slots.IsAlive(new EntityId(slot, generation))
        && simulation.Buildings.IsComplete(slot)
        && simulation.Buildings.DefOf(slot).IsTradingPost;

    /// <summary>Null when the barter is fair and possible; otherwise why not.</summary>
    public static Refusal? Check(Simulation simulation, int slot, int generation, int[] giveResources, int[] giveAmounts, int[] takeLines, int[] takeAmounts)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(giveResources);
        ArgumentNullException.ThrowIfNull(giveAmounts);
        ArgumentNullException.ThrowIfNull(takeLines);
        ArgumentNullException.ThrowIfNull(takeAmounts);
        if (!Post(simulation, slot, generation) || simulation.Trade.MerchantAt(slot) < 0)
        {
            return Refusal.NoMerchant;
        }

        if (giveResources.Length != giveAmounts.Length || takeLines.Length != takeAmounts.Length)
        {
            return Refusal.NotEnough;
        }

        BuildingStore buildings = simulation.Buildings;
        TradeSystem trade = simulation.Trade;
        long given = 0;
        int freedWeight = 0;
        for (int i = 0; i < giveResources.Length; i++)
        {
            int resource = giveResources[i];
            if (resource < 0 || resource >= simulation.Data.Resources.Count || !trade.Buys(slot, resource))
            {
                return Refusal.NotAccepted;
            }

            if (giveAmounts[i] <= 0 || giveAmounts[i] > buildings.AmountOf(slot, resource) || Duplicate(giveResources, i))
            {
                return Refusal.NotEnough;
            }

            given += (long)giveAmounts[i] * simulation.Data.Resources[resource].TradeValue;
            freedWeight += giveAmounts[i] * simulation.Data.Resources[resource].Weight;
        }

        long taken = 0;
        int addedWeight = 0;
        for (int i = 0; i < takeLines.Length; i++)
        {
            int line = takeLines[i];
            if (line < 0 || line >= TradeSystem.MaxOffers || Duplicate(takeLines, i))
            {
                return Refusal.NotEnough;
            }

            OfferKind kind = trade.OfferKindOf(slot, line);
            int index = trade.OfferIndex(slot, line);
            if (kind == OfferKind.None || takeAmounts[i] <= 0 || takeAmounts[i] > trade.OfferAmount(slot, line))
            {
                return Refusal.NotEnough;
            }

            if (kind == OfferKind.Animals && PastureRoom(simulation, index) < takeAmounts[i])
            {
                return Refusal.NoPasture;
            }

            taken += (long)takeAmounts[i] * trade.UnitValue(kind, index, trade.OfferIsOrder(slot, line));
            addedWeight += kind == OfferKind.Goods ? takeAmounts[i] * simulation.Data.Resources[index].Weight : 0;
        }

        if (addedWeight > buildings.FreeWeight(slot) + freedWeight)
        {
            return Refusal.NoRoom;
        }

        return taken == 0 || given < taken ? Refusal.TooLittle : null;
    }

    /// <summary>Animals of a kind the pastures can still take: room in pastures of that kind, and empty pastures.</summary>
    public static int PastureRoom(Simulation simulation, int animal)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingStore buildings = simulation.Buildings;
        AnimalDef def = simulation.Data.Config.Livestock.Animals[animal];
        int room = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b) || !buildings.IsComplete(b) || !buildings.DefOf(b).IsPasture)
            {
                continue;
            }

            (_, _, int width, int height) = buildings.RectOf(b);
            int capacity = Farming.LivestockSystem.Capacity(def, width, height);
            if (buildings.AnimalsIn(b) == 0)
            {
                room += capacity;
            }
            else if (buildings.CropOf(b) == animal)
            {
                room += Math.Max(0, capacity - buildings.AnimalsIn(b));
            }
        }

        return room;
    }

    /// <summary>Bought animals go to pastures of their kind with room, then to empty pastures (which take that kind).</summary>
    internal static void PutInPastures(Simulation simulation, int animal, int count)
    {
        BuildingStore buildings = simulation.Buildings;
        AnimalDef def = simulation.Data.Config.Livestock.Animals[animal];
        for (int pass = 0; pass < 2 && count > 0; pass++)
        {
            for (int b = 0; b < buildings.Slots.HighWater && count > 0; b++)
            {
                if (!buildings.Slots.IsAlive(b) || !buildings.IsComplete(b) || !buildings.DefOf(b).IsPasture)
                {
                    continue;
                }

                bool sameKind = buildings.AnimalsIn(b) > 0 && buildings.CropOf(b) == animal;
                bool empty = buildings.AnimalsIn(b) == 0;
                if ((pass == 0 && !sameKind) || (pass == 1 && !empty))
                {
                    continue;
                }

                if (empty)
                {
                    buildings.ChooseCrop(b, animal);
                }

                (_, _, int width, int height) = buildings.RectOf(b);
                int room = Farming.LivestockSystem.Capacity(def, width, height) - buildings.AnimalsIn(b);
                int put = Math.Min(room, count);
                buildings.SetLivestock(b, buildings.AnimalsIn(b) + put, buildings.BreedingOf(b), buildings.ProductsOf(b));
                count -= put;
            }
        }
    }

    private static bool Duplicate(int[] values, int at)
    {
        for (int i = 0; i < at; i++)
        {
            if (values[i] == values[at])
            {
                return true;
            }
        }

        return false;
    }

    internal static void WritePairs(BinaryWriter writer, int[] keys, int[] amounts)
    {
        writer.Write(keys.Length);
        for (int i = 0; i < keys.Length; i++)
        {
            writer.Write(keys[i]);
            writer.Write(amounts[i]);
        }
    }

    internal static (int[] Keys, int[] Amounts) ReadPairs(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxPairs)
        {
            throw new InvalidDataException("Bad trade command.");
        }

        int[] keys = new int[count];
        int[] amounts = new int[count];
        for (int i = 0; i < count; i++)
        {
            keys[i] = reader.ReadInt32();
            amounts[i] = reader.ReadInt32();
        }

        return (keys, amounts);
    }
}
