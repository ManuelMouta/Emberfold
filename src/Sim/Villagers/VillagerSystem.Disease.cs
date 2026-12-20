using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Illness (task 10.3): outbreaks now and then (more often when many are in
/// poor health), spread to neighbours at each disease's pace and in its
/// radius (more easily to the weak), patients who stop work, lose health at
/// home and may die at the end, and a hospital that takes them in: there they
/// do not spread it, do not lose health, and die less (less again with herbs).
/// </summary>
public sealed partial class VillagerSystem
{
    private Rng _healthRng;

    private DiseaseConfig Illness => _data.Config.Disease;

    /// <summary>The villager's illness (index into the disease list), or -1 when well.</summary>
    public int DiseaseOf(int slot) => Store.Disease[slot] - 1;

    /// <summary>In a hospital bed (quarantined).</summary>
    public bool InHospital(int slot) => Store.FrontKind(slot) == ActionType.Treat;

    /// <summary>Patients in a hospital's beds.</summary>
    public int PatientsIn(int hospital)
    {
        VillagerStore store = Store;
        int patients = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            patients += store.Slots.IsAlive(slot) && store.FrontKind(slot) == ActionType.Treat
                && store.ActionTarget[store.FrontIndex(slot)] == hospital ? 1 : 0;
        }

        return patients;
    }

    /// <summary>At the start of a month an illness may break out.</summary>
    private void MaybeOutbreak(long tick)
    {
        DiseaseConfig illness = Illness;
        VillagerStore store = Store;
        if (illness.Diseases.Length == 0 || store.Slots.Count == 0)
        {
            return;
        }

        int poor = 0;
        int threshold = Needs.MaxHealth * illness.PoorHealthBelowPercent / 100;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            poor += store.Slots.IsAlive(slot) && store.Health[slot] < threshold ? 1 : 0;
        }

        int chance = (illness.OutbreakPer10000 + (illness.PoorHealthExtraPer10000 * poor / store.Slots.Count)) * _outbreakPercent / 100;
        if (_healthRng.NextInt(10000) < chance)
        {
            StartOutbreak(tick);
        }
    }

    /// <summary>A merchant's crew brought an illness ashore (task 11.2): an outbreak starts.</summary>
    public bool IllnessFromVisitors(long tick)
    {
        if (Illness.Diseases.Length == 0 || Store.Slots.Count == 0)
        {
            return false;
        }

        StartOutbreak(tick);
        return true;
    }

    /// <summary>A newcomer brings an illness (by weight) with them (task 12.3).</summary>
    internal void InfectNewcomer(int slot, long tick)
    {
        DiseaseConfig illness = Illness;
        int total = 0;
        foreach (DiseaseDef disease in illness.Diseases)
        {
            total += disease.Weight;
        }

        if (total == 0)
        {
            return;
        }

        int pick = _healthRng.NextInt(total);
        int which = 0;
        while (which < illness.Diseases.Length - 1 && pick >= illness.Diseases[which].Weight)
        {
            pick -= illness.Diseases[which].Weight;
            which++;
        }

        Infect(slot, which, tick);
        Events.Add(new SimEvent(SimEventType.Outbreak, tick, which, slot));
    }

    /// <summary>An illness by weight, in a villager at random.</summary>
    private void StartOutbreak(long tick)
    {
        DiseaseConfig illness = Illness;
        VillagerStore store = Store;

        // Which illness: by weight. Who: a villager at random.
        int total = 0;
        foreach (DiseaseDef disease in illness.Diseases)
        {
            total += disease.Weight;
        }

        int pick = _healthRng.NextInt(Math.Max(1, total));
        int which = 0;
        while (which < illness.Diseases.Length - 1 && pick >= illness.Diseases[which].Weight)
        {
            pick -= illness.Diseases[which].Weight;
            which++;
        }

        int nth = _healthRng.NextInt(store.Slots.Count);
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && nth-- == 0)
            {
                Infect(slot, which, tick);
                Events.Add(new SimEvent(SimEventType.Outbreak, tick, which, slot));
                return;
            }
        }
    }

    /// <summary>Makes a villager ill (tests and outbreaks).</summary>
    public void Infect(int slot, int disease, long tick)
    {
        Store.Disease[slot] = (byte)(disease + 1);
        Store.SickUntil[slot] = tick + ((long)Illness.SickDays * _data.Config.Time.TicksPerDay);
    }

    /// <summary>One tick of an illness; false when the villager died of it.</summary>
    private bool UpdateDisease(int slot, long tick)
    {
        VillagerStore store = Store;
        int disease = store.Disease[slot] - 1;
        if (disease < 0)
        {
            return true;
        }

        DiseaseConfig illness = Illness;
        bool inHospital = InHospital(slot);
        if (tick >= store.SickUntil[slot])
        {
            return EndIllness(slot, disease, inHospital, tick);
        }

        if (inHospital)
        {
            return true;
        }

        if ((tick + slot) % illness.DamageEveryTicks == 0)
        {
            store.Health[slot]--;
        }

        DiseaseDef def = illness.Diseases[disease];
        long every = (long)def.SpreadEveryDays * _data.Config.Time.TicksPerDay;
        if ((tick + slot) % every == 0)
        {
            Spread(slot, disease, def, tick);
        }

        return true;
    }

    /// <summary>One chance for a patient to pass the illness on (tests).</summary>
    internal void SpreadFrom(int patient, long tick) =>
        Spread(patient, Store.Disease[patient] - 1, Illness.Diseases[Store.Disease[patient] - 1], tick);

    /// <summary>Neighbours in the disease's radius may catch it: the weaker, the likelier.</summary>
    private void Spread(int patient, int disease, DiseaseDef def, long tick)
    {
        VillagerStore store = Store;
        DiseaseConfig illness = Illness;
        int width = _grid.Width;
        int px = store.FromCell[patient] % width;
        int py = store.FromCell[patient] / width;
        int maxHealth = Needs.MaxHealth;
        if (def.Waterborne)
        {
            CollectWells();
        }

        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other == patient || !store.Slots.IsAlive(other) || store.Disease[other] != 0 || InHospital(other)
                || (store.ImmuneTo[other] == disease + 1 && tick < store.ImmuneUntil[other]))
            {
                continue;
            }

            int cell = store.FromCell[other];
            if (Math.Max(Math.Abs((cell % width) - px), Math.Abs((cell / width) - py)) > def.Radius)
            {
                continue;
            }

            int weakness = 100 - Math.Clamp(store.Health[other] * 100 / maxHealth, 0, 100);
            int chance = illness.CatchPercentHealthy + ((illness.CatchPercentWeak - illness.CatchPercentHealthy) * weakness / 100);
            if (def.Waterborne)
            {
                chance = chance * SanitationPercent(other) / 100;
            }

            if (_healthRng.NextInt(100) < chance)
            {
                Infect(other, disease, tick);
            }
        }
    }

    /// <summary>The end of an illness: death by the disease's odds (fewer in hospital, fewer with a herb), or cured and immune for a while.</summary>
    private bool EndIllness(int slot, int disease, bool inHospital, long tick)
    {
        VillagerStore store = Store;
        DiseaseConfig illness = Illness;
        int chance = 10000 / Math.Max(1, illness.Diseases[disease].DeathOneIn) * (100 - Bonus(SkillEffect.DiseaseDeath)) / 100;
        if (inHospital)
        {
            chance = chance * illness.HospitalDeathPercent / 100;
            if (UseHerb(store.FromCell[slot]))
            {
                chance = chance * illness.HerbDeathPercent / 100;
            }
        }

        if (_healthRng.NextInt(10000) < chance)
        {
            Kill(slot, tick, DeathCause.Disease);
            return false;
        }

        store.Disease[slot] = 0;
        store.ImmuneTo[slot] = (byte)(disease + 1);
        store.ImmuneUntil[slot] = tick + ((long)illness.ImmuneDays * _data.Config.Time.TicksPerDay);
        if (inHospital)
        {
            store.ClearPlan(slot);
        }

        return true;
    }

    /// <summary>The hospital uses a herb from the nearest storage, if there is one.</summary>
    private bool UseHerb(int cell)
    {
        int storage = FindStockOfCategory(cell, ResourceCategory.Medicine);
        if (storage < 0)
        {
            return false;
        }

        for (int r = 0; r < _data.Resources.Count; r++)
        {
            if (_data.Resources[r].Category == ResourceCategory.Medicine && _buildings.Withdraw(storage, r, 1) == 1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A patient stops working: to a hospital bed when very ill and one is
    /// free in a staffed hospital, otherwise home to rest a while.
    /// </summary>
    private bool PlanBeIll(int slot, int cell)
    {
        VillagerStore store = Store;
        if (store.Health[slot] * 100 < Needs.MaxHealth * Illness.HospitalBelowPercent)
        {
            for (int b = 0; b < _buildings.Slots.HighWater; b++)
            {
                if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || _buildings.DefOf(b).Beds <= 0
                    || !IsStaffed(b) || PatientsIn(b) >= _buildings.DefOf(b).Beds)
                {
                    continue;
                }

                int access = _buildings.AccessCell(b, cell);
                if (access >= 0)
                {
                    store.Enqueue(slot, ActionType.MoveTo, access, 0);
                    store.Enqueue(slot, ActionType.Treat, b, _buildings.Slots.IdOf(b).Generation);
                    return true;
                }
            }
        }

        int home = HomeOf(slot);
        int door = home < 0 ? -1 : _buildings.AccessCell(home, cell);
        if (door >= 0 && door != cell)
        {
            store.Enqueue(slot, ActionType.MoveTo, door, 0);
        }

        store.Enqueue(slot, ActionType.Rest, cell, 0, Illness.RestTicks);
        return true;
    }

    /// <summary>A tick in a hospital bed: stays until cured (the illness ends it), or leaves if the hospital is gone.</summary>
    private void Treat(int slot, int front)
    {
        VillagerStore store = Store;
        if (store.Disease[slot] == 0 || !_buildings.Slots.IsAlive(new EntityId(store.ActionTarget[front], store.ActionArg[front])))
        {
            store.PopFront(slot);
        }
    }

    private void WriteDisease(BinaryWriter writer) => _healthRng.Write(writer);

    private void ReadDisease(BinaryReader reader)
    {
        if (SaveFormat.Version >= 20)
        {
            _healthRng = Rng.Read(reader);
        }
    }

    private void AddDiseaseTo(ref StateHasher hasher) => _healthRng.AddTo(ref hasher);
}
