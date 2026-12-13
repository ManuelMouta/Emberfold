using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws buildings. There are few of them, so each gets its own nodes. A
/// storage building also shows stacks of goods that grow as it fills, so the
/// player can see at a glance where things pile up.
/// </summary>
public partial class BuildingView : Node3D
{
    private const double GoodsRefreshSeconds = 0.5;

    private readonly Dictionary<int, Entry> _entries = [];
    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private Mesh _cart = null!;
    private StandardMaterial3D _ghostMaterial = null!;
    private StandardMaterial3D _roadSiteMaterial = null!;
    private const int PileKinds = 5;
    private static readonly StringName RevealHeight = "reveal_height";
    private static readonly StringName HighlightParam = "highlight";
    private static readonly StringName BurnParam = "burn";

    /// <summary>The height a complete building is shown up to (none): the model shader's default.</summary>
    private const float WholeHeight = 1000f;

    /// <summary>Burning buildings whose model shows it (slots), to put back the ones that are out.</summary>
    private readonly List<int> _burning = [];
    private int _burnPass;

    /// <summary>How brightly the building under the cursor lights up; the selected one is at 1.</summary>
    private const float HoverLight = 0.45f;

    private const float PileHeight = 0.75f;

    /// <summary>No model is taller than this: a quick test before its faces are looked at.</summary>
    private const float TallestModel = 14f;
    private int[] _pileOfResource = [];
    private int _seenVersion = -1;
    private double _sinceGoods = GoodsRefreshSeconds;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        _cart = Art.BuildingModels.Get(GameData.SettlersCartId, 3, 2, 0)!;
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
        _pileOfResource = new int[data.Resources.Count];
        for (int i = 0; i < _pileOfResource.Length; i++)
        {
            _pileOfResource[i] = (int)(data.Resources[i].Id switch
            {
                "log" => Art.BuildingModels.Pile.Logs,
                "stone" => Art.BuildingModels.Pile.Stone,
                "iron" => Art.BuildingModels.Pile.Iron,
                "firewood" => Art.BuildingModels.Pile.Firewood,
                _ => Art.BuildingModels.Pile.Other,
            });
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

        UpdateBurn();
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

    /// <summary>
    /// For buildings set against water or a mountain: the rotation that turns
    /// the model's front (its +Z edge: the pier, the mine's mouth) towards the
    /// side with most of that terrain.
    /// </summary>
    private int SideFacing(int x, int y, int width, int height, Sim.World.TerrainType terrain) =>
        SideFacing(_simulation.Grid, x, y, width, height, terrain);

    /// <summary>The side of a rectangle with most of a terrain: 0 south (+Z), 1 west, 2 north, 3 east.</summary>
    public static int SideFacing(Sim.World.WorldGrid grid, int x, int y, int width, int height, Sim.World.TerrainType terrain)
    {
        int Water(int cx, int cy) => grid.InBounds(cx, cy) && grid.Terrain[grid.Index(cx, cy)] == (byte)terrain ? 1 : 0;
        Span<int> sides = stackalloc int[4]; // rotation 0: south (+Z), 1: west, 2: north, 3: east
        for (int i = 0; i < width; i++)
        {
            sides[0] += Water(x + i, y + height);
            sides[2] += Water(x + i, y - 1);
        }

        for (int i = 0; i < height; i++)
        {
            sides[1] += Water(x - 1, y + i);
            sides[3] += Water(x + width, y + i);
        }

        int best = 0;
        for (int side = 1; side < 4; side++)
        {
            best = sides[side] > sides[best] ? side : best;
        }

        return best;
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
        int rotation = def.NeedsShore ? SideFacing(x, y, width, height, Sim.World.TerrainType.Water)
            : def.NeedsMountain ? SideFacing(x, y, width, height, Sim.World.TerrainType.Mountain)
            : buildings.RotationOf(slot);
        var pivot = new Node3D { Position = new Vector3(width * 0.5f, 0f, height * 0.5f), RotationDegrees = new Vector3(0f, -90f * rotation, 0f) };
        root.AddChild(pivot);
        int modelWidth = rotation % 2 == 0 ? width : height;
        int modelHeight = rotation % 2 == 0 ? height : width;
        var origin = new Vector3(-modelWidth * 0.5f, 0f, -modelHeight * 0.5f);

        Node3D? model = null;
        var smoke = new List<GpuParticles3D>();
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
            root.AddChild(new MeshInstance3D { Mesh = _cart, MaterialOverride = Art.ArtMaterials.Model });
        }
        else if (Art.BuildingModels.Get(def.Id, modelWidth, modelHeight, slot) is { } mesh)
        {
            var instance = new MeshInstance3D { Mesh = mesh, MaterialOverride = Art.ArtMaterials.Model, Position = origin };
            pivot.AddChild(instance);
            model = instance;
            if (state == BuildState.Building)
            {
                // The building shows from the ground up as the work advances, inside its scaffolding.
                pivot.AddChild(new MeshInstance3D { Mesh = Art.BuildingModels.Scaffold(modelWidth, modelHeight), MaterialOverride = Art.ArtMaterials.Model, Position = origin });
                instance.SetInstanceShaderParameter(RevealHeight, RevealAt(buildings.Progress(slot)));
            }
            else
            {
                foreach (Vector3 point in Art.BuildingModels.SmokePoints(def.Id, slot))
                {
                    GpuParticles3D plume = Art.Smoke.Create();
                    plume.Position = origin + point;
                    pivot.AddChild(plume);
                    smoke.Add(plume);
                }
            }
        }
        else if (!def.IsField && state == BuildState.Complete)
        {
            // Stockpiles: the yard itself is packed earth (terrain shader); a kerb of logs marks its edge.
            root.AddChild(new MeshInstance3D { Mesh = Art.BuildingModels.StockpileYard(width, height), MaterialOverride = Art.ArtMaterials.Model });
        }

        MultiMeshInstance3D[]? goods = null;
        if (def.StorageCapacityPerCell > 0 && state == BuildState.Complete)
        {
            goods = new MultiMeshInstance3D[PileKinds];
            for (int kind = 0; kind < PileKinds; kind++)
            {
                goods[kind] = new MultiMeshInstance3D
                {
                    Multimesh = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                        Mesh = Art.BuildingModels.GoodsPile((Art.BuildingModels.Pile)kind),
                        InstanceCount = width * height,
                        VisibleInstanceCount = 0,
                    },
                    MaterialOverride = Art.ArtMaterials.Model,
                };
                root.AddChild(goods[kind]);
            }
        }

        var entry = new Entry(root, goods, model, [.. smoke], buildings.Slots.IdOf(slot).Generation, state)
        {
            Top = model is MeshInstance3D { Mesh: { } shape } ? shape.GetAabb().End.Y : 0f,
        };
        entry.RidgeY = Art.BuildingModels.RidgeOf(def.Id, slot, out Art.BuildingModels.Ridge ridge) ? ridge.From.Y : entry.Top;
        CollectParts(root, entry.Parts);
        UpdateGoods(slot, entry);
        return entry;
    }

    /// <summary>
    /// Buildings on fire char, glow and, late on, lose their roof (task 27.1): the
    /// model shader's <c>burn</c>, and <c>reveal_height</c> for the fall. A fire put
    /// out leaves the building as it was. Every frame, over the few fires there are.
    /// </summary>
    private void UpdateBurn()
    {
        Sim.Disasters.FireSystem fire = _simulation.Fire;
        _burnPass++;
        for (int i = 0; i < fire.Count; i++)
        {
            int slot = fire.SlotAt(i);
            if (!_entries.TryGetValue(slot, out Entry? entry))
            {
                continue;
            }

            float burn = MathF.Max(0.01f, FireView.BurnOf(fire, i));
            entry.BurnPass = _burnPass;
            if (MathF.Abs(entry.Burn - burn) < 0.002f)
            {
                continue;
            }

            if (entry.Burn == 0f && !_burning.Contains(slot))
            {
                _burning.Add(slot);
            }

            SetBurn(entry, burn);
        }

        for (int i = _burning.Count - 1; i >= 0; i--)
        {
            if (_entries.TryGetValue(_burning[i], out Entry? entry))
            {
                if (entry.BurnPass == _burnPass)
                {
                    continue;
                }

                SetBurn(entry, 0f);
            }

            _burning.RemoveAt(i);
        }
    }

    private static void SetBurn(Entry entry, float burn)
    {
        entry.Burn = burn;
        foreach (GeometryInstance3D part in entry.Parts)
        {
            part.SetInstanceShaderParameter(BurnParam, burn);
        }

        if (entry.State == BuildState.Complete && entry.Model is MeshInstance3D model)
        {
            model.SetInstanceShaderParameter(RevealHeight, FallenTo(entry.Top, entry.RidgeY, burn));
        }
    }

    /// <summary>
    /// How high a burning building still stands (model space): past 70 % burnt it falls in from
    /// the top of the model (a tower, a chimney go first) down to under a third of its main ridge.
    /// </summary>
    public static float FallenTo(float top, float ridge, float burn)
    {
        float fall = Mathf.SmoothStep(0.7f, 1f, burn);
        return fall > 0f ? Mathf.Lerp(top + 0.5f, ridge * 0.3f, fall) : WholeHeight;
    }

    /// <summary>
    /// Where a building's model stands and how big it is, for the fire's flames to
    /// fit it (FireView); false for buildings without a model.
    /// </summary>
    public bool ModelOf(int slot, out Transform3D place, out Aabb box)
    {
        if (_entries.TryGetValue(slot, out Entry? entry) && entry.Model is MeshInstance3D { Mesh: { } mesh } model && model.IsInsideTree())
        {
            place = model.GlobalTransform;
            box = mesh.GetAabb();
            return true;
        }

        place = Transform3D.Identity;
        box = default;
        return false;
    }

    /// <summary>One stack per cell, filled in order; colour of the resource with most weight.</summary>
    private void UpdateGoods(int slot, Entry entry)
    {
        // Buildings under construction rise as the work advances.
        if (entry.State == BuildState.Building && entry.Model is MeshInstance3D model && _simulation.Buildings.Slots.IsAlive(slot))
        {
            model.SetInstanceShaderParameter(RevealHeight, RevealAt(_simulation.Buildings.Progress(slot)));
        }

        // Chimneys smoke when the fire is lit (houses) or someone works there.
        if (entry.Smoke.Length > 0 && _simulation.Buildings.Slots.IsAlive(slot))
        {
            BuildingStore store = _simulation.Buildings;
            bool lit = store.DefOf(slot).IsHouse ? store.HeatOf(slot) > 0 : _simulation.Villagers.WorkersAt(slot) > 0;
            foreach (GpuParticles3D plume in entry.Smoke)
            {
                plume.Emitting = lit;
            }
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

        // Cells are shared between the kinds of goods by weight, in a fixed order.
        Span<int> weights = stackalloc int[PileKinds];
        int total = 0;
        for (int r = 0; r < _pileOfResource.Length; r++)
        {
            int weight = buildings.AmountOf(slot, r) * _simulation.Data.Resources[r].Weight;
            weights[_pileOfResource[r]] += weight;
            total += weight;
        }

        entry.Stacks = total > 0 ? stacks : 0;
        int cell = 0;
        for (int kind = 0; kind < PileKinds; kind++)
        {
            MultiMesh multimesh = entry.Goods[kind].Multimesh;
            int count = 0;
            if (total > 0 && weights[kind] > 0)
            {
                int share = kind == LastKind(weights) ? stacks - cell : Math.Min(stacks - cell, Math.Max(1, (int)MathF.Round((float)weights[kind] / total * stacks)));
                for (int i = 0; i < share; i++, cell++, count++)
                {
                    float heightScale = cell == stacks - 1 ? Math.Max(0.25f, exactStacks - (stacks - 1)) : 1f;
                    var basis = Basis.Identity.Scaled(new Vector3(1f, heightScale, 1f));
                    multimesh.SetInstanceTransform(count, new Transform3D(basis, new Vector3(cell % width, 0f, cell / width)));
                }
            }

            multimesh.VisibleInstanceCount = count;
        }
    }

    private static int LastKind(ReadOnlySpan<int> weights)
    {
        int last = 0;
        for (int kind = 0; kind < weights.Length; kind++)
        {
            last = weights[kind] > 0 ? kind : last;
        }

        return last;
    }

    /// <summary>Height (in the model's space) below which a building under construction shows.</summary>
    private static float RevealAt(float progress) => 0.25f + (progress * 4.6f);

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

    /// <summary>Everything drawn with the models' material: what lights up, and (the single meshes) what the cursor can hit.</summary>
    private static void CollectParts(Node node, List<GeometryInstance3D> parts)
    {
        if (node is GeometryInstance3D part && part.MaterialOverride == Art.ArtMaterials.Model)
        {
            parts.Add(part);
        }

        foreach (Node child in node.GetChildren())
        {
            CollectParts(child, parts);
        }
    }

    /// <summary>Lights up the building under the cursor and the selected one (slots, or -1).</summary>
    public void Highlight(int hovered, int selected)
    {
        foreach ((int slot, Entry entry) in _entries)
        {
            float light = slot == selected ? 1f : slot == hovered ? HoverLight : 0f;
            if (entry.Light != light)
            {
                entry.Light = light;
                foreach (GeometryInstance3D part in entry.Parts)
                {
                    part.SetInstanceShaderParameter(HighlightParam, light);
                }
            }
        }
    }

    /// <summary>The building whose model or pile of goods a ray (a unit direction) meets first, and how far along; -1 for none.</summary>
    public (int Slot, float Distance) HitBy(Vector3 origin, Vector3 direction)
    {
        int best = -1;
        float nearest = float.PositiveInfinity;
        foreach ((int slot, Entry entry) in _entries)
        {
            if (!_simulation.Buildings.Slots.IsAlive(slot))
            {
                continue; // gone this very frame: the view has not caught up yet
            }

            (int _, int _, int width, int height) = _simulation.Buildings.RectOf(slot);
            Vector3 foot = entry.Foot;
            var corner = new Vector3(foot.X - 1f, foot.Y - 1f, foot.Z - 1f);
            if (PickMesh.HitBox(origin, direction, corner, corner + new Vector3(width + 2f, TallestModel, height + 2f)) >= nearest)
            {
                continue;
            }

            float distance = HitBy(slot, entry, width, height, origin - foot, direction);
            if (distance < nearest)
            {
                (best, nearest) = (slot, distance);
            }
        }

        return (best, nearest);
    }

    /// <summary>The same for one building, with the ray from its corner.</summary>
    private float HitBy(int slot, Entry entry, int width, int height, Vector3 origin, Vector3 direction)
    {
        float nearest = float.PositiveInfinity;

        // A site counts up to where it has risen, a burning building down to where it has fallen; scaffolding counts whole.
        float top = entry.State == BuildState.Building ? RevealAt(_simulation.Buildings.Progress(slot))
            : entry.Burn > 0f ? FallenTo(entry.Top, entry.RidgeY, entry.Burn)
            : float.PositiveInfinity;
        foreach (GeometryInstance3D part in entry.Parts)
        {
            if (part is MeshInstance3D { Mesh: { } mesh } instance)
            {
                // Parts stand still within their building: where they are was read when it was made.
                Transform3D into = entry.Into(instance);
                nearest = MathF.Min(nearest, PickMesh.Of(mesh).HitBy(into * origin, into.Basis * direction, instance == entry.Model ? top : float.PositiveInfinity));
            }
        }

        // Goods pile up cell by cell.
        if (entry.Goods is not null)
        {
            for (int cell = 0; cell < entry.Stacks; cell++)
            {
                var corner = new Vector3(cell % width, 0f, cell / width);
                nearest = MathF.Min(nearest, PickMesh.HitBox(origin, direction, corner, corner + new Vector3(1f, PileHeight, 1f)));
            }
        }

        return nearest;
    }

    private sealed record Entry(Node3D Root, MultiMeshInstance3D[]? Goods, Node3D? Model, GpuParticles3D[] Smoke, int Generation, BuildState State)
    {
        private readonly Dictionary<MeshInstance3D, Transform3D> _into = [];

        public Vector3 Foot { get; } = Root.Position;

        public List<GeometryInstance3D> Parts { get; } = [];

        /// <summary>How brightly the building is lit up now.</summary>
        public float Light { get; set; }

        /// <summary>How far its model shows it burnt (0 when not on fire).</summary>
        public float Burn { get; set; }

        /// <summary>The update in which the fire was last seen on it.</summary>
        public int BurnPass { get; set; }

        /// <summary>Top of the model, in its own space.</summary>
        public float Top { get; init; }

        /// <summary>Height of its main roof's ridge, in its own space (the top when it has none).</summary>
        public float RidgeY { get; set; }

        /// <summary>Cells with goods on them.</summary>
        public int Stacks { get; set; }

        /// <summary>From the building's corner into a part's own space.</summary>
        public Transform3D Into(MeshInstance3D part)
        {
            if (!_into.TryGetValue(part, out Transform3D into))
            {
                Transform3D place = part.Transform;
                for (Node3D? parent = part.GetParentNode3D(); parent is not null && parent != Root; parent = parent.GetParentNode3D())
                {
                    place = parent.Transform * place;
                }

                _into[part] = into = place.AffineInverse();
            }

            return into;
        }
    }
}
