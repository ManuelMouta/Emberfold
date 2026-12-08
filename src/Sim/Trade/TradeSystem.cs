using Banished2.Sim.Buildings;
using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;

namespace Banished2.Sim.Trade;

/// <summary>What a merchant offers on one line. Values are part of the save format.</summary>
public enum OfferKind : byte
{
    None = 0,

    /// <summary>A resource (index into the resources).</summary>
    Goods = 1,

    /// <summary>The seeds of a crop (index into the crops).</summary>
    Seeds = 2,

    /// <summary>The saplings of a fruit tree (index into the orchard trees).</summary>
    Saplings = 3,

    /// <summary>Live animals (index into the livestock kinds).</summary>
    Animals = 4,
}

/// <summary>
/// Trading posts (tasks 11.2 and 11.3): the goods the player wants kept at each
/// post, the merchant moored there (if any) with what it offers, and the order
/// for its next visit. State per building slot, checked against the slot's
/// generation so a new post never inherits an old one's.
/// </summary>
public sealed class TradeSystem
{
    /// <summary>Lines a merchant offers at most (goods, seeds or animals, and an order).</summary>
    public const int MaxOffers = 16;

    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly int _resourceCount;
    private Rng _rng;

    private int[] _generation = [];
    private int[] _target = [];
    private byte[] _merchant = [];
    private long[] _until = [];
    private long[] _nextVisit = [];
    private byte[] _offerKind = [];
    private int[] _offerIndex = [];
    private int[] _offerAmount = [];
    private bool[] _offerMarkup = [];
    private byte[] _orderKind = [];
    private int[] _orderIndex = [];
    private int[] _orderAmount = [];

    public TradeSystem(GameData data, BuildingStore buildings, ulong worldSeed)
    {
        _data = data;
        _buildings = buildings;
        _resourceCount = data.Resources.Count;
        _rng = Rng.ForStream(worldSeed, RngStream.Trade);
        buildings.Slots.Grown += Resize;
        Resize(buildings.Slots.Capacity);
    }

    private TradeConfig Config => _data.Config.Trade;

    // --- Reading -----------------------------------------------------------------------

    /// <summary>Units of a resource the player wants kept at a post.</summary>
    public int TargetOf(int post, int resource) => Current(post) ? _target[(post * _resourceCount) + resource] : 0;

    /// <summary>The merchant kind moored at a post (index into the merchants), or -1.</summary>
    public int MerchantAt(int post) => Current(post) ? _merchant[post] - 1 : -1;

    /// <summary>Tick the merchant at a post sails away.</summary>
    public long LeavesAt(int post) => _until[post];

    /// <summary>Tick of the next merchant's visit (when none is moored).</summary>
    public long NextVisit(int post) => _nextVisit[post];

    internal Progress.SkillTree? Tree { get; set; }

    public OfferKind OfferKindOf(int post, int line) => Current(post) ? (OfferKind)_offerKind[(post * MaxOffers) + line] : OfferKind.None;

    public int OfferIndex(int post, int line) => _offerIndex[(post * MaxOffers) + line];

    public int OfferAmount(int post, int line) => _offerAmount[(post * MaxOffers) + line];

    /// <summary>An ordered line: it costs the order markup.</summary>
    public bool OfferIsOrder(int post, int line) => _offerMarkup[(post * MaxOffers) + line];

    /// <summary>The order waiting for the next visit at a post.</summary>
    public (OfferKind Kind, int Index, int Amount) OrderAt(int post) =>
        Current(post) ? ((OfferKind)_orderKind[post], _orderIndex[post], _orderAmount[post]) : (OfferKind.None, 0, 0);

    /// <summary>What one unit of an offer's kind is worth (with the order markup if ordered, truncated).</summary>
    public int UnitValue(OfferKind kind, int index, bool ordered)
    {
        int value = kind switch
        {
            OfferKind.Goods => _data.Resources[index].TradeValue,
            OfferKind.Seeds or OfferKind.Saplings => Config.SeedValue,
            OfferKind.Animals => _data.Config.Livestock.Animals[index].TradeValue,
            _ => 0,
        };
        // Task 21.8: better prices, and orders without the surcharge.
        value = ((value * (100 - (Tree?.Of(SkillEffect.Prices) ?? 0))) + 99) / 100;
        int markup = Config.OrderMarkupPercent * (100 - (Tree?.Of(SkillEffect.OrderMarkup) ?? 0)) / 100;
        return ordered ? value * (100 + markup) / 100 : value;
    }

    /// <summary>Whether the merchant at a post takes a resource in payment.</summary>
    public bool Buys(int post, int resource)
    {
        int merchant = MerchantAt(post);
        return merchant >= 0 && _data.Resources[resource].TradeValue > 0
            && Array.IndexOf(Config.Merchants[merchant].Buys, _data.Resources[resource].Category) >= 0;
    }

    private bool Current(int post) =>
        _buildings.Slots.IsAlive(post) && _generation[post] == _buildings.Slots.IdOf(post).Generation && _buildings.DefOf(post).IsTradingPost;

    // --- Changing (through commands) ---------------------------------------------------------

    internal void SetTarget(int post, int resource, int amount)
    {
        Claim(post);
        _target[(post * _resourceCount) + resource] = Math.Clamp(amount, 0, 9999);
    }

    internal void Dismiss(int post, long tick, EventBuffer events)
    {
        if (MerchantAt(post) < 0)
        {
            return;
        }

        Leave(post, tick, events);
    }

    internal void PlaceOrder(int post, OfferKind kind, int index, int amount)
    {
        Claim(post);
        _orderKind[post] = (byte)kind;
        _orderIndex[post] = index;
        _orderAmount[post] = amount;
    }

    /// <summary>Takes an amount off an offered line (after a trade).</summary>
    internal void TakeFromOffer(int post, int line, int amount) => _offerAmount[(post * MaxOffers) + line] -= amount;

    // --- Visits -------------------------------------------------------------------------

    /// <summary>Once a day: merchants arrive at posts whose time has come, and leave when their stay is over.</summary>
    internal void UpdateDay(long tick, int ticksPerDay, Farming.SeedBank seeds, EventBuffer events, Func<long, bool> illness)
    {
        for (int post = 0; post < _buildings.Slots.HighWater; post++)
        {
            if (!_buildings.Slots.IsAlive(post) || !_buildings.IsComplete(post) || !_buildings.DefOf(post).IsTradingPost)
            {
                continue;
            }

            if (_generation[post] != _buildings.Slots.IdOf(post).Generation)
            {
                Claim(post);
            }

            if (_nextVisit[post] == 0)
            {
                _nextVisit[post] = tick + ((long)Config.FirstVisitDays * ticksPerDay);
            }

            if (_merchant[post] != 0 && tick >= _until[post])
            {
                Leave(post, tick, events);
            }
            else if (_merchant[post] == 0 && tick >= _nextVisit[post] && Config.Merchants.Length > 0)
            {
                Arrive(post, tick, ticksPerDay, seeds, events);
                if (_rng.NextInt(10000) < Config.IllnessPer10000)
                {
                    illness(tick);
                }
            }
        }
    }

    private void Arrive(int post, long tick, int ticksPerDay, Farming.SeedBank seeds, EventBuffer events)
    {
        int total = 0;
        foreach (MerchantDef merchant in Config.Merchants)
        {
            total += merchant.Weight;
        }

        int pick = _rng.NextInt(Math.Max(1, total));
        int kind = 0;
        while (kind < Config.Merchants.Length - 1 && pick >= Config.Merchants[kind].Weight)
        {
            pick -= Config.Merchants[kind].Weight;
            kind++;
        }

        Moor(post, kind, tick, ticksPerDay, seeds, events);
    }

    /// <summary>A merchant of a given kind moors at a post now (tests, and the end of <see cref="Arrive"/>).</summary>
    internal void Moor(int post, int kind, long tick, int ticksPerDay, Farming.SeedBank seeds, EventBuffer events)
    {
        Claim(post);
        _merchant[post] = (byte)(kind + 1);
        _until[post] = tick + ((long)Config.StayDays * ticksPerDay);
        Stock(post, Config.Merchants[kind], seeds);
        events.Add(new SimEvent(SimEventType.MerchantArrived, tick, kind, post));
    }

    private void Leave(int post, long tick, EventBuffer events)
    {
        int kind = _merchant[post] - 1;
        _merchant[post] = 0;
        Array.Clear(_offerKind, post * MaxOffers, MaxOffers);
        Array.Clear(_offerAmount, post * MaxOffers, MaxOffers);
        Array.Clear(_offerMarkup, post * MaxOffers, MaxOffers);
        int ticksPerDay = _data.Config.Time.TicksPerDay;
        _nextVisit[post] = tick + ((long)_rng.NextInt(Config.VisitEveryDaysMin, Config.VisitEveryDaysMax + 1) * ticksPerDay * 100 / (100 + (Tree?.Of(SkillEffect.Merchants) ?? 0)));
        events.Add(new SimEvent(SimEventType.MerchantLeft, tick, kind, post));
    }

    /// <summary>What a merchant brings: lots of goods it sells, seeds or saplings the village lacks, animals; and the order.</summary>
    private void Stock(int post, MerchantDef merchant, Farming.SeedBank seeds)
    {
        int first = post * MaxOffers;
        Array.Clear(_offerKind, first, MaxOffers);
        Array.Clear(_offerAmount, first, MaxOffers);
        Array.Clear(_offerMarkup, first, MaxOffers);
        int line = 0;

        // The order placed for this visit comes first, at its markup.
        if (_orderKind[post] != 0 && _orderAmount[post] > 0)
        {
            SetLine(first + line++, (OfferKind)_orderKind[post], _orderIndex[post], _orderAmount[post], markup: true);
            _orderKind[post] = 0;
            _orderAmount[post] = 0;
        }

        if (merchant.SellsSeeds)
        {
            int crops = _data.Config.Farming.Crops.Length;
            int trees = _data.Config.Orchard.Trees.Length;
            for (int i = 0; i < crops && line < MaxOffers; i++)
            {
                if (!seeds.Knows(i))
                {
                    SetLine(first + line++, OfferKind.Seeds, i, 1, markup: false);
                }
            }

            for (int i = 0; i < trees && line < MaxOffers; i++)
            {
                if (!seeds.KnowsTree(i))
                {
                    SetLine(first + line++, OfferKind.Saplings, i, 1, markup: false);
                }
            }
        }

        if (merchant.SellsLivestock)
        {
            for (int i = 0; i < _data.Config.Livestock.Animals.Length && line < MaxOffers; i++)
            {
                SetLine(first + line++, OfferKind.Animals, i, _rng.NextInt(2, 7), markup: false);
            }
        }

        // Lots of goods: a few kinds it sells, picked at random, each worth a random value.
        for (int lot = 0; lot < Config.GoodsPerVisit && line < MaxOffers; lot++)
        {
            int resource = PickSold(merchant);
            if (resource < 0)
            {
                break;
            }

            bool already = false;
            for (int l = 0; l < line; l++)
            {
                already |= _offerKind[first + l] == (byte)OfferKind.Goods && _offerIndex[first + l] == resource && !_offerMarkup[first + l];
            }

            if (!already)
            {
                int value = _rng.NextInt(Config.LotValueMin, Config.LotValueMax + 1);
                SetLine(first + line++, OfferKind.Goods, resource, Math.Max(1, value / _data.Resources[resource].TradeValue), markup: false);
            }
        }
    }

    private int PickSold(MerchantDef merchant)
    {
        int count = 0;
        for (int r = 0; r < _resourceCount; r++)
        {
            count += Sells(merchant, r) ? 1 : 0;
        }

        if (count == 0)
        {
            return -1;
        }

        int nth = _rng.NextInt(count);
        for (int r = 0; r < _resourceCount; r++)
        {
            if (Sells(merchant, r) && nth-- == 0)
            {
                return r;
            }
        }

        return -1;
    }

    private bool Sells(MerchantDef merchant, int resource) =>
        _data.Resources[resource].TradeValue > 0 && Array.IndexOf(merchant.Sells, _data.Resources[resource].Category) >= 0;

    private void SetLine(int at, OfferKind kind, int index, int amount, bool markup)
    {
        _offerKind[at] = (byte)kind;
        _offerIndex[at] = index;
        _offerAmount[at] = amount;
        _offerMarkup[at] = markup;
    }

    /// <summary>Makes the state of a slot belong to the post now in it (a new post starts with nothing).</summary>
    private void Claim(int post)
    {
        int generation = _buildings.Slots.IdOf(post).Generation;
        if (_generation[post] == generation)
        {
            return;
        }

        _generation[post] = generation;
        Array.Clear(_target, post * _resourceCount, _resourceCount);
        _merchant[post] = 0;
        _until[post] = 0;
        _nextVisit[post] = 0;
        Array.Clear(_offerKind, post * MaxOffers, MaxOffers);
        Array.Clear(_offerIndex, post * MaxOffers, MaxOffers);
        Array.Clear(_offerAmount, post * MaxOffers, MaxOffers);
        Array.Clear(_offerMarkup, post * MaxOffers, MaxOffers);
        _orderKind[post] = 0;
        _orderIndex[post] = 0;
        _orderAmount[post] = 0;
    }

    // --- Saving ---------------------------------------------------------------------------

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        int count = _buildings.Slots.HighWater;
        writer.Write(count);
        for (int post = 0; post < count; post++)
        {
            writer.Write(_generation[post]);
            for (int r = 0; r < _resourceCount; r++)
            {
                writer.Write(_target[(post * _resourceCount) + r]);
            }

            writer.Write(_merchant[post]);
            writer.Write(_until[post]);
            writer.Write(_nextVisit[post]);
            for (int line = 0; line < MaxOffers; line++)
            {
                int at = (post * MaxOffers) + line;
                writer.Write(_offerKind[at]);
                writer.Write(_offerIndex[at]);
                writer.Write(_offerAmount[at]);
                writer.Write(_offerMarkup[at]);
            }

            writer.Write(_orderKind[post]);
            writer.Write(_orderIndex[post]);
            writer.Write(_orderAmount[post]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        int count = reader.ReadInt32();
        if (count < 0 || count > _buildings.Slots.Capacity)
        {
            throw new InvalidDataException("Corrupted trade table.");
        }

        for (int post = 0; post < count; post++)
        {
            _generation[post] = reader.ReadInt32();
            for (int r = 0; r < _resourceCount; r++)
            {
                _target[(post * _resourceCount) + r] = reader.ReadInt32();
            }

            _merchant[post] = reader.ReadByte();
            _until[post] = reader.ReadInt64();
            _nextVisit[post] = reader.ReadInt64();
            for (int line = 0; line < MaxOffers; line++)
            {
                int at = (post * MaxOffers) + line;
                _offerKind[at] = reader.ReadByte();
                _offerIndex[at] = reader.ReadInt32();
                _offerAmount[at] = reader.ReadInt32();
                _offerMarkup[at] = reader.ReadBoolean();
            }

            _orderKind[post] = reader.ReadByte();
            _orderIndex[post] = reader.ReadInt32();
            _orderAmount[post] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        int count = _buildings.Slots.HighWater;
        hasher.Add<int>(_generation.AsSpan(0, count));
        hasher.Add<int>(_target.AsSpan(0, count * _resourceCount));
        hasher.Add<byte>(_merchant.AsSpan(0, count));
        hasher.Add<long>(_until.AsSpan(0, count));
        hasher.Add<long>(_nextVisit.AsSpan(0, count));
        hasher.Add<byte>(_offerKind.AsSpan(0, count * MaxOffers));
        hasher.Add<int>(_offerIndex.AsSpan(0, count * MaxOffers));
        hasher.Add<int>(_offerAmount.AsSpan(0, count * MaxOffers));
        hasher.Add<bool>(_offerMarkup.AsSpan(0, count * MaxOffers));
        hasher.Add<byte>(_orderKind.AsSpan(0, count));
        hasher.Add<int>(_orderIndex.AsSpan(0, count));
        hasher.Add<int>(_orderAmount.AsSpan(0, count));
    }

    private void Resize(int capacity)
    {
        Array.Resize(ref _generation, capacity);
        Array.Resize(ref _target, capacity * _resourceCount);
        Array.Resize(ref _merchant, capacity);
        Array.Resize(ref _until, capacity);
        Array.Resize(ref _nextVisit, capacity);
        Array.Resize(ref _offerKind, capacity * MaxOffers);
        Array.Resize(ref _offerIndex, capacity * MaxOffers);
        Array.Resize(ref _offerAmount, capacity * MaxOffers);
        Array.Resize(ref _offerMarkup, capacity * MaxOffers);
        Array.Resize(ref _orderKind, capacity);
        Array.Resize(ref _orderIndex, capacity);
        Array.Resize(ref _orderAmount, capacity);
    }
}
