using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>Where a villager is in life.</summary>
public enum LifeStage
{
    Child,
    Adult,
    Elder,
}

/// <summary>
/// Ages, couples and births, and what each villager can do at its age.
/// Villagers age 5 years per game year (as in the original); a new couple
/// only forms when a house stands empty; a couple with room in its house and
/// food in store has children; the old die of old age.
/// </summary>
/// <remarks>
/// Monthly and daily work only (never per tick). Births and deaths draw from
/// their own random stream so they never shift the names or decisions.
/// </remarks>
public sealed partial class VillagerSystem
{
    private Rng _populationRng;
    private long _now;

    private PopulationConfig Population => _data.Config.Population;

    private long TicksPerYear => (long)_data.Config.Time.TicksPerDay * _data.Config.Time.DaysPerMonth * MonthsPerYear;

    private long TicksPerMonth => (long)_data.Config.Time.TicksPerDay * _data.Config.Time.DaysPerMonth;

    /// <summary>The present moment for ages, before the first tick runs (new or loaded games).</summary>
    internal void SetNow(long tick)
    {
        _now = tick;
        if (_dietPending)
        {
            FillDiet();
        }
    }

    // --- What a villager can do ----------------------------------------------------

    /// <summary>Age in years of age (5 per game year).</summary>
    public int AgeOf(int slot) => (int)((_now - Store.BirthTick[slot]) * Population.AgesPerYear / TicksPerYear);

    public LifeStage StageOf(int slot)
    {
        int age = AgeOf(slot);
        return age < Population.AdultAge ? LifeStage.Child : age >= Population.ElderAge ? LifeStage.Elder : LifeStage.Adult;
    }

    /// <summary>Adults (and elders) not yet retired: they can hold a profession.</summary>
    public bool IsWorkingAdult(int slot)
    {
        int age = AgeOf(slot);
        return age >= Population.AdultAge && age < Population.RetireAge && !IsPupil(slot);
    }

    /// <summary>Children old enough to help with light work near home.</summary>
    private bool IsChildHelper(int slot)
    {
        int age = AgeOf(slot);
        return age >= Population.ChildWorkAge && age < Population.AdultAge;
    }

    /// <summary>Weight the villager can carry in one trip.</summary>
    internal int CarryOf(int slot) => BaseCarryOf(slot) * (100 + Bonus(SkillEffect.Carry)) / 100;

    private int BaseCarryOf(int slot) => StageOf(slot) switch
    {
        _ when Store.Profession[slot] == Profession.Vendor => _data.Config.Market.CartCapacity, // a handcart
        LifeStage.Child => _config.CarryCapacity * Population.ChildCarryPercent / 100,
        LifeStage.Elder => _config.CarryCapacity * Population.ElderCarryPercent / 100,
        _ => _config.CarryCapacity,
    };

    /// <summary>Walking progress per tick (open ground costs NavMap.BaseCost per cell).</summary>
    private int SpeedOf(int slot) =>
        StageOf(slot) == LifeStage.Elder ? Speed * Population.ElderSpeedPercent / 100 : Speed;

    // --- People ----------------------------------------------------------------------

    /// <summary>
    /// Creates a villager of a given sex and age (in years of age) on a cell,
    /// in household <paramref name="family"/> (a new one when -1).
    /// </summary>
    public EntityId SpawnPerson(int familyName, int cell, long tick, int family, Sex sex, int age)
    {
        string[] female = _data.Names.FemaleNames;
        int firstName = sex == Sex.Female
            ? _rng.NextInt(female.Length)
            : female.Length + _rng.NextInt(_data.Names.MaleNames.Length);
        EntityId id = Store.Add(firstName, familyName, cell, tick);
        int slot = id.Slot;
        Store.Family[slot] = family >= 0 ? family : NewFamily();
        Store.Sex[slot] = sex;
        Store.BirthTick[slot] = tick - (age * TicksPerYear / Population.AgesPerYear);
        SetAllSkills(slot, age >= Population.AdultAge ? Skills.StartingSkill : 0);
        InitNeeds(slot);
        Store.NextDecisionTick[slot] = tick + (slot % _config.IdleRecheckTicks);
        (Store.PreviousX[slot], Store.PreviousY[slot]) = Position(slot);
        return id;
    }

    /// <summary>An age between two bounds (inclusive), from the population's random stream.</summary>
    internal int RollAge(int min, int max) => _populationRng.NextInt(min, max + 1);

    /// <summary>Marries two villagers (both must be alive).</summary>
    public void Marry(int a, int b)
    {
        Store.Spouse[a] = b;
        Store.SpouseGeneration[a] = Store.Slots.IdOf(b).Generation;
        Store.Spouse[b] = a;
        Store.SpouseGeneration[b] = Store.Slots.IdOf(a).Generation;
    }

    /// <summary>The living husband or wife, or -1.</summary>
    public int SpouseOf(int slot)
    {
        int spouse = Store.Spouse[slot];
        return spouse >= 0 && Store.Slots.IsAlive(new EntityId(spouse, Store.SpouseGeneration[slot])) ? spouse : -1;
    }

    public bool IsExpecting(int slot) => Store.DueTick[slot] > 0;

    // --- Daily and monthly ------------------------------------------------------------

    /// <summary>Babies due today are born. Run once a day.</summary>
    private void Births(long tick)
    {
        VillagerStore store = Store;
        int highWater = store.Slots.HighWater; // babies born now are not looked at again today
        for (int mother = 0; mother < highWater; mother++)
        {
            if (!store.Slots.IsAlive(mother) || store.DueTick[mother] == 0 || store.DueTick[mother] > tick)
            {
                continue;
            }

            store.DueTick[mother] = 0;
            Sex sex = _populationRng.Chance(0.5f) ? Sex.Female : Sex.Male;
            int baby = SpawnPerson(store.FamilyName[mother], store.FromCell[mother], tick, store.Family[mother], sex, 0).Slot;
            store.Home[baby] = store.Home[mother];
            store.HomeGeneration[baby] = store.HomeGeneration[mother];
            Inherit(baby, mother);
            Rejoice(store.Family[mother], tick);
            Events.Add(new SimEvent(SimEventType.VillagerBorn, tick, (store.FirstName[baby] << 16) | store.FamilyName[baby], mother));
        }
    }

    /// <summary>Old age and conceptions. Run at the start of every month.</summary>
    private void MonthOfLife(long tick)
    {
        VillagerStore store = Store;
        PopulationConfig population = Population;
        int storedFood = StoredFood();
        bool enoughFood = storedFood >= store.Slots.Count * population.FoodPerVillagerForBirths;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            int age = AgeOf(slot);
            if (age >= population.OldAgeFrom)
            {
                float chance = population.OldAgeDeathChancePerYear * (age - population.OldAgeFrom + 1) * population.AgesPerYear / MonthsPerYear;
                if (_populationRng.Chance(chance))
                {
                    Kill(slot, tick, DeathCause.OldAge);
                    continue;
                }
            }

            // Task 21.6: an unhappy mother is less likely to have a child (the same draw, a smaller chance).
            if (enoughFood && CanConceive(slot, age) && _populationRng.Chance(population.ConceptionChancePerMonth * BirthPercent(store.Happiness[slot]) / 100f * (100 + Bonus(SkillEffect.Births)) / 100f))
            {
                store.DueTick[slot] = tick + (population.PregnancyMonths * TicksPerMonth);
            }
        }
    }

    private bool CanConceive(int slot, int age)
    {
        VillagerStore store = Store;
        PopulationConfig population = Population;
        if (store.Sex[slot] != Sex.Female || store.DueTick[slot] != 0 || age < population.MarriageAge || age > population.FertileUntilAge)
        {
            return false;
        }

        int spouse = SpouseOf(slot);
        int home = HomeOf(slot);
        return spouse >= 0
            && home >= 0
            && HomeOf(spouse) == home
            && !_buildings.DefOf(home).IsBoardingHouse // babies wait for a house of their own
            && _residents[home] + ExpectedIn(home) < _buildings.DefOf(home).HousingCapacity;
    }

    /// <summary>Babies on the way in a house (they will need room).</summary>
    private int ExpectedIn(int house)
    {
        int count = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            count += Store.Slots.IsAlive(slot) && Store.DueTick[slot] > 0 && HomeOf(slot) == house ? 1 : 0;
        }

        return count;
    }

    private int StoredFood()
    {
        int total = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (_buildings.Slots.IsAlive(building) && _buildings.IsComplete(building))
            {
                total += _buildings.AmountOfCategory(building, ResourceCategory.Food);
            }
        }

        return total;
    }

    /// <summary>
    /// New couples: for each house that stands empty, the first single woman and the first single man of
    /// marrying age from different households marry and move in, as in the
    /// original. With no empty house, nobody new marries.
    /// </summary>
    private void FormCouples()
    {
        VillagerStore store = Store;
        for (int house = 0; house < _buildings.Slots.HighWater; house++)
        {
            // A boarding house's spare room is not a home of their own (task 9.2).
            if (!_buildings.Slots.IsAlive(house) || !_buildings.IsHouse(house) || _residents[house] != 0 || _buildings.DefOf(house).IsBoardingHouse)
            {
                continue;
            }

            int woman = FindSingle(Sex.Female, -1);
            int man = woman < 0 ? -1 : FindSingle(Sex.Male, store.Family[woman]);
            if (man < 0)
            {
                return; // nobody left to pair
            }

            Marry(woman, man);

            // The wedding cheers both families, and the couple.
            Rejoice(store.Family[woman], _now);
            Rejoice(store.Family[man], _now);
            int family = NewFamily();
            int generation = _buildings.Slots.IdOf(house).Generation;
            foreach (int person in (ReadOnlySpan<int>)[woman, man])
            {
                store.Family[person] = family;
                store.Home[person] = house;
                store.HomeGeneration[person] = generation;
            }

            _residents[house] += 2;
            Rejoice(family, _now);
        }
    }

    private int FindSingle(Sex sex, int notFamily)
    {
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot)
                && store.Sex[slot] == sex
                && store.Family[slot] != notFamily
                && SpouseOf(slot) < 0
                && AgeOf(slot) >= Population.MarriageAge
                && AgeOf(slot) < Population.ElderAge
                && !WouldLeaveChildAlone(slot))
            {
                return slot;
            }
        }

        return -1;
    }

    /// <summary>
    /// A single parent does not move out to marry while it would leave a
    /// small child at home with nobody old enough to fetch firewood and food
    /// (they froze by a cold hearth with the stores full).
    /// </summary>
    private bool WouldLeaveChildAlone(int slot)
    {
        VillagerStore store = Store;
        int home = HomeOf(slot);
        if (home < 0)
        {
            return false;
        }

        bool child = false;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other == slot || !store.Slots.IsAlive(other) || HomeOf(other) != home)
            {
                continue;
            }

            if (AgeOf(other) >= Population.ChildWorkAge)
            {
                return false; // someone else at home looks after them
            }

            child = true;
        }

        return child;
    }

    private void WritePopulation(BinaryWriter writer) => _populationRng.Write(writer);

    private void ReadPopulation(BinaryReader reader) => _populationRng = Rng.Read(reader);

    private void AddPopulationTo(ref StateHasher hasher) => _populationRng.AddTo(ref hasher);
}
