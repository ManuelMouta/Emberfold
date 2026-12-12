using Emberfold.Sim;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>What the cursor can point at.</summary>
public enum MapObjectKind
{
    None,

    /// <summary>A person; the index is their slot.</summary>
    Villager,

    /// <summary>A building or a site; the index is its slot.</summary>
    Building,

    /// <summary>A tree, bush or rock; the index is its cell.</summary>
    Feature,

    /// <summary>Bare ground; the index is the cell.</summary>
    Ground,
}

/// <summary>Something on the map under the cursor.</summary>
public readonly record struct MapObject(MapObjectKind Kind, int Index)
{
    public static readonly MapObject None = new(MapObjectKind.None, -1);

    public bool Is(MapObjectKind kind) => Kind == kind;

    /// <summary>The index when it is of this kind, or -1.</summary>
    public int As(MapObjectKind kind) => Kind == kind ? Index : -1;
}

/// <summary>
/// Finds the object drawn under a point of the screen (task 22.2): a roof, a wall or
/// the crown of a tree counts as the whole building or tree, not as the cell of
/// ground that lies behind it. Runs every frame for the cursor: no allocation.
/// </summary>
public sealed class ObjectPicker(Simulation simulation, TerrainPicker terrain, VillagerView villagers, BuildingView buildings, FeatureView features)
{
    /// <summary>Crowns reach this far sideways from the middle of their cell.</summary>
    private const int FeatureReach = 3;
    private const float FeatureRadius = 2.6f;

    /// <summary>Someone standing against a wall is drawn a little inside it: they still count as in front.</summary>
    private const float InFrontSlack = 1.2f;

    public MapObject Pick(Camera3D camera, Vector2 screen)
    {
        Vector3 origin = camera.ProjectRayOrigin(screen);
        Vector3 direction = camera.ProjectRayNormal(screen);
        Vector3? ground = terrain.PickPoint(camera, screen);
        float groundAt = ground is { } point ? (point - origin).Dot(direction) : float.PositiveInfinity;

        (int building, float nearest) = buildings.HitBy(origin, direction);
        MapObject hit = MapObject.None;
        if (building >= 0 && nearest <= groundAt)
        {
            hit = new MapObject(MapObjectKind.Building, building);
        }
        else
        {
            nearest = groundAt;
        }

        if (ground is { } at)
        {
            (int cell, float distance) = HitFeature(origin, direction, at, nearest);
            if (cell >= 0)
            {
                // A tree still standing on a site that is being cleared is part of the site.
                int site = simulation.Buildings.BuildingAt(cell);
                hit = site >= 0 ? new MapObject(MapObjectKind.Building, site) : new MapObject(MapObjectKind.Feature, cell);
                nearest = distance;
            }
            else if (hit.Is(MapObjectKind.None))
            {
                hit = OnGround(at);
            }
        }

        // People come first, unless a building stands in front of them; from a little
        // further off only where there is nothing else to point at.
        float metresPerPixel = 2f * MathF.Tan(Mathf.DegToRad(camera.Fov) / 2f) / camera.GetViewport().GetVisibleRect().Size.Y;
        (int villager, float away, bool onBody) = villagers.PickVillager(origin, direction, metresPerPixel);
        bool hidden = away > groundAt + InFrontSlack || (hit.Is(MapObjectKind.Building) && away > nearest + InFrontSlack);
        if (villager >= 0 && !hidden && (onBody || hit.Kind is MapObjectKind.Ground or MapObjectKind.None))
        {
            return new MapObject(MapObjectKind.Villager, villager);
        }

        return hit;
    }

    /// <summary>What stands on the cell of a point on the ground: yards and fields count as their building, a tree's foot as the tree.</summary>
    private MapObject OnGround(Vector3 point)
    {
        int x = Mathf.FloorToInt(point.X);
        int y = Mathf.FloorToInt(point.Z);
        if (!simulation.Grid.InBounds(x, y))
        {
            return MapObject.None;
        }

        int cell = simulation.Grid.Index(x, y);
        int building = simulation.Buildings.BuildingAt(cell);
        return building >= 0 ? new MapObject(MapObjectKind.Building, building)
            : simulation.Grid.Feature[cell] != (byte)FeatureKind.None ? new MapObject(MapObjectKind.Feature, cell)
            : new MapObject(MapObjectKind.Ground, cell);
    }

    /// <summary>The first tree, bush or rock the ray meets before <paramref name="limit"/>, near the last stretch above the ground.</summary>
    private (int Cell, float Distance) HitFeature(Vector3 origin, Vector3 direction, Vector3 ground, float limit)
    {
        WorldGrid grid = simulation.Grid;

        // Where the ray comes down to the tops of the trees, and where it lands.
        float above = (FeatureView.MaxModelHeight + 2f) / MathF.Max(0.2f, -direction.Y);
        Vector3 start = ground - (direction * above);
        int x0 = Math.Max(0, Mathf.FloorToInt(MathF.Min(start.X, ground.X)) - FeatureReach);
        int x1 = Math.Min(grid.Width - 1, Mathf.FloorToInt(MathF.Max(start.X, ground.X)) + FeatureReach);
        int y0 = Math.Max(0, Mathf.FloorToInt(MathF.Min(start.Z, ground.Z)) - FeatureReach);
        int y1 = Math.Min(grid.Height - 1, Mathf.FloorToInt(MathF.Max(start.Z, ground.Z)) + FeatureReach);

        // The line the ray draws on the map: only what stands close to it is worth a closer look.
        var line = new Vector2(direction.X, direction.Z);
        float length = line.Length();
        Vector2 across = length > 1e-4f ? new Vector2(-line.Y, line.X) / length : Vector2.Zero;

        int best = -1;
        float nearest = limit;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                int cell = grid.Index(x, y);
                if (grid.Feature[cell] == (byte)FeatureKind.None
                    || MathF.Abs(across.Dot(new Vector2(x + 0.5f - origin.X, y + 0.5f - origin.Z))) > FeatureRadius)
                {
                    continue;
                }

                float distance = features.HitBy(cell, origin, direction);
                if (distance < nearest)
                {
                    (best, nearest) = (cell, distance);
                }
            }
        }

        return (best, nearest);
    }
}
