using Emberfold.Sim.Data;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Sanitation and crowding (task 32.3): the chance to catch a waterborne illness depends on
/// whether the home has a well within reach and on how full it is. Nothing is stored: it is all
/// worked out from the positions of the buildings and the residents when someone is exposed.
/// </summary>
public sealed partial class VillagerSystem
{
    private const int WellFields = 5;

    // x, y, width, height, reach of each finished well; reused, so exposing someone allocates nothing.
    private int[] _wells = new int[16 * WellFields];
    private int _wellCount;

    private SanitationConfig Sanitation => _data.Config.Disease.Sanitation;

    /// <summary>Lists the finished wells (call before <see cref="SanitationPercent"/>, once per round of exposure).</summary>
    private void CollectWells()
    {
        _wellCount = 0;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || !_buildings.DefOf(b).WaterSource)
            {
                continue;
            }

            if ((_wellCount + 1) * WellFields > _wells.Length)
            {
                Array.Resize(ref _wells, _wells.Length * 2);
            }

            (int x, int y, int w, int h) = _buildings.RectOf(b);
            int at = _wellCount++ * WellFields;
            _wells[at] = x;
            _wells[at + 1] = y;
            _wells[at + 2] = w;
            _wells[at + 3] = h;
            _wells[at + 4] = _buildings.DefOf(b).HappinessRadius;
        }
    }

    /// <summary>Whether a finished well is within reach of the house (as for the happiness a well gives).</summary>
    private bool WellCovers(int house)
    {
        (int hx, int hy, int hw, int hh) = _buildings.RectOf(house);
        for (int i = 0; i < _wellCount; i++)
        {
            int at = i * WellFields;
            int dx = Math.Max(0, Math.Max(_wells[at] - (hx + hw), hx - (_wells[at] + _wells[at + 2])));
            int dy = Math.Max(0, Math.Max(_wells[at + 1] - (hy + hh), hy - (_wells[at + 1] + _wells[at + 3])));
            if (Math.Max(dx, dy) <= _wells[at + 4])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How full a house is, in percent of its capacity (never above 100).</summary>
    private int FullnessOf(int house)
    {
        int capacity = Math.Max(1, _buildings.DefOf(house).HousingCapacity);
        int residents = house < _residents.Length ? _residents[house] : 0;
        return Math.Min(100, residents * 100 / capacity);
    }

    /// <summary>
    /// The factor, in percent, on a villager's chance to catch a waterborne illness: the well near
    /// home times the crowding of the house. Somebody with no home counts as having no well and a full house.
    /// </summary>
    private int SanitationPercent(int slot)
    {
        SanitationConfig rules = Sanitation;
        int house = HomeOf(slot);
        if (house < 0)
        {
            return rules.NoWellPercent * rules.CrowdedPercent / 100;
        }

        int water = WellCovers(house) ? rules.WellPercent : rules.NoWellPercent;
        int crowding = rules.SparePercent + ((rules.CrowdedPercent - rules.SparePercent) * FullnessOf(house) / 100);
        return water * crowding / 100;
    }

    /// <summary>The factor on the chance of a waterborne illness for this villager, in percent (100: the usual).</summary>
    public int SanitationPercentOf(int slot)
    {
        CollectWells();
        return SanitationPercent(slot);
    }

    /// <summary>Whether a well is within reach of a house (for the house panel).</summary>
    public bool HasWellNear(int house)
    {
        CollectWells();
        return WellCovers(house);
    }

    /// <summary>Whether a house is crowded enough for the panel to say so.</summary>
    public bool IsCrowded(int house) => FullnessOf(house) >= Sanitation.CrowdedFrom;
}
