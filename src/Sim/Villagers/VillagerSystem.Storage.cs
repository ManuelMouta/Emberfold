using Emberfold.Sim.Buildings;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Room for goods (task 24.1): nobody sets out to pick something up that
/// nothing would take, and whoever ends up with such a load sets it down
/// instead of standing with it for good.
/// </summary>
public sealed partial class VillagerSystem
{
    private const byte RoomUnknown = 0;
    private const byte RoomYes = 1;
    private const byte RoomNo = 2;

    // Whether a unit of each resource has somewhere to go, asked at most once per tick.
    private long _roomTick = -1;
    private byte[] _room = [];

    private bool HasDestination(int resource, long tick)
    {
        if (_roomTick != tick)
        {
            _roomTick = tick;
            if (_room.Length < _data.Resources.Count)
            {
                _room = new byte[_data.Resources.Count];
            }

            Array.Clear(_room);
        }

        if (_room[resource] == RoomUnknown)
        {
            _room[resource] = _buildings.HasRoomFor(resource) || _buildings.AnySiteMissing(resource) ? RoomYes : RoomNo;
        }

        return _room[resource] == RoomYes;
    }

    /// <summary>
    /// Empties hands that nothing will take from: into the villager's own
    /// workplace when it has room (carried off from there once storage has),
    /// otherwise the load is lost, as when a villager dies.
    /// </summary>
    private void SetDownLoad(int slot)
    {
        VillagerStore store = Store;
        int workplace = WorkplaceOf(slot);
        if (workplace >= 0)
        {
            _buildings.Deposit(workplace, store.CarryResource[slot], store.CarryAmount[slot]);
        }

        if (SiteStillValid(slot))
        {
            _buildings.Unreserve(store.SiteSlot[slot], store.SiteResource[slot], store.SiteAmount[slot]);
        }

        ClearSitePromise(slot);
        store.CarryAmount[slot] = 0;
        store.CarryResource[slot] = -1;
    }
}
