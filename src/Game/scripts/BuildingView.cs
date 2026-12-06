using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws buildings. There are few of them, so each gets its own nodes. A
/// storage building also shows stacks of goods that grow as it fills, so the
/// player can see at a glance where things pile up.
/// </summary>
public partial class BuildingView : Node3D
{
    private const double GoodsRefreshSeconds = 0.5;
    private const float StackHeight = 0.7f;

    private readonly Dictionary<int, Entry> _entries = [];
    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private Mesh _cart = null!;
    private Mesh _stackMesh = null!;
    private StandardMaterial3D _material = null!;
    private StandardMaterial3D _platformMaterial = null!;
    private Color[] _resourceColors = [];
    private int _seenVersion = -1;
    private double _sinceGoods = GoodsRefreshSeconds;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        _cart = MeshLibrary.Cart();
        _stackMesh = MeshLibrary.GoodsStack();
        _material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
        _platformMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.43f, 0.28f), Roughness = 1f };

        GameData data = simulation.Data;
        _resourceColors = new Color[data.Resources.Count];
        for (int i = 0; i < _resourceColors.Length; i++)
        {
            _resourceColors[i] = data.Resources[i].Id switch
            {
                "log" => new Color(0.45f, 0.31f, 0.18f),
                "stone" => new Color(0.62f, 0.62f, 0.6f),
                "iron" => new Color(0.48f, 0.3f, 0.22f),
                "firewood" => new Color(0.62f, 0.47f, 0.3f),
                "tool" => new Color(0.5f, 0.52f, 0.55f),
                _ => new Color(0.75f, 0.6f, 0.35f),
            };
        }
    }

    public override void _Process(double delta)
    {
        BuildingStore buildings = _simulation.Buildings;
        if (buildings.Version != _seenVersion)
        {
            Rebuild();
            _seenVersion = buildings.Version;
            _sinceGoods = GoodsRefreshSeconds;
        }

        _sinceGoods += delta;
        if (_sinceGoods >= GoodsRefreshSeconds)
        {
            _sinceGoods = 0;
            foreach ((int slot, Entry entry) in _entries)
            {
                UpdateGoods(slot, entry);
            }
        }
    }

    private void Rebuild()
    {
        BuildingStore buildings = _simulation.Buildings;
        foreach ((int slot, Entry entry) in _entries.ToArray())
        {
            if (!buildings.Slots.IsAlive(slot) || buildings.Slots.IdOf(slot).Generation != entry.Generation)
            {
                entry.Root.QueueFree();
                _entries.Remove(slot);
            }
        }

        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && !_entries.ContainsKey(slot))
            {
                _entries[slot] = Create(slot);
            }
        }
    }

    private Entry Create(int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        BuildingDef def = buildings.DefOf(slot);
        (int x, int y, int width, int height) = buildings.RectOf(slot);
        float ground = GroundHeight(x, y, width, height);
        var root = new Node3D { Name = $"{def.Id}_{slot}", Position = new Vector3(x, ground, y) };
        AddChild(root);

        MultiMeshInstance3D? goods = null;
        if (def.Id == GameData.SettlersCartId)
        {
            root.AddChild(new MeshInstance3D { Mesh = _cart, MaterialOverride = _material });
        }
        else
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(width - 0.1f, 0.06f, height - 0.1f) },
                MaterialOverride = _platformMaterial,
                Position = new Vector3(width * 0.5f, 0.03f, height * 0.5f),
            });
        }

        if (def.StorageCapacityPerCell > 0)
        {
            goods = new MultiMeshInstance3D
            {
                Multimesh = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseColors = true,
                    Mesh = _stackMesh,
                    InstanceCount = width * height,
                    VisibleInstanceCount = 0,
                },
                MaterialOverride = _material,
            };
            root.AddChild(goods);
        }

        var entry = new Entry(root, goods, buildings.Slots.IdOf(slot).Generation);
        UpdateGoods(slot, entry);
        return entry;
    }

    /// <summary>One stack per cell, filled in order; colour of the resource with most weight.</summary>
    private void UpdateGoods(int slot, Entry entry)
    {
        if (entry.Goods is null)
        {
            return;
        }

        BuildingStore buildings = _simulation.Buildings;
        if (!buildings.Slots.IsAlive(slot))
        {
            return;
        }

        (int _, int _, int width, int height) = buildings.RectOf(slot);
        int cells = width * height;
        int capacity = Math.Max(1, buildings.Capacity(slot));
        float fill = buildings.StoredWeight(slot) / (float)capacity;
        float exactStacks = fill * cells;
        int stacks = Math.Min(cells, Mathf.CeilToInt(exactStacks));

        int dominant = 0;
        int dominantWeight = -1;
        for (int r = 0; r < _resourceColors.Length; r++)
        {
            int weight = buildings.AmountOf(slot, r) * _simulation.Data.Resources[r].Weight;
            if (weight > dominantWeight)
            {
                dominantWeight = weight;
                dominant = r;
            }
        }

        MultiMesh multimesh = entry.Goods.Multimesh;
        for (int i = 0; i < stacks; i++)
        {
            float heightScale = i == stacks - 1 ? Math.Max(0.2f, exactStacks - (stacks - 1)) : 1f;
            var basis = Basis.Identity.Scaled(new Vector3(1f, StackHeight * heightScale, 1f));
            multimesh.SetInstanceTransform(i, new Transform3D(basis, new Vector3(i % width, 0f, i / width)));
            multimesh.SetInstanceColor(i, _resourceColors[dominant]);
        }

        multimesh.VisibleInstanceCount = stacks;
    }

    private float GroundHeight(int x, int y, int width, int height)
    {
        float sum = 0f;
        for (int cy = 0; cy < height; cy++)
        {
            for (int cx = 0; cx < width; cx++)
            {
                sum += _picker.HeightAt(x + cx + 0.5f, y + cy + 0.5f);
            }
        }

        return sum / (width * height);
    }

    private sealed record Entry(Node3D Root, MultiMeshInstance3D? Goods, int Generation);
}
