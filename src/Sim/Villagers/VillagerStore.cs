using Emberfold.Sim.Core;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>Atomic steps of a villager's plan. Values are part of the save format.</summary>
public enum ActionType : byte
{
    None = 0,

    /// <summary>Walk to cell <c>Target</c>.</summary>
    MoveTo = 1,

    /// <summary>Work on the spot for <c>Arg</c> ticks.</summary>
    Work = 2,

    /// <summary>Take the yield of the gather task in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    Harvest = 3,

    /// <summary>Put what is carried into the building in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    Deposit = 4,

    /// <summary>Take <c>Data2</c> units of resource <c>Data1</c> from the storage in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    Withdraw = 5,

    /// <summary>Hand what is carried to the construction site in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    DeliverToSite = 6,

    /// <summary>Build at the site in slot <c>Target</c> (generation <c>Arg</c>) for up to <c>Data1</c> ticks.</summary>
    Construct = 7,

    /// <summary>Eat a meal from the building in slot <c>Target</c> (generation <c>Arg</c>): a house or storage.</summary>
    Eat = 8,

    /// <summary>Warm up by the fire of the house in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    WarmUp = 9,

    /// <summary>Take a tool from the storage in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    TakeTool = 10,

    /// <summary>One production cycle at the workplace in slot <c>Target</c> (generation <c>Arg</c>), <c>Data1</c> ticks of work left.</summary>
    Craft = 11,

    /// <summary>Pick from the bush on cell <c>Target</c> (without removing it); <c>Arg</c> is the most to pick.</summary>
    Forage = 12,

    /// <summary>
    /// Hunt the deer in slot <c>Target</c> (generation <c>Arg</c>) for the cabin in slot
    /// <c>Data2</c>; <c>Data1</c> ticks of stalking left.
    /// </summary>
    Hunt = 13,

    /// <summary>Sow the next cell of the field in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    Sow = 14,

    /// <summary>Reap the next cell of the field in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    Reap = 15,

    /// <summary>Fell the grown tree on cell <c>Target</c> (forester) and carry the logs.</summary>
    Fell = 16,

    /// <summary>Plant a sapling on cell <c>Target</c> (forester).</summary>
    Plant = 17,

    /// <summary>One fishing trip from the dock in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks of work left.</summary>
    Fish = 18,

    /// <summary>Plant the next tree of the orchard in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    PlantFruitTree = 19,

    /// <summary>Pick the next tree of the orchard in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    PickFruit = 20,

    /// <summary>Tend the animals of the pasture in slot <c>Target</c> (generation <c>Arg</c>) and gather eggs or wool; <c>Data1</c> ticks left.</summary>
    Tend = 21,

    /// <summary>Slaughter one animal of the pasture in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    Slaughter = 22,

    /// <summary>One cycle of digging at the quarry or mine in slot <c>Target</c> (generation <c>Arg</c>); <c>Data1</c> ticks left.</summary>
    Extract = 23,

    /// <summary>Take a coat from the storage in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    TakeCoat = 24,

    /// <summary>Put the worn building in slot <c>Target</c> (generation <c>Arg</c>) right, for <c>Data1</c> ticks of work, using the material carried (task 32.6).</summary>
    Repair = 34,

    /// <summary>Stand about for <c>Data1</c> ticks (an unhappy villager's pause, Phase 10).</summary>
    Rest = 25,

    /// <summary>Keep the chapel in slot <c>Target</c> (generation <c>Arg</c>) for <c>Data1</c> ticks (cleric).</summary>
    Serve = 26,

    /// <summary>Drink one ale from the storage in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    Drink = 27,

    /// <summary>Gather herbs under the trees here for up to <c>Data1</c> work, for the hut in slot <c>Data2</c>.</summary>
    Herb = 28,

    /// <summary>Take a herb from the storage in slot <c>Target</c> (generation <c>Arg</c>).</summary>
    TakeHerb = 29,

    /// <summary>Lie in the hospital in slot <c>Target</c> (generation <c>Arg</c>) until cured (Phase 10).</summary>
    Treat = 30,

    /// <summary>A lesson at the school in slot <c>Target</c> (generation <c>Arg</c>) for <c>Data1</c> ticks (task 12.1).</summary>
    Study = 31,

    /// <summary>Fill a bucket at the water on cell <c>Target</c> for <c>Data1</c> ticks (task 13.1).</summary>
    FetchWater = 32,

    /// <summary>Throw the bucket on the burning building in slot <c>Target</c> (generation <c>Arg</c>) for <c>Data1</c> ticks.</summary>
    Douse = 33,
}

/// <summary>Why a villager died. Values are part of the save format (event payloads).</summary>
public enum DeathCause : byte
{
    Starvation = 1,
    Cold = 2,
    OldAge = 3,

    /// <summary>An accident at work in a quarry or mine (Phase 9).</summary>
    Accident = 4,

    /// <summary>An illness (Phase 10).</summary>
    Disease = 5,

    /// <summary>Caught by a tornado (task 13.2).</summary>
    Tornado = 6,
}

/// <summary>Values are part of the save format.</summary>
public enum Sex : byte
{
    Female = 0,
    Male = 1,
}

/// <summary>What a villager does for a living. Values are part of the save format.</summary>
public enum Profession : byte
{
    Laborer = 0,
    Builder = 1,

    // Workplace professions: villagers get them by being assigned to a building.
    Gatherer = 2,
    Hunter = 3,
    WoodCutter = 4,
    Blacksmith = 5,
    Forester = 6,
    Farmer = 7,
    Fisher = 8,
    Herder = 9,
    Miner = 10,
    Stonecutter = 11,
    Tailor = 12,

    // Phase 10.
    Cleric = 13,
    Brewer = 14,
    Herbalist = 15,
    Physician = 16,

    // Phase 11.
    Vendor = 17,
    Trader = 18,

    // Phase 12.
    Teacher = 19,
}

/// <summary>
/// Every villager's state, as arrays indexed by slot (structure of arrays).
/// Behaviour lives in <see cref="VillagerSystem"/>; this class only holds,
/// saves and hashes the data.
/// </summary>
public sealed class VillagerStore
{
    /// <summary>Longest plan a villager can hold (walk, take, walk, deliver).</summary>
    public const int MaxActions = 4;

    /// <summary>Number of <see cref="Villagers.Profession"/> values (skills are kept for each).</summary>
    public const int ProfessionKinds = 20;

    /// <summary>Food groups tracked for the diet (grain, vegetable, fruit, protein).</summary>
    public const int FoodGroups = 4;

    /// <summary>Happiness given to villagers from saves before version 17 (the config's start value).</summary>
    public const int MigratedHappiness = 70;

    public VillagerStore()
    {
        Slots = new SlotAllocator(32);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; }

    // Identity
    public int[] FirstName { get; private set; } = [];

    public int[] FamilyName { get; private set; } = [];

    public Profession[] Profession { get; private set; } = [];

    /// <summary>Household id: members of a family share a house.</summary>
    public int[] Family { get; private set; } = [];

    /// <summary>House slot, or -1 when homeless; checked against <see cref="HomeGeneration"/>.</summary>
    public int[] Home { get; private set; } = [];

    public int[] HomeGeneration { get; private set; } = [];

    // Needs (see NeedsConfig).
    public int[] Fullness { get; private set; } = [];

    public int[] Warmth { get; private set; } = [];

    public int[] Health { get; private set; } = [];

    /// <summary>Workplace building slot, or -1; checked against <see cref="WorkplaceGeneration"/>.</summary>
    public int[] Workplace { get; private set; } = [];

    public int[] WorkplaceGeneration { get; private set; } = [];

    /// <summary>Ticks of work left in the villager's tool; 0 when it has none.</summary>
    public int[] ToolWear { get; private set; } = [];

    /// <summary>Resource index of the coat the villager wears, or -1 (task 9.1).</summary>
    public int[] Coat { get; private set; } = [];

    /// <summary>Ticks in the cold left before the coat is worn out.</summary>
    public int[] CoatWear { get; private set; } = [];

    /// <summary>0 to 100 (Phase 10).</summary>
    public int[] Happiness { get; private set; } = [];

    /// <summary>
    /// Days of sustained unhappiness (task 32.4): up by one on each day a grown-up is below the
    /// threshold, down by a little on the other days. Past the grace the household may leave.
    /// </summary>
    public int[] UnhappyDays { get; private set; } = [];

    /// <summary>The building slot this builder has promised to repair, or -1 (task 32.6); the building keeps the other half of the promise.</summary>
    public int[] RepairTarget { get; private set; } = [];

    /// <summary>Tick until which a death in the family weighs on the villager.</summary>
    public long[] GriefUntil { get; private set; } = [];

    /// <summary>Tick until which a wedding or birth in the family cheers the villager.</summary>
    public long[] JoyUntil { get; private set; } = [];

    /// <summary>Tick until which the last ale cheers the villager.</summary>
    public long[] AleUntil { get; private set; } = [];

    /// <summary>Day of the last herb taken (it stands in for a missing food group a while).</summary>
    public int[] LastHerb { get; private set; } = [];

    /// <summary>Disease index + 1, or 0 when well (task 10.3).</summary>
    public byte[] Disease { get; private set; } = [];

    /// <summary>Tick the illness ends (cured, or dead).</summary>
    public long[] SickUntil { get; private set; } = [];

    /// <summary>Disease index + 1 the villager had last and cannot catch again until <see cref="ImmuneUntil"/>.</summary>
    public byte[] ImmuneTo { get; private set; } = [];

    public long[] ImmuneUntil { get; private set; } = [];

    /// <summary>Ticks of lessons had at school (task 12.1).</summary>
    public int[] SchoolTicks { get; private set; } = [];

    /// <summary>The burning building this villager is fighting (task 13.1), or -1.</summary>
    public int[] FireTarget { get; private set; } = [];

    public Sex[] Sex { get; private set; } = [];

    /// <summary>Tick of birth (negative for settlers born before the game began).</summary>
    public long[] BirthTick { get; private set; } = [];

    /// <summary>Husband or wife (slot, checked against <see cref="SpouseGeneration"/>), or -1.</summary>
    public int[] Spouse { get; private set; } = [];

    public int[] SpouseGeneration { get; private set; } = [];

    /// <summary>Tick a baby is due, or 0 when not expecting.</summary>
    public long[] DueTick { get; private set; } = [];

    /// <summary>Work done but not yet a whole unit, in hundredths (productivity accumulator).</summary>
    public int[] WorkCredit { get; private set; } = [];

    /// <summary>Game day each food group was last eaten, <see cref="FoodGroups"/> per villager (group − 1).</summary>
    public int[] LastAte { get; private set; } = [];

    /// <summary>Skill 0-100 per profession, <see cref="ProfessionKinds"/> per villager.</summary>
    public byte[] Skills { get; private set; } = [];

    /// <summary>Units of work done towards the next skill point.</summary>
    public int[] Practice { get; private set; } = [];

    // Position and movement. A villager at rest has FromCell == ToCell.
    public int[] FromCell { get; private set; } = [];

    public int[] ToCell { get; private set; } = [];

    /// <summary>Progress into the current step, in the same units as <see cref="StepCost"/>.</summary>
    public int[] Progress { get; private set; } = [];

    public int[] StepCost { get; private set; } = [];

    // Current path (cell indices) and how far along it the villager is.
    public int[][] Path { get; private set; } = [];

    public int[] PathLength { get; private set; } = [];

    public int[] PathIndex { get; private set; } = [];

    // Plan: a small ring of actions per villager.
    public ActionType[] ActionKind { get; private set; } = [];

    public int[] ActionTarget { get; private set; } = [];

    public int[] ActionArg { get; private set; } = [];

    public int[] ActionData1 { get; private set; } = [];

    public int[] ActionData2 { get; private set; } = [];

    public int[] ActionHead { get; private set; } = [];

    public int[] ActionCount { get; private set; } = [];

    // What the villager carries (one resource type at a time).
    public int[] CarryResource { get; private set; } = [];

    public int[] CarryAmount { get; private set; } = [];

    /// <summary>Reserved gather task slot, or -1.</summary>
    public int[] TaskSlot { get; private set; } = [];

    // Materials promised to a construction site: released if the delivery fails.
    public int[] SiteSlot { get; private set; } = [];

    public int[] SiteGeneration { get; private set; } = [];

    public int[] SiteResource { get; private set; } = [];

    public int[] SiteAmount { get; private set; } = [];

    public long[] NextDecisionTick { get; private set; } = [];

    // Render only: position at the end of the previous tick. Not game state.
    public float[] PreviousX { get; private set; } = [];

    public float[] PreviousY { get; private set; } = [];

    public EntityId Add(int firstName, int familyName, int cell, long nextDecision)
    {
        EntityId id = Slots.Allocate();
        int slot = id.Slot;
        FirstName[slot] = firstName;
        FamilyName[slot] = familyName;
        Profession[slot] = Villagers.Profession.Laborer;
        Family[slot] = -1;
        Home[slot] = -1;
        HomeGeneration[slot] = 0;
        Fullness[slot] = 0;
        Warmth[slot] = 0;
        Health[slot] = 0;
        Workplace[slot] = -1;
        WorkplaceGeneration[slot] = 0;
        ToolWear[slot] = 0;
        Coat[slot] = -1;
        CoatWear[slot] = 0;
        Happiness[slot] = 0;
        UnhappyDays[slot] = 0;
        RepairTarget[slot] = -1;
        GriefUntil[slot] = 0;
        JoyUntil[slot] = 0;
        AleUntil[slot] = 0;
        LastHerb[slot] = int.MinValue;
        Disease[slot] = 0;
        SickUntil[slot] = 0;
        ImmuneTo[slot] = 0;
        ImmuneUntil[slot] = 0;
        SchoolTicks[slot] = 0;
        FireTarget[slot] = -1;
        Sex[slot] = Villagers.Sex.Female;
        BirthTick[slot] = 0;
        Spouse[slot] = -1;
        SpouseGeneration[slot] = 0;
        DueTick[slot] = 0;
        WorkCredit[slot] = 0;
        Practice[slot] = 0;
        Array.Clear(Skills, slot * ProfessionKinds, ProfessionKinds);
        Array.Clear(LastAte, slot * FoodGroups, FoodGroups);
        FromCell[slot] = cell;
        ToCell[slot] = cell;
        Progress[slot] = 0;
        StepCost[slot] = 1;
        PathLength[slot] = 0;
        PathIndex[slot] = 0;
        ActionHead[slot] = 0;
        ActionCount[slot] = 0;
        CarryResource[slot] = -1;
        CarryAmount[slot] = 0;
        TaskSlot[slot] = -1;
        SiteSlot[slot] = -1;
        SiteGeneration[slot] = 0;
        SiteResource[slot] = -1;
        SiteAmount[slot] = 0;
        NextDecisionTick[slot] = nextDecision;
        Path[slot] ??= new int[64];
        return id;
    }

    public void Remove(int slot)
    {
        ActionCount[slot] = 0;
        PathLength[slot] = 0;
        Slots.Free(slot);
    }

    public int CountWith(Profession profession)
    {
        int count = 0;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            count += Slots.IsAlive(slot) && Profession[slot] == profession ? 1 : 0;
        }

        return count;
    }

    // --- Plan (ring buffer) --------------------------------------------------

    public void Enqueue(int slot, ActionType kind, int target, int arg, int data1 = 0, int data2 = 0)
    {
        if (ActionCount[slot] == MaxActions)
        {
            throw new InvalidOperationException("Villager plan is full.");
        }

        int index = (slot * MaxActions) + ((ActionHead[slot] + ActionCount[slot]) % MaxActions);
        ActionKind[index] = kind;
        ActionTarget[index] = target;
        ActionArg[index] = arg;
        ActionData1[index] = data1;
        ActionData2[index] = data2;
        ActionCount[slot]++;
    }

    public int FrontIndex(int slot) => (slot * MaxActions) + ActionHead[slot];

    public ActionType FrontKind(int slot) => ActionCount[slot] == 0 ? ActionType.None : ActionKind[FrontIndex(slot)];

    /// <summary>Kind of the action after the front one, or None.</summary>
    public ActionType NextKind(int slot) =>
        ActionCount[slot] < 2 ? ActionType.None : ActionKind[(slot * MaxActions) + ((ActionHead[slot] + 1) % MaxActions)];

    /// <summary>Kind of the last action in the plan, or None.</summary>
    public ActionType LastKind(int slot) =>
        ActionCount[slot] == 0 ? ActionType.None : ActionKind[(slot * MaxActions) + ((ActionHead[slot] + ActionCount[slot] - 1) % MaxActions)];

    /// <summary>Index of the last action of the plan (only meaningful when the plan is not empty).</summary>
    public int LastIndex(int slot) => (slot * MaxActions) + ((ActionHead[slot] + ActionCount[slot] - 1) % MaxActions);

    public void PopFront(int slot)
    {
        ActionHead[slot] = (ActionHead[slot] + 1) % MaxActions;
        ActionCount[slot]--;
    }

    public void ClearPlan(int slot)
    {
        ActionHead[slot] = 0;
        ActionCount[slot] = 0;
        PathLength[slot] = 0;
        PathIndex[slot] = 0;
    }

    public void SetPath(int slot, List<int> cells)
    {
        if (Path[slot].Length < cells.Count)
        {
            Path[slot] = new int[Math.Max(cells.Count, Path[slot].Length * 2)];
        }

        cells.CopyTo(Path[slot]);
        PathLength[slot] = cells.Count;
        PathIndex[slot] = 0;
    }

    internal void Write(BinaryWriter writer)
    {
        Slots.Write(writer);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            writer.Write(FirstName[slot]);
            writer.Write(FamilyName[slot]);
            writer.Write((byte)Profession[slot]);
            writer.Write(Family[slot]);
            writer.Write(Home[slot]);
            writer.Write(HomeGeneration[slot]);
            writer.Write(Fullness[slot]);
            writer.Write(Warmth[slot]);
            writer.Write(Health[slot]);
            writer.Write(Workplace[slot]);
            writer.Write(WorkplaceGeneration[slot]);
            writer.Write(ToolWear[slot]);
            writer.Write(Coat[slot]);
            writer.Write(CoatWear[slot]);
            writer.Write(Happiness[slot]);
            writer.Write(GriefUntil[slot]);
            writer.Write(JoyUntil[slot]);
            writer.Write(AleUntil[slot]);
            writer.Write(UnhappyDays[slot]);
            writer.Write(RepairTarget[slot]);
            writer.Write(LastHerb[slot]);
            writer.Write(Disease[slot]);
            writer.Write(SickUntil[slot]);
            writer.Write(ImmuneTo[slot]);
            writer.Write(ImmuneUntil[slot]);
            writer.Write(SchoolTicks[slot]);
            writer.Write(FireTarget[slot]);
            writer.Write((byte)Sex[slot]);
            writer.Write(BirthTick[slot]);
            writer.Write(Spouse[slot]);
            writer.Write(SpouseGeneration[slot]);
            writer.Write(DueTick[slot]);
            writer.Write(WorkCredit[slot]);
            writer.Write(Practice[slot]);
            writer.Write(Skills, slot * ProfessionKinds, ProfessionKinds);
            for (int g = 0; g < FoodGroups; g++)
            {
                writer.Write(LastAte[(slot * FoodGroups) + g]);
            }
            writer.Write(FromCell[slot]);
            writer.Write(ToCell[slot]);
            writer.Write(Progress[slot]);
            writer.Write(StepCost[slot]);
            writer.Write(PathIndex[slot]);
            writer.Write(ActionHead[slot]);
            writer.Write(ActionCount[slot]);
            writer.Write(CarryResource[slot]);
            writer.Write(CarryAmount[slot]);
            writer.Write(TaskSlot[slot]);
            writer.Write(SiteSlot[slot]);
            writer.Write(SiteGeneration[slot]);
            writer.Write(SiteResource[slot]);
            writer.Write(SiteAmount[slot]);
            writer.Write(NextDecisionTick[slot]);
            for (int a = 0; a < MaxActions; a++)
            {
                int index = (slot * MaxActions) + a;
                writer.Write((byte)ActionKind[index]);
                writer.Write(ActionTarget[index]);
                writer.Write(ActionArg[index]);
                writer.Write(ActionData1[index]);
                writer.Write(ActionData2[index]);
            }

            int length = Slots.IsAlive(slot) ? PathLength[slot] : 0;
            writer.Write(length);
            for (int i = 0; i < length; i++)
            {
                writer.Write(Path[slot][i]);
            }
        }
    }

    internal void Read(BinaryReader reader)
    {
        Slots.Read(reader);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            FirstName[slot] = reader.ReadInt32();
            FamilyName[slot] = reader.ReadInt32();
            Profession[slot] = (Profession)reader.ReadByte();
            Family[slot] = reader.ReadInt32();
            Home[slot] = reader.ReadInt32();
            HomeGeneration[slot] = reader.ReadInt32();
            Fullness[slot] = reader.ReadInt32();
            Warmth[slot] = reader.ReadInt32();
            Health[slot] = reader.ReadInt32();
            Workplace[slot] = reader.ReadInt32();
            WorkplaceGeneration[slot] = reader.ReadInt32();
            ToolWear[slot] = reader.ReadInt32();
            (Coat[slot], CoatWear[slot]) = SaveFormat.Version >= 16 ? (reader.ReadInt32(), reader.ReadInt32()) : (-1, 0);
            (Happiness[slot], GriefUntil[slot], JoyUntil[slot]) = SaveFormat.Version >= 17
                ? (reader.ReadInt32(), reader.ReadInt64(), reader.ReadInt64())
                : (MigratedHappiness, 0L, 0L);
            AleUntil[slot] = SaveFormat.Version >= 18 ? reader.ReadInt64() : 0L;
            UnhappyDays[slot] = SaveFormat.Version >= 39 ? reader.ReadInt32() : 0;
            RepairTarget[slot] = SaveFormat.Version >= 40 ? reader.ReadInt32() : -1;
            LastHerb[slot] = SaveFormat.Version >= 19 ? reader.ReadInt32() : int.MinValue;
            (Disease[slot], SickUntil[slot], ImmuneTo[slot], ImmuneUntil[slot]) = SaveFormat.Version >= 20
                ? (reader.ReadByte(), reader.ReadInt64(), reader.ReadByte(), reader.ReadInt64())
                : ((byte)0, 0L, (byte)0, 0L);
            SchoolTicks[slot] = SaveFormat.Version >= 24 ? reader.ReadInt32() : 0;
            FireTarget[slot] = SaveFormat.Version >= 27 ? reader.ReadInt32() : -1;
            Sex[slot] = (Sex)reader.ReadByte();
            BirthTick[slot] = reader.ReadInt64();
            Spouse[slot] = reader.ReadInt32();
            SpouseGeneration[slot] = reader.ReadInt32();
            DueTick[slot] = reader.ReadInt64();
            WorkCredit[slot] = reader.ReadInt32();
            // From version 24 practice is kept in hundredths (learning goes faster with schooling).
            Practice[slot] = SaveFormat.Version >= 24 ? reader.ReadInt32() : reader.ReadInt32() * 100;
            reader.ReadExactly(Skills.AsSpan(slot * ProfessionKinds, SaveFormat.ProfessionKinds)); // newer professions start at 0
            for (int g = 0; g < FoodGroups; g++)
            {
                // Before v11 there was no diet: count every group as eaten today (see VillagerSystem.Read).
                LastAte[(slot * FoodGroups) + g] = SaveFormat.Version >= 11 ? reader.ReadInt32() : int.MinValue;
            }
            FromCell[slot] = reader.ReadInt32();
            ToCell[slot] = reader.ReadInt32();
            Progress[slot] = reader.ReadInt32();
            StepCost[slot] = reader.ReadInt32();
            PathIndex[slot] = reader.ReadInt32();
            ActionHead[slot] = reader.ReadInt32();
            ActionCount[slot] = reader.ReadInt32();
            CarryResource[slot] = reader.ReadInt32();
            CarryAmount[slot] = reader.ReadInt32();
            TaskSlot[slot] = reader.ReadInt32();
            SiteSlot[slot] = reader.ReadInt32();
            SiteGeneration[slot] = reader.ReadInt32();
            SiteResource[slot] = reader.ReadInt32();
            SiteAmount[slot] = reader.ReadInt32();
            NextDecisionTick[slot] = reader.ReadInt64();
            for (int a = 0; a < MaxActions; a++)
            {
                int index = (slot * MaxActions) + a;
                ActionKind[index] = (ActionType)reader.ReadByte();
                ActionTarget[index] = reader.ReadInt32();
                ActionArg[index] = reader.ReadInt32();
                ActionData1[index] = reader.ReadInt32();
                ActionData2[index] = reader.ReadInt32();
            }

            int length = reader.ReadInt32();
            if (length < 0 || length > 1 << 20 || (uint)ActionHead[slot] >= MaxActions || (uint)ActionCount[slot] > MaxActions)
            {
                throw new InvalidDataException("Corrupted villager table.");
            }

            Path[slot] ??= new int[Math.Max(64, length)];
            if (Path[slot].Length < length)
            {
                Path[slot] = new int[length];
            }

            for (int i = 0; i < length; i++)
            {
                Path[slot][i] = reader.ReadInt32();
            }

            PathLength[slot] = length;
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<int>(FirstName.AsSpan(0, count));
        hasher.Add<int>(FamilyName.AsSpan(0, count));
        hasher.Add<Profession>(Profession.AsSpan(0, count));
        hasher.Add<int>(Family.AsSpan(0, count));
        hasher.Add<int>(Home.AsSpan(0, count));
        hasher.Add<int>(HomeGeneration.AsSpan(0, count));
        hasher.Add<int>(Fullness.AsSpan(0, count));
        hasher.Add<int>(Warmth.AsSpan(0, count));
        hasher.Add<int>(Health.AsSpan(0, count));
        hasher.Add<int>(Workplace.AsSpan(0, count));
        hasher.Add<int>(WorkplaceGeneration.AsSpan(0, count));
        hasher.Add<int>(ToolWear.AsSpan(0, count));
        hasher.Add<int>(Coat.AsSpan(0, count));
        hasher.Add<int>(CoatWear.AsSpan(0, count));
        hasher.Add<int>(Happiness.AsSpan(0, count));
        hasher.Add<int>(UnhappyDays.AsSpan(0, count));
        hasher.Add<int>(RepairTarget.AsSpan(0, count));
        hasher.Add<long>(GriefUntil.AsSpan(0, count));
        hasher.Add<long>(JoyUntil.AsSpan(0, count));
        hasher.Add<long>(AleUntil.AsSpan(0, count));
        hasher.Add<int>(LastHerb.AsSpan(0, count));
        hasher.Add<byte>(Disease.AsSpan(0, count));
        hasher.Add<long>(SickUntil.AsSpan(0, count));
        hasher.Add<byte>(ImmuneTo.AsSpan(0, count));
        hasher.Add<long>(ImmuneUntil.AsSpan(0, count));
        hasher.Add<int>(SchoolTicks.AsSpan(0, count));
        hasher.Add<int>(FireTarget.AsSpan(0, count));
        hasher.Add<Sex>(Sex.AsSpan(0, count));
        hasher.Add<long>(BirthTick.AsSpan(0, count));
        hasher.Add<int>(Spouse.AsSpan(0, count));
        hasher.Add<int>(SpouseGeneration.AsSpan(0, count));
        hasher.Add<long>(DueTick.AsSpan(0, count));
        hasher.Add<int>(WorkCredit.AsSpan(0, count));
        hasher.Add<int>(Practice.AsSpan(0, count));
        hasher.Add<byte>(Skills.AsSpan(0, count * ProfessionKinds));
        hasher.Add<int>(LastAte.AsSpan(0, count * FoodGroups));
        hasher.Add<int>(FromCell.AsSpan(0, count));
        hasher.Add<int>(ToCell.AsSpan(0, count));
        hasher.Add<int>(Progress.AsSpan(0, count));
        hasher.Add<int>(StepCost.AsSpan(0, count));
        hasher.Add<int>(PathIndex.AsSpan(0, count));
        hasher.Add<int>(ActionHead.AsSpan(0, count));
        hasher.Add<int>(ActionCount.AsSpan(0, count));
        hasher.Add<int>(CarryResource.AsSpan(0, count));
        hasher.Add<int>(CarryAmount.AsSpan(0, count));
        hasher.Add<int>(TaskSlot.AsSpan(0, count));
        hasher.Add<int>(SiteSlot.AsSpan(0, count));
        hasher.Add<int>(SiteGeneration.AsSpan(0, count));
        hasher.Add<int>(SiteResource.AsSpan(0, count));
        hasher.Add<int>(SiteAmount.AsSpan(0, count));
        hasher.Add<long>(NextDecisionTick.AsSpan(0, count));
        hasher.Add<ActionType>(ActionKind.AsSpan(0, count * MaxActions));
        hasher.Add<int>(ActionTarget.AsSpan(0, count * MaxActions));
        hasher.Add<int>(ActionArg.AsSpan(0, count * MaxActions));
        hasher.Add<int>(ActionData1.AsSpan(0, count * MaxActions));
        hasher.Add<int>(ActionData2.AsSpan(0, count * MaxActions));
        for (int slot = 0; slot < count; slot++)
        {
            int length = Slots.IsAlive(slot) ? PathLength[slot] : 0;
            hasher.Add(length);
            hasher.Add<int>(Path[slot].AsSpan(0, length));
        }
    }

    private void Resize(int capacity)
    {
        FirstName = Grow(FirstName, capacity);
        FamilyName = Grow(FamilyName, capacity);
        Profession = Grow(Profession, capacity);
        Family = Grow(Family, capacity);
        Home = Grow(Home, capacity);
        HomeGeneration = Grow(HomeGeneration, capacity);
        Fullness = Grow(Fullness, capacity);
        Warmth = Grow(Warmth, capacity);
        Health = Grow(Health, capacity);
        Workplace = Grow(Workplace, capacity);
        WorkplaceGeneration = Grow(WorkplaceGeneration, capacity);
        ToolWear = Grow(ToolWear, capacity);
        Coat = Grow(Coat, capacity);
        CoatWear = Grow(CoatWear, capacity);
        Happiness = Grow(Happiness, capacity);
        UnhappyDays = Grow(UnhappyDays, capacity);
        RepairTarget = Grow(RepairTarget, capacity);
        GriefUntil = Grow(GriefUntil, capacity);
        JoyUntil = Grow(JoyUntil, capacity);
        AleUntil = Grow(AleUntil, capacity);
        LastHerb = Grow(LastHerb, capacity);
        Disease = Grow(Disease, capacity);
        SickUntil = Grow(SickUntil, capacity);
        ImmuneTo = Grow(ImmuneTo, capacity);
        ImmuneUntil = Grow(ImmuneUntil, capacity);
        SchoolTicks = Grow(SchoolTicks, capacity);
        FireTarget = Grow(FireTarget, capacity);
        Sex = Grow(Sex, capacity);
        BirthTick = Grow(BirthTick, capacity);
        Spouse = Grow(Spouse, capacity);
        SpouseGeneration = Grow(SpouseGeneration, capacity);
        DueTick = Grow(DueTick, capacity);
        WorkCredit = Grow(WorkCredit, capacity);
        Practice = Grow(Practice, capacity);
        Skills = Grow(Skills, capacity * ProfessionKinds);
        LastAte = Grow(LastAte, capacity * FoodGroups);
        FromCell = Grow(FromCell, capacity);
        ToCell = Grow(ToCell, capacity);
        Progress = Grow(Progress, capacity);
        StepCost = Grow(StepCost, capacity);
        Path = Grow(Path, capacity);
        PathLength = Grow(PathLength, capacity);
        PathIndex = Grow(PathIndex, capacity);
        ActionKind = Grow(ActionKind, capacity * MaxActions);
        ActionTarget = Grow(ActionTarget, capacity * MaxActions);
        ActionArg = Grow(ActionArg, capacity * MaxActions);
        ActionData1 = Grow(ActionData1, capacity * MaxActions);
        ActionData2 = Grow(ActionData2, capacity * MaxActions);
        ActionHead = Grow(ActionHead, capacity);
        ActionCount = Grow(ActionCount, capacity);
        CarryResource = Grow(CarryResource, capacity);
        CarryAmount = Grow(CarryAmount, capacity);
        TaskSlot = Grow(TaskSlot, capacity);
        SiteSlot = Grow(SiteSlot, capacity);
        SiteGeneration = Grow(SiteGeneration, capacity);
        SiteResource = Grow(SiteResource, capacity);
        SiteAmount = Grow(SiteAmount, capacity);
        NextDecisionTick = Grow(NextDecisionTick, capacity);
        PreviousX = Grow(PreviousX, capacity);
        PreviousY = Grow(PreviousY, capacity);
    }

    private static T[] Grow<T>(T[] array, int capacity)
    {
        Array.Resize(ref array, capacity);
        return array;
    }
}
