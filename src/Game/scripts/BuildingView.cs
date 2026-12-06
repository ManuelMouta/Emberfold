using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.World;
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
    private StandardMaterial3D _fieldMaterial = null!;
    private StandardMaterial3D _ghostMaterial = null!;
    private StandardMaterial3D _roadSiteMaterial = null!;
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
        _fieldMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.32f, 0.2f), Roughness = 1f };
        _ghostMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 0.75f, 0.95f, 0.35f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _roadSiteMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.85f, 0.7f, 0.4f, 0.5f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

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
            if (!buildings.Slots.IsAlive(slot)
                || buildings.Slots.IdOf(slot).Generation != entry.Generation
                || buildings.StateOf(slot) != entry.State)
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
        BuildState state = buildings.StateOf(slot);
        (int x, int y, int width, int height) = buildings.RectOf(slot);
        float ground = GroundHeight(x, y, width, height);
        var root = new Node3D { Name = $"{def.Id}_{slot}", Position = new Vector3(x, ground, y) };
        AddChild(root);

        // Models are made for the unrotated footprint; a pivot at the centre turns them.
        int rotation = buildings.RotationOf(slot);
        var pivot = new Node3D { Position = new Vector3(width * 0.5f, 0f, height * 0.5f), RotationDegrees = new Vector3(0f, -90f * rotation, 0f) };
        root.AddChild(pivot);
        int modelWidth = rotation % 2 == 0 ? width : height;
        int modelHeight = rotation % 2 == 0 ? height : width;
        var origin = new Vector3(-modelWidth * 0.5f, 0f, -modelHeight * 0.5f);

        Node3D? model = null;
        if (state == BuildState.Clearing || def.BecomesRoad != RoadKind.None)
        {
            // Planned: a translucent footprint until the ground is clear (roads and bridges until finished).
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(width - 0.1f, 0.05f, height - 0.1f) },
                MaterialOverride = def.BecomesRoad != RoadKind.None ? _roadSiteMaterial : _ghostMaterial,
                Position = new Vector3(width * 0.5f, def.Shape == PlacementShape.Bridge ? 0.3f : 0.06f, height * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        else if (def.Id == GameData.SettlersCartId)
        {
            root.AddChild(new MeshInstance3D { Mesh = _cart, MaterialOverride = _material });
        }
        else if (MeshLibrary.Building(def.Id, modelWidth, modelHeight) is { } mesh)
        {
            var instance = new MeshInstance3D { Mesh = mesh, MaterialOverride = _material, Position = origin };
            pivot.AddChild(instance);
            model = instance;
            if (state == BuildState.Building)
            {
                pivot.AddChild(new MeshInstance3D { Mesh = MeshLibrary.Scaffold(modelWidth, modelHeight), MaterialOverride = _material, Position = origin });
                instance.Scale = new Vector3(1f, Math.Max(0.04f, buildings.Progress(slot)), 1f);
            }
        }
        else
        {
            // Flat buildings: stockpile planks, ploughed field.
            bool field = def.Id == "crop_field";
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(width - 0.1f, 0.06f, height - 0.1f) },
                MaterialOverride = field ? _fieldMaterial : _platformMaterial,
                Position = new Vector3(width * 0.5f, 0.03f, height * 0.5f),
            });
        }

        MultiMeshInstance3D? goods = null;
        if (def.StorageCapacityPerCell > 0 && state == BuildState.Complete)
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

        var entry = new Entry(root, goods, model, buildings.Slots.IdOf(slot).Generation, state);
        UpdateGoods(slot, entry);
        return entry;
    }

    /// <summary>One stack per cell, filled in order; colour of the resource with most weight.</summary>
    private void UpdateGoods(int slot, Entry entry)
    {
        // Buildings under construction rise as the work advances.
        if (entry.State == BuildState.Building && entry.Model is { } model && _simulation.Buildings.Slots.IsAlive(slot))
        {
            model.Scale = new Vector3(1f, Math.Max(0.04f, _simulation.Buildings.Progress(slot)), 1f);
        }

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

    private sealed record Entry(Node3D Root, MultiMeshInstance3D? Goods, Node3D? Model, int Generation, BuildState State);
}
