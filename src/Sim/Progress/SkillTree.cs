using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Progress;

/// <summary>Why a skill node cannot be taken, or Ok.</summary>
public enum SkillBuyResult
{
    Ok = 0,
    Owned,

    /// <summary>The other root was taken: this side is closed for good.</summary>
    OtherBranch,

    /// <summary>The node it grows from is not owned yet.</summary>
    NeedsParent,

    /// <summary>Another path from the same node is taken and no path is complete yet.</summary>
    FinishAPathFirst,

    NotEnoughTokens,
}

/// <summary>
/// The village's skill tree (task 21.8). Growth earns tokens (one for every so many
/// people above the starting number, counting the highest the village has been) and
/// tokens buy nodes that improve something for good.
/// </summary>
/// <remarks>
/// Every new game shuffles the tree (user's request): the shape, the costs and the two roots
/// stay, but the skills of each level swap places within their root, so the paths come
/// out differently. <see cref="Node"/> is a place in the tree, <see cref="Content"/> the skill
/// it holds in this game.
/// Saved state: the nodes owned, the highest population and the shuffle. Tokens are worked out from
/// those, and the bonuses are a table rebuilt from the nodes owned.
/// </remarks>
public sealed class SkillTree
{
    private readonly SkillTreeConfig _config;
    private readonly int _startingPeople;
    private readonly bool[] _owned;
    private readonly int[] _content;
    private readonly int[] _bonus = new int[Enum.GetValues<SkillEffect>().Length];
    private int _peak;

    public SkillTree(SkillTreeConfig config, int startingPeople)
    {
        _config = config;
        _startingPeople = startingPeople;
        _owned = new bool[config.Nodes.Length];
        _content = new int[config.Nodes.Length];
        for (int i = 0; i < _content.Length; i++)
        {
            _content[i] = i;
        }

        _peak = startingPeople;
    }

    public int ComboCount => _config.Combos.Length;

    public SkillComboDef Combo(int combo) => _config.Combos[combo];

    /// <summary>The skill held at a place, as an index of the data.</summary>
    public int SkillAt(int node) => _content[node];

    /// <summary>The place holding a skill in this game (the skill as an index of the data).</summary>
    public int PlaceOf(int skill) => Array.IndexOf(_content, skill);

    public bool ComboActive(int combo) =>
        _owned[PlaceOf(_config.Combos[combo].FirstIndex)] && _owned[PlaceOf(_config.Combos[combo].SecondIndex)];

    /// <summary>Whether one place is above the other on the same path (so one path buys both).</summary>
    public bool OnOnePath(int first, int second)
    {
        int low = _config.Nodes[first].Level > _config.Nodes[second].Level ? first : second;
        int high = low == first ? second : first;
        while (low >= 0 && low != high)
        {
            low = _config.Nodes[low].ParentIndex;
        }

        return low == high;
    }

    /// <summary>The skill a place in the tree holds in this game (its effect, amount, name and icon).</summary>
    public SkillNodeDef Content(int node) => _config.Nodes[_content[node]];

    /// <summary>
    /// A new game's tree: within each root, the skills of each level from 2 on swap places
    /// at random (the same seed, the same tree). The roots, the shape and the costs stay.
    /// </summary>
    internal void Shuffle(ulong seed)
    {
        Rng rng = Rng.ForStream(seed, RngStream.SkillTree);
        Span<int> places = stackalloc int[_content.Length];
        for (int root = 0; root < _content.Length; root++)
        {
            if (_config.Nodes[root].ParentIndex >= 0)
            {
                continue;
            }

            for (int level = 2; level <= 6; level++)
            {
                int count = 0;
                for (int i = 0; i < _content.Length; i++)
                {
                    if (_config.Nodes[i].Level == level && RootOf(i) == root)
                    {
                        places[count++] = i;
                    }
                }

                for (int k = count - 1; k > 0; k--)
                {
                    int j = rng.NextInt(k + 1);
                    (_content[places[k]], _content[places[j]]) = (_content[places[j]], _content[places[k]]);
                }
            }
        }

        Rebuild();
    }

    public int RootOf(int node)
    {
        while (_config.Nodes[node].ParentIndex >= 0)
        {
            node = _config.Nodes[node].ParentIndex;
        }

        return node;
    }

    public int Count => _owned.Length;

    public SkillNodeDef Node(int node) => _config.Nodes[node];

    public bool IsOwned(int node) => _owned[node];

    public int PeoplePerToken => _config.PeoplePerToken;

    public int TokensEarned => Math.Max(0, _peak - _startingPeople) / _config.PeoplePerToken;

    public int TokensSpent
    {
        get
        {
            int spent = 0;
            for (int i = 0; i < _owned.Length; i++)
            {
                spent += _owned[i] ? _config.Nodes[i].Cost : 0;
            }

            return spent;
        }
    }

    public int TokensFree => Math.Max(0, TokensEarned - TokensSpent);

    /// <summary>The population that brings the next token.</summary>
    public int PeopleForNextToken => _startingPeople + ((TokensEarned + 1) * _config.PeoplePerToken);

    /// <summary>The percent of an effect the village has (0 without the node).</summary>
    public int Of(SkillEffect effect) => _bonus[(int)effect];

    /// <summary>A value raised by an effect's percent.</summary>
    public int Raise(int value, SkillEffect effect) => (int)((long)value * (100 + _bonus[(int)effect]) / 100);

    /// <summary>A value lowered by an effect's percent.</summary>
    public int Lower(int value, SkillEffect effect) => (int)((long)value * Math.Max(0, 100 - _bonus[(int)effect]) / 100);

    /// <summary>
    /// A small amount times a percent, with the fraction spread over time: the salt (the
    /// tick, a cell number) decides whether this one rounds up, so that on average the
    /// percent is exact. Nothing random: the same salt gives the same amount.
    /// </summary>
    public static int Spread(int value, int percent, long salt) => (int)(((long)value * percent) + (((salt * 37) % 100 + 100) % 100)) / 100;

    public SkillBuyResult CanBuy(int node)
    {
        if (_owned[node])
        {
            return SkillBuyResult.Owned;
        }

        SkillNodeDef def = _config.Nodes[node];
        if (def.ParentIndex < 0)
        {
            for (int i = 0; i < _owned.Length; i++)
            {
                if (_owned[i] && _config.Nodes[i].ParentIndex < 0)
                {
                    return SkillBuyResult.OtherBranch;
                }
            }
        }
        else
        {
            if (ClosedRoot(node))
            {
                return SkillBuyResult.OtherBranch;
            }

            if (!_owned[def.ParentIndex])
            {
                return SkillBuyResult.NeedsParent;
            }

            if (!HasFullPath() && SiblingOwned(node))
            {
                return SkillBuyResult.FinishAPathFirst;
            }
        }

        return def.Cost > TokensFree ? SkillBuyResult.NotEnoughTokens : SkillBuyResult.Ok;
    }

    /// <summary>Whether the node hangs from the root that was not chosen.</summary>
    public bool ClosedRoot(int node)
    {
        int root = RootOf(node);
        for (int i = 0; i < _owned.Length; i++)
        {
            if (_owned[i] && _config.Nodes[i].ParentIndex < 0 && i != root)
            {
                return true;
            }
        }

        return false;
    }

    private bool SiblingOwned(int node)
    {
        for (int i = 0; i < _owned.Length; i++)
        {
            if (_owned[i] && i != node && _config.Nodes[i].ParentIndex == _config.Nodes[node].ParentIndex)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasFullPath()
    {
        int last = 0;
        foreach (SkillNodeDef node in _config.Nodes)
        {
            last = Math.Max(last, node.Level);
        }

        for (int i = 0; i < _owned.Length; i++)
        {
            if (_owned[i] && _config.Nodes[i].Level == last)
            {
                return true;
            }
        }

        return false;
    }

    internal void Buy(int node)
    {
        if (CanBuy(node) == SkillBuyResult.Ok)
        {
            _owned[node] = true;
            Rebuild();
        }
    }

    /// <summary>Gives a node without asking for tokens or parents (tests and measurements).</summary>
    internal void Grant(int node)
    {
        _owned[node] = true;
        Rebuild();
    }

    /// <summary>Daily: remembers the highest population and tells of a new token.</summary>
    internal void UpdateDay(int people, long tick, EventBuffer? events)
    {
        if (people <= _peak)
        {
            return;
        }

        int before = TokensEarned;
        _peak = people;
        if (TokensEarned > before)
        {
            events?.Add(new SimEvent(SimEventType.SkillTokenEarned, tick, TokensFree));
        }
    }

    private void Rebuild()
    {
        Array.Clear(_bonus);
        for (int i = 0; i < _owned.Length; i++)
        {
            if (_owned[i])
            {
                SkillNodeDef skill = Content(i);
                _bonus[(int)skill.Effect] += skill.Amount;
            }
        }

        for (int c = 0; c < _config.Combos.Length; c++)
        {
            if (ComboActive(c))
            {
                _bonus[(int)_config.Combos[c].Effect] += _config.Combos[c].Amount;
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_peak);
        writer.Write(_owned.Length);
        foreach (bool owned in _owned)
        {
            writer.Write(owned);
        }

        foreach (int content in _content)
        {
            writer.Write(content);
        }
    }

    internal void Read(BinaryReader reader, int version)
    {
        _peak = reader.ReadInt32();
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("Negative skill count.");
        }

        for (int i = 0; i < count; i++)
        {
            bool owned = reader.ReadBoolean();
            if (i < _owned.Length)
            {
                _owned[i] = owned;
            }
        }

        // From version 37 the shuffle is kept; before it, the tree was the same in every game.
        for (int i = 0; version >= 37 && i < count; i++)
        {
            int content = reader.ReadInt32();
            if (i < _content.Length)
            {
                _content[i] = content >= 0 && content < _content.Length ? content : i;
            }
        }

        Rebuild();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(_peak);
        foreach (bool owned in _owned)
        {
            hasher.Add(owned ? 1 : 0);
        }

        foreach (int content in _content)
        {
            hasher.Add(content);
        }
    }
}
