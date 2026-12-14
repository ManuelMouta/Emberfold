using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// The buildings' models, built from textured parts: stone footings, log,
/// plank, rubble or half-timbered walls, thatched or tiled roofs with eaves,
/// plank doors, small shuttered windows, chimneys and the clutter of each
/// trade around them. Medieval in form and construction (task 29.1), in the
/// game's own light colours (doc 12).
/// </summary>
/// <remarks>
/// Models cover the unrotated footprint (x from 0 to width, z from 0 to
/// height, in cells) with the entrance on the +Z side, and stay inside it.
/// A person is about 1 unit tall. Each building has a few variants so that a
/// street of houses does not look stamped.
/// </remarks>
public static class BuildingModels
{
    public const int Variants = 3;

    private static readonly Dictionary<(string Id, int Width, int Height, int Variant), ArrayMesh?> Cache = [];
    private static readonly Dictionary<(string Id, int Variant), Vector3[]> Chimneys = [];
    private static readonly Dictionary<(string Id, int Variant), Opening[]> Openings = [];
    private static readonly Dictionary<(string Id, int Variant), Ridge[]> Ridges = [];

    /// <summary>Collects the roofs of the model being built (null otherwise).</summary>
    private static List<Ridge>? _ridges;

    /// <summary>Collects the windows and doors of the model being built (null otherwise).</summary>
    private static List<Opening>? _openings;

    /// <summary>Collects the sizes of the openings, so the half-timbering goes round them.</summary>
    private static List<Hole>? _holes;

    /// <summary>Collects the half-timbered halls of the model being built, drawn last.</summary>
    private static List<Timbering>? _timbering;

    /// <summary>A window or door, in the model's space, with its half sizes across the wall and up it.</summary>
    private readonly record struct Hole(Vector3 At, float HalfWidth, float HalfHeight);

    /// <summary>A hall whose walls are half-timbered (see <see cref="Hall"/>), in the space it was built in.</summary>
    private readonly record struct Timbering(Transform3D Transform, float X0, float Z0, float X1, float Z1, float BaseY, float WallTop, float Rise, bool RidgeAlongX, float GableTop);

    private static readonly Color DarkStain = new(0.72f, 0.66f, 0.6f);
    private static readonly Color Iron = new(0.20f, 0.20f, 0.22f);

    /// <summary>The dark inside of an unglazed window: warm, not black.</summary>
    private static readonly Color Inside = new(0.17f, 0.13f, 0.10f);

    /// <summary>Old oak boards of doors and shutters (a tint on the plank texture).</summary>
    private static readonly Color Oak = new(0.80f, 0.70f, 0.60f);

    /// <summary>Half-timbering, lintels, jambs and barge boards: oak darkened by age (a tint on the timber texture).</summary>
    private static readonly Color DarkOak = new(0.62f, 0.55f, 0.50f);

    /// <summary>Dressed stone of arches, sills and quoins.</summary>
    private static readonly Color Dressed = new(0.95f, 0.91f, 0.82f);

    /// <summary>The chapel's coloured glass: blue, ruby, gold and green.</summary>
    private static readonly Color[] Stained = [new(0.16f, 0.30f, 0.62f), new(0.66f, 0.14f, 0.16f), new(0.86f, 0.66f, 0.22f), new(0.22f, 0.48f, 0.30f)];

    /// <summary>Openings of the model being built are in stone walls: round arches and stone sills.</summary>
    private static bool _masonry;

    /// <summary>Windows of the model being built are glazed with coloured glass (the chapel).</summary>
    private static bool _stained;

    private static readonly Color CutWood = new(0.78f, 0.62f, 0.40f);
    private static readonly Color Hay = new(1.0f, 0.95f, 0.75f);

    // Roofs (doc 12, D72): the material says what a building is, from afar.
    // Old thatch on the cottages, the barn and the work shelters; handmade clay
    // peg tiles, in a few weathered reds, on the homes and trades of the town;
    // stone slates on the public buildings and the crafts; oak shingles on the
    // forest cabins, the spires and the well.
    private static readonly Color Rust = new(0.78f, 0.45f, 0.32f);
    private static readonly Color Brick = new(0.68f, 0.37f, 0.28f);
    private static readonly Color Clay = new(0.80f, 0.55f, 0.40f);
    private static readonly Color Sandstone = new(0.96f, 0.92f, 0.86f);
    private static readonly Color Weathered = new(0.86f, 0.84f, 0.82f);

    /// <summary>The tiled roofing of the model being built: clay peg tiles, or stone slates.</summary>
    private static Surface _tiled = Surface.Tiles;

    /// <summary>Homes and trade under clay tiles, varied a little; public buildings and crafts under stone slates.</summary>
    private static (Surface Tiled, Color Colour) RoofingOf(string id, int variant) => id switch
    {
        "wooden_house" or "stone_house" => (Surface.Tiles, variant switch
        {
            0 => Rust,
            1 => Brick,
            _ => Clay,
        }),
        "boarding_house" or "tavern" => (Surface.Tiles, Rust),
        "trading_post" => (Surface.Tiles, Brick),
        "tailor" => (Surface.Tiles, Clay),
        _ => (Surface.StoneSlates, Sandstone),
    };

    /// <summary>Buildings whose openings are in stone walls: round-headed doors and windows.</summary>
    private static bool IsMasonry(string id) => id is "chapel" or "town_hall" or "stone_house" or "hospital" or "blacksmith";

    /// <summary>The model of a building, or null for those drawn another way (stockpiles, fields, roads).</summary>
    public static ArrayMesh? Get(string id, int width, int height, int variant)
    {
        variant = ((variant % Variants) + Variants) % Variants;
        if (!Cache.TryGetValue((id, width, height, variant), out ArrayMesh? mesh))
        {
            var b = new ModelBuilder();
            var smoke = new List<Vector3>();
            var openings = new List<Opening>();
            var ridges = new List<Ridge>();
            var holes = new List<Hole>();
            var timbering = new List<Timbering>();
            _openings = openings;
            _ridges = ridges;
            _holes = holes;
            _timbering = timbering;
            bool known = Build(b, id, width, height, variant, smoke);
            if (known)
            {
                HalfTimbering(b, timbering, holes);
            }

            _openings = null;
            _ridges = null;
            _holes = null;
            _timbering = null;
            mesh = known ? b.ToMesh() : null;
            Cache[(id, width, height, variant)] = mesh;
            Chimneys[(id, variant)] = [.. smoke];
            Openings[(id, variant)] = [.. openings];

            // The main roof first: the biggest one (a hall's, not a porch's or a tower's).
            if (ridges.Count > 0)
            {
                ridges.Sort((a, c) => c.Area.CompareTo(a.Area));
                Ridges[(id, variant)] = [.. ridges];
            }
        }

        return mesh;
    }

    /// <summary>Kinds of goods pile drawn on stockpiles.</summary>
    public enum Pile
    {
        Logs,
        Stone,
        Iron,
        Firewood,
        Other,
    }

    private static readonly ArrayMesh?[] Piles = new ArrayMesh?[5];

    /// <summary>A full pile of goods filling one cell (0..1), to be squashed in y when part full.</summary>
    public static ArrayMesh GoodsPile(Pile kind)
    {
        if (Piles[(int)kind] is { } cached)
        {
            return cached;
        }

        var b = new ModelBuilder();
        switch (kind)
        {
            case Pile.Logs:
                b.At(new Vector3(0.08f, 0f, 0.05f), () => LogPile(b, 0.86f, 3));
                break;
            case Pile.Firewood:
                b.At(new Vector3(0.12f, 0f, 0.1f), () => FirewoodStack(b, 0.36f, 0.8f, 0.62f));
                b.At(new Vector3(0.54f, 0f, 0.1f), () => FirewoodStack(b, 0.36f, 0.8f, 0.5f));
                break;
            case Pile.Stone:
            case Pile.Iron:
            {
                Color tint = kind == Pile.Stone ? new Color(0.62f, 0.61f, 0.58f) : new Color(0.55f, 0.33f, 0.24f);
                b.Scale = 1.2f;
                (Vector3 P, Vector3 R)[] rocks =
                [
                    (new Vector3(0.3f, 0.14f, 0.3f), new Vector3(0.24f, 0.16f, 0.2f)), (new Vector3(0.7f, 0.13f, 0.32f), new Vector3(0.2f, 0.15f, 0.22f)),
                    (new Vector3(0.32f, 0.13f, 0.7f), new Vector3(0.22f, 0.15f, 0.2f)), (new Vector3(0.7f, 0.14f, 0.7f), new Vector3(0.22f, 0.16f, 0.21f)),
                    (new Vector3(0.5f, 0.36f, 0.5f), new Vector3(0.24f, 0.15f, 0.22f)), (new Vector3(0.52f, 0.14f, 0.5f), new Vector3(0.2f, 0.14f, 0.2f)),
                    (new Vector3(0.38f, 0.34f, 0.3f), new Vector3(0.15f, 0.11f, 0.14f)), (new Vector3(0.66f, 0.33f, 0.68f), new Vector3(0.16f, 0.11f, 0.15f)),
                ];
                uint seed = 60;
                foreach ((Vector3 p, Vector3 r) in rocks)
                {
                    float tone = 0.85f + ((seed % 4) * 0.07f);
                    b.Blob(p, r, 3, 6, Surface.Rock, tint * tone, seed++, 0.25f);
                }

                break;
            }

            default:
                b.At(new Vector3(0.3f, 0f, 0.32f), 10f, () => Crate(b, 0.46f));
                b.At(new Vector3(0.72f, 0f, 0.3f), () => Barrel(b));
                b.At(new Vector3(0.3f, 0f, 0.74f), 40f, () => Sack(b));
                b.At(new Vector3(0.68f, 0f, 0.72f), 110f, () => Sack(b));
                b.At(new Vector3(0.32f, 0.46f, 0.34f), 30f, () => Crate(b, 0.3f));
                break;
        }

        return Piles[(int)kind] = b.ToMesh();
    }

    /// <summary>The edge of a stockpile: a kerb of logs around the yard, with corner stakes.</summary>
    public static ArrayMesh StockpileYard(int width, int height)
    {
        var b = new ModelBuilder();
        const float R = 0.07f;
        var cut = CutWood;
        b.Cylinder(new Vector3(0.05f, R, 0.05f), new Vector3(width - 0.05f, R, 0.05f), R, R, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        b.Cylinder(new Vector3(0.05f, R, height - 0.05f), new Vector3(width - 0.05f, R, height - 0.05f), R, R, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        b.Cylinder(new Vector3(0.05f, R, 0.12f), new Vector3(0.05f, R, height - 0.12f), R, R, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        b.Cylinder(new Vector3(width - 0.05f, R, 0.12f), new Vector3(width - 0.05f, R, height * 0.5f - 0.6f), R, R, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        b.Cylinder(new Vector3(width - 0.05f, R, height * 0.5f + 0.6f), new Vector3(width - 0.05f, R, height - 0.12f), R, R, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        foreach ((float x, float z) in (ReadOnlySpan<(float, float)>)[(0.05f, 0.05f), (width - 0.05f, 0.05f), (0.05f, height - 0.05f), (width - 0.05f, height - 0.05f)])
        {
            Post(b, x, z, 0f, 0.45f, 0.08f);
        }

        return b.ToMesh();
    }

    /// <summary>Scaffolding around a building site (unrotated footprint): poles, ledgers, braces, a walkway and a ladder.</summary>
    public static ArrayMesh Scaffold(int width, int height)
    {
        var b = new ModelBuilder();
        var pole = new Color(1.5f, 1.35f, 1.1f);
        float x0 = 0.18f, x1 = width - 0.18f, z0 = 0.18f, z1 = height - 0.18f;
        const float Top = 2.5f;
        int spansX = Math.Max(1, (int)MathF.Round((x1 - x0) / 1.4f));
        int spansZ = Math.Max(1, (int)MathF.Round((z1 - z0) / 1.4f));
        for (int i = 0; i <= spansX; i++)
        {
            float x = Mathf.Lerp(x0, x1, (float)i / spansX);
            b.Beam(new Vector3(x, 0f, z0), new Vector3(x, Top, z0), 0.07f, 0.07f, Surface.Timber, pole);
            b.Beam(new Vector3(x, 0f, z1), new Vector3(x, Top, z1), 0.07f, 0.07f, Surface.Timber, pole);
        }

        for (int i = 1; i < spansZ; i++)
        {
            float z = Mathf.Lerp(z0, z1, (float)i / spansZ);
            b.Beam(new Vector3(x0, 0f, z), new Vector3(x0, Top, z), 0.07f, 0.07f, Surface.Timber, pole);
            b.Beam(new Vector3(x1, 0f, z), new Vector3(x1, Top, z), 0.07f, 0.07f, Surface.Timber, pole);
        }

        foreach (float y in (ReadOnlySpan<float>)[1.15f, 2.3f])
        {
            b.Beam(new Vector3(x0, y, z0), new Vector3(x1, y, z0), 0.05f, 0.06f, Surface.Timber, pole);
            b.Beam(new Vector3(x0, y, z1), new Vector3(x1, y, z1), 0.05f, 0.06f, Surface.Timber, pole);
            b.Beam(new Vector3(x0, y, z0), new Vector3(x0, y, z1), 0.05f, 0.06f, Surface.Timber, pole);
            b.Beam(new Vector3(x1, y, z0), new Vector3(x1, y, z1), 0.05f, 0.06f, Surface.Timber, pole);
        }

        b.Beam(new Vector3(x0, 0f, z1), new Vector3(x0 + 1.3f, 1.15f, z1), 0.04f, 0.05f, Surface.Timber, pole);
        b.Beam(new Vector3(x1, 0f, z0), new Vector3(x1 - 1.3f, 1.15f, z0), 0.04f, 0.05f, Surface.Timber, pole);
        b.Box(new Vector3(x0, 1.18f, z1 - 0.02f), new Vector3(x1, 1.22f, z1 + 0.3f), Surface.Planks, bottom: true); // walkway
        b.Beam(new Vector3(x1 - 0.5f, 0f, z1 + 0.55f), new Vector3(x1 - 0.5f, 1.3f, z1 + 0.3f), 0.04f, 0.04f, Surface.Timber, pole);
        b.Beam(new Vector3(x1 - 0.2f, 0f, z1 + 0.55f), new Vector3(x1 - 0.2f, 1.3f, z1 + 0.3f), 0.04f, 0.04f, Surface.Timber, pole);
        for (int i = 1; i <= 4; i++)
        {
            float t = i / 5f;
            b.Beam(new Vector3(x1 - 0.5f, 1.3f * t, z1 + 0.55f - (0.25f * t)), new Vector3(x1 - 0.2f, 1.3f * t, z1 + 0.55f - (0.25f * t)), 0.03f, 0.03f, Surface.Timber, pole);
        }

        return b.ToMesh();
    }

    /// <summary>One cell of wooden bridge: deck planks across, rails on posts, and piles into the river bed. Centred on the cell, along x.</summary>
    public static ArrayMesh BridgeDeck()
    {
        var b = new ModelBuilder { Scale = 1.2f };
        for (int i = 0; i < 4; i++)
        {
            float x = -0.5f + (i * 0.25f);
            float tone = 0.85f + ((i * 7 % 3) * 0.08f);
            b.Box(new Vector3(x + 0.01f, -0.1f, -0.55f), new Vector3(x + 0.24f, 0f, 0.55f), Surface.Planks, new Color(tone, tone, tone), bottom: true);
        }

        foreach (float z in (ReadOnlySpan<float>)[-0.5f, 0.5f])
        {
            b.Beam(new Vector3(-0.5f, -0.16f, z), new Vector3(0.5f, -0.16f, z), 0.12f, 0.12f, Surface.Timber);
            b.Beam(new Vector3(0f, -0.1f, z), new Vector3(0f, 0.5f, z), 0.08f, 0.08f, Surface.Timber);
            b.Beam(new Vector3(-0.5f, 0.46f, z), new Vector3(0.5f, 0.46f, z), 0.06f, 0.07f, Surface.Timber);
            b.Beam(new Vector3(-0.5f, 0.22f, z), new Vector3(0.5f, 0.22f, z), 0.04f, 0.05f, Surface.Timber);
            b.Cylinder(new Vector3(0f, -1.8f, z * 0.9f), new Vector3(0f, -0.1f, z * 0.9f), 0.09f, 0.08f, 6, Surface.Bark);
        }

        return b.ToMesh();
    }

    /// <summary>
    /// A tunnel mouth on the land end of a tunnel: a dressed-stone face set into
    /// the rock, a dark arched opening on the +X side and timber props.
    /// </summary>
    public static ArrayMesh TunnelMouth()
    {
        var b = new ModelBuilder();
        var dressed = new Color(0.82f, 0.79f, 0.72f);
        var dark = new Color(0.03f, 0.03f, 0.03f);

        // Face wall at the cell edge.
        b.Box(new Vector3(0.35f, -0.3f, -0.95f), new Vector3(0.6f, 1.7f, -0.42f), Surface.Stone, dressed);
        b.Box(new Vector3(0.35f, -0.3f, 0.42f), new Vector3(0.6f, 1.7f, 0.95f), Surface.Stone, dressed);
        b.Box(new Vector3(0.35f, 1.35f, -0.42f), new Vector3(0.6f, 1.7f, 0.42f), Surface.Stone, dressed);
        // Rough stones heaped against the back of the wall, in the mountain's grey.
        var rock = new Color(0.5f, 0.49f, 0.47f);
        b.Box(new Vector3(0.6f, -0.3f, -0.9f), new Vector3(1.0f, 1.3f, 0.9f), Surface.Rock, rock);
        b.Box(new Vector3(1.0f, -0.3f, -0.7f), new Vector3(1.35f, 0.8f, 0.7f), Surface.Rock, rock);

        // Arch: voussoirs around the top of the opening.
        for (int i = 0; i <= 6; i++)
        {
            float angle = Mathf.Pi * i / 6f;
            float z = Mathf.Cos(angle) * 0.42f;
            float y = 1.0f + (Mathf.Sin(angle) * 0.35f);
            b.Box(new Vector3(0.3f, y - 0.07f, z - 0.07f), new Vector3(0.62f, y + 0.07f, z + 0.07f), Surface.Stone, new Color(0.92f, 0.9f, 0.84f));
        }

        // The dark inside, and a timber frame just within.
        b.Quad(new Vector3(0.45f, -0.05f, 0.42f), new Vector3(0.45f, -0.05f, -0.42f), new Vector3(0.45f, 1.35f, -0.42f), new Vector3(0.45f, 1.35f, 0.42f), Vector3.Left, Surface.Plain, dark);
        Post(b, 0.48f, -0.36f, -0.05f, 1.05f, 0.07f);
        Post(b, 0.48f, 0.36f, -0.05f, 1.05f, 0.07f);
        b.Beam(new Vector3(0.48f, 1.05f, -0.4f), new Vector3(0.48f, 1.05f, 0.4f), 0.08f, 0.08f, Surface.Timber);

        // Paving in front, a lantern post and some spoil.
        b.Box(new Vector3(-0.5f, -0.05f, -0.42f), new Vector3(0.35f, 0.03f, 0.42f), Surface.Stone);
        Post(b, 0.1f, -0.62f, -0.1f, 1.3f, 0.06f);
        b.Box(new Vector3(0.02f, 1.18f, -0.68f), new Vector3(0.18f, 1.36f, -0.56f), Surface.Plain, new Color(1f, 0.78f, 0.4f));
        b.Box(new Vector3(-0.2f, -0.05f, 0.55f), new Vector3(0.25f, 0.18f, 0.85f), Surface.Rock);
        return b.ToMesh();
    }

    /// <summary>A window or a door: its middle and the way it faces, in the model's space.</summary>
    public readonly record struct Opening(Vector3 At, Vector3 Out);

    /// <summary>
    /// The ridge of a building's main roof, in the model's space: its two ends (at the ridge's
    /// height), how far the roof reaches either side of it, and the height of its eaves.
    /// </summary>
    public readonly record struct Ridge(Vector3 From, Vector3 To, float HalfWidth, float EaveY)
    {
        public float Area => From.DistanceTo(To) * HalfWidth;
    }

    /// <summary>The ridge of a building's main roof (false for those without a roof: stockpiles, fences...).</summary>
    public static bool RidgeOf(string id, int variant, out Ridge ridge)
    {
        Ridge[] ridges = RidgesOf(id, variant);
        ridge = ridges.Length > 0 ? ridges[0] : default;
        return ridges.Length > 0;
    }

    /// <summary>Every roof of a building, the biggest first (the market's are its stalls' awnings).</summary>
    public static Ridge[] RidgesOf(string id, int variant) =>
        Ridges.TryGetValue((id, ((variant % Variants) + Variants) % Variants), out Ridge[]? ridges) ? ridges : [];

    /// <summary>Windows and doors of a building (fire shows through them), in the model's space.</summary>
    public static Opening[] OpeningsOf(string id, int variant) =>
        Openings.TryGetValue((id, ((variant % Variants) + Variants) % Variants), out Opening[]? openings) ? openings : [];

    /// <summary>Where smoke rises from (chimney tops), in the model's space.</summary>
    public static Vector3[] SmokePoints(string id, int variant) =>
        Chimneys.TryGetValue((id, ((variant % Variants) + Variants) % Variants), out Vector3[]? points) ? points : [];

    private static bool Build(ModelBuilder b, string id, int w, int h, int variant, List<Vector3> smoke)
    {
        (_tiled, b.RoofColour) = RoofingOf(id, variant);
        _masonry = IsMasonry(id);
        _stained = id == "chapel";
        switch (id)
        {
            case "wooden_house":
                WoodenHouse(b, w, h, variant, smoke);
                return true;
            case "storage_barn":
                Barn(b, w, h);
                return true;
            case "gatherers_hut":
                GatherersHut(b, w, h, smoke);
                return true;
            case "hunting_cabin":
                HuntingCabin(b, w, h, smoke);
                return true;
            case "wood_cutter":
                WoodCutter(b, w, h);
                return true;
            case "forester_lodge":
                ForesterLodge(b, w, h, smoke);
                return true;
            case "blacksmith":
                Blacksmith(b, w, h, smoke);
                return true;
            case "settlers_cart":
                Cart(b);
                return true;
            case "fishing_dock":
                FishingDock(b, w, h, smoke);
                return true;
            case "orchard":
                OrchardFence(b, w, h);
                return true;
            case "quarry":
                Quarry(b, w, h);
                return true;
            case "trading_post":
                TradingPost(b, w, h, smoke);
                return true;
            case "market":
                Market(b, w, h);
                return true;
            case "hospital":
                Hospital(b, w, h, smoke);
                return true;
            case "herbalist":
                Herbalist(b, w, h, smoke);
                return true;
            case "well":
                Well(b, w, h);
                return true;
            case "chapel":
                Chapel(b, w, h);
                return true;
            case "tavern":
                Tavern(b, w, h, smoke);
                return true;
            case "cemetery":
                CemeteryWall(b, w, h);
                return true;
            case "stone_house":
                StoneHouse(b, w, h, variant, smoke);
                return true;
            case "boarding_house":
                BoardingHouse(b, w, h, smoke);
                return true;
            case "tailor":
                Tailor(b, w, h, smoke);
                return true;
            case "mine":
                Mine(b, w, h);
                return true;
            case "school":
                School(b, w, h);
                return true;
            case "town_hall":
                TownHall(b, w, h);
                return true;
            case "pasture":
                OrchardFence(b, w, h);
                b.At(new Vector3(1.4f, 0f, 0.7f), () => Trough(b));
                b.At(new Vector3(w - 1.2f, 0f, 1.0f), () => HayBale(b));
                return true;
            default:
                return false;
        }
    }

    // --- Buildings ------------------------------------------------------------------

    private static void WoodenHouse(ModelBuilder b, int w, int h, int variant, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 0.5f, z0 = 0.7f, z1 = h - 0.75f;

        // Logs under thatch, a half-timbered house under clay tiles, boards under thatch.
        Surface walls = variant == 1 ? Surface.Plaster : variant == 2 ? Surface.Planks : Surface.Logs;
        Surface roof = variant == 1 ? _tiled : Surface.Thatch;
        bool thatch = roof == Surface.Thatch;
        Footing(b, x0, z0, x1, z1, 0.22f);
        Hall(b, x0, z0, x1, z1, 0.2f, 1.75f, thatch ? 1.65f : 1.4f, ridgeAlongX: true, walls, roof, eave: thatch ? 0.42f : 0.32f, gable: 0.26f, frame: true, braces: variant == 1,
            wallTint: variant == 1 ? new Color(0.99f, 0.94f, 0.84f) : null);

        float doorX = variant == 0 ? 1.45f : w - 1.45f;
        float windowX = w - doorX;
        b.At(new Vector3(doorX, 0.2f, z1), () => Door(b, 0.62f, 1.22f));
        b.At(new Vector3(windowX, 1.0f, z1), () => Window(b, 0.5f, 0.5f, shutters: true));
        b.At(new Vector3(1.3f, 1.0f, z0), 180f, () => Window(b, 0.5f, 0.5f, shutters: true));
        b.At(new Vector3(w - 1.3f, 1.0f, z0), 180f, () => Window(b, 0.5f, 0.5f, shutters: true));
        b.At(new Vector3(x1, 2.15f, (z0 + z1) * 0.5f), 90f, () => Window(b, 0.36f, 0.4f, shutters: false));

        // A little hood over the door on two brackets, and a step.
        b.Slab(
            new Vector3(doorX - 0.5f, 1.68f, z1), new Vector3(doorX + 0.5f, 1.68f, z1),
            new Vector3(doorX + 0.5f, 1.5f, z1 + 0.42f), new Vector3(doorX - 0.5f, 1.5f, z1 + 0.42f), thatch ? 0.1f : 0.07f, roof);
        foreach (float side in (ReadOnlySpan<float>)[-0.45f, 0.45f])
        {
            b.Beam(new Vector3(doorX + side, 1.2f, z1), new Vector3(doorX + side, 1.5f, z1 + 0.36f), 0.06f, 0.06f, Surface.Timber, DarkOak);
        }

        b.Box(new Vector3(doorX - 0.42f, 0f, z1), new Vector3(doorX + 0.42f, 0.1f, z1 + 0.4f), Surface.Rubble);

        // Chimney on the far gable, firewood and a barrel by the wall.
        smoke.Add(Chimney(b, x0 - 0.3f, (z0 + z1) * 0.5f - 0.25f, 0.42f, 0.5f, thatch ? 4.0f : 3.75f));
        b.At(new Vector3(x1 + 0.08f, 0f, z0 + 0.3f), () => FirewoodStack(b, 0.36f, z1 - z0 - 1.0f, 0.75f));
        b.At(new Vector3(windowX + 0.55f, 0f, z1 + 0.3f), () => Barrel(b));
        if (variant != 1)
        {
            b.At(new Vector3(windowX - 0.1f, 0f, z1 + 0.22f), () => Bench(b, 0.8f));
        }
    }

    /// <summary>
    /// A trading post: a big plank warehouse at the back, crates and barrels on
    /// the landing, and a pier with a hoist reaching into the river (+Z side).
    /// </summary>
    private static void TradingPost(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.4f, x1 = w - 0.4f, z0 = 0.3f, z1 = h * 0.55f;
        Footing(b, x0, z0, x1, z1, 0.25f);
        Hall(b, x0, z0, x1, z1, 0.25f, 2.4f, 1.6f, ridgeAlongX: true, Surface.Plaster, _tiled, eave: 0.35f, gable: 0.3f, frame: true, braces: true, wallTint: new Color(0.98f, 0.88f, 0.70f));
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid, 0.25f, z1), () =>
        {
            BeginOpening(b, new Vector3(0f, 0.8f, 0.06f), 0.97f, 0.9f);
            b.Box(new Vector3(-0.85f, 0f, 0f), new Vector3(0.85f, 1.6f, 0.05f), Surface.Planks, DarkStain);
            b.Tag = 0f;
            Frame(b, 1.7f, 1.6f, 0.1f);
        });
        b.At(new Vector3(x0 + 0.8f, 1.2f, z1), () => Window(b, 0.5f, 0.5f, shutters: true));
        b.At(new Vector3(x1 - 0.8f, 1.2f, z1), () => Window(b, 0.5f, 0.5f, shutters: true));
        smoke.Add(Chimney(b, x1 - 0.5f, z0 + 0.3f, 0.36f, 0.36f, 4.2f));

        // Landing and pier.
        float deckY = 0.22f;
        b.Box(new Vector3(0.2f, 0.02f, z1 + 0.1f), new Vector3(w - 0.2f, deckY, h - 0.05f), Surface.Planks, new Color(0.85f, 0.8f, 0.72f), bottom: true);
        float pier0 = mid - 0.8f, pier1 = mid + 0.8f, pierEnd = h + 3.0f;
        b.Box(new Vector3(pier0, deckY - 0.12f, h - 0.1f), new Vector3(pier1, deckY, pierEnd), Surface.Planks, new Color(0.8f, 0.75f, 0.68f), bottom: true);
        for (float z = h + 0.6f; z <= pierEnd; z += 1.1f)
        {
            foreach (float x in (ReadOnlySpan<float>)[pier0 + 0.08f, pier1 - 0.08f])
            {
                b.Cylinder(new Vector3(x, -1.6f, z), new Vector3(x, deckY + 0.25f, z), 0.08f, 0.07f, 6, Surface.Bark);
            }
        }

        // A hoist at the end of the pier.
        Post(b, pier1 - 0.15f, pierEnd - 0.3f, deckY, 2.6f, 0.1f);
        b.Beam(new Vector3(pier1 - 0.15f, 2.5f, pierEnd - 0.3f), new Vector3(pier1 + 0.9f, 2.5f, pierEnd - 0.3f), 0.08f, 0.08f, Surface.Timber);
        b.Beam(new Vector3(pier1 + 0.85f, 2.48f, pierEnd - 0.3f), new Vector3(pier1 + 0.85f, 1.2f, pierEnd - 0.3f), 0.015f, 0.015f, Surface.Plain, new Color(0.45f, 0.38f, 0.28f));

        // Goods waiting on the landing.
        for (int i = 0; i < 4; i++)
        {
            b.At(new Vector3(0.7f + (i * 0.55f), deckY, z1 + 0.6f), i * 15f, () => Crate(b, 0.42f));
        }

        b.At(new Vector3(0.9f, deckY + 0.42f, z1 + 0.6f), 30f, () => Crate(b, 0.36f));
        b.At(new Vector3(x1 - 0.5f, deckY, z1 + 0.7f), () => Barrel(b));
        b.At(new Vector3(x1 - 1.0f, deckY, z1 + 0.75f), () => Barrel(b));
        b.At(new Vector3(x1 - 0.75f, deckY, z1 + 1.25f), () => Sack(b));
    }

    /// <summary>A merchant's boat (bow towards +X): a plank hull, a mast with a furled sail, and cargo amidships.</summary>
    public static ArrayMesh MerchantBoat()
    {
        var b = new ModelBuilder();
        var hull = new Color(0.55f, 0.38f, 0.24f);
        const float L = 2.6f, W = 0.85f, D = 0.55f;

        // Hull: a box tapering to a bow, open at the top.
        b.Slab(new Vector3(-L, -D, -W * 0.7f), new Vector3(L * 0.7f, -D, -W * 0.7f), new Vector3(L * 0.7f, -D, W * 0.7f), new Vector3(-L, -D, W * 0.7f), 0.08f, Surface.Planks, hull);
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Quad(new Vector3(-L, -D, side * W * 0.7f), new Vector3(L * 0.7f, -D, side * W * 0.7f), new Vector3(L * 0.7f, 0.3f, side * W), new Vector3(-L, 0.3f, side * W), new Vector3(0f, 0f, side), Surface.Planks, hull);
            b.Quad(new Vector3(L * 0.7f, -D, side * W * 0.7f), new Vector3(L, 0.35f, 0f), new Vector3(L, 0.35f, 0f), new Vector3(L * 0.7f, 0.3f, side * W), new Vector3(0.5f, 0f, side), Surface.Planks, hull * 0.9f);
            b.Beam(new Vector3(-L, 0.32f, side * W), new Vector3(L * 0.7f, 0.32f, side * W), 0.08f, 0.08f, Surface.Timber, DarkStain);
        }

        b.Quad(new Vector3(-L, -D, W * 0.7f), new Vector3(-L, -D, -W * 0.7f), new Vector3(-L, 0.3f, -W), new Vector3(-L, 0.3f, W), Vector3.Left, Surface.Planks, hull * 0.9f);

        // Mast, yard and a furled sail; cargo.
        b.Cylinder(new Vector3(0.2f, -D, 0f), new Vector3(0.2f, 4.2f, 0f), 0.09f, 0.06f, 8, Surface.Timber);
        b.Cylinder(new Vector3(0.2f, 3.6f, -1.4f), new Vector3(0.2f, 3.6f, 1.4f), 0.05f, 0.05f, 6, Surface.Timber);
        b.Cylinder(new Vector3(0.2f, 3.48f, -1.3f), new Vector3(0.2f, 3.48f, 1.3f), 0.14f, 0.14f, 8, Surface.Canvas, new Color(0.92f, 0.88f, 0.78f));
        b.At(new Vector3(-1.2f, -0.1f, 0f), () => Crate(b, 0.5f));
        b.At(new Vector3(-0.6f, -0.1f, 0.2f), 20f, () => Crate(b, 0.45f));
        b.At(new Vector3(1.0f, -0.1f, -0.1f), () => Barrel(b));
        return b.ToMesh();
    }

    /// <summary>A market: a paved square with striped stalls round the edge, goods on the counters and a well in the middle.</summary>
    private static void Market(ModelBuilder b, int w, int h)
    {
        b.Box(new Vector3(0.3f, 0f, 0.3f), new Vector3(w - 0.3f, 0.06f, h - 0.3f), Surface.Stone, new Color(0.78f, 0.75f, 0.7f));
        Color[] awnings = [new(0.75f, 0.22f, 0.18f), new(0.25f, 0.42f, 0.62f), new(0.88f, 0.72f, 0.3f), new(0.35f, 0.55f, 0.3f), new(0.6f, 0.35f, 0.55f), new(0.85f, 0.85f, 0.8f)];
        Color[] goods = [new(0.85f, 0.7f, 0.3f), new(0.45f, 0.62f, 0.25f), new(0.78f, 0.18f, 0.12f), new(0.55f, 0.32f, 0.18f), new(0.95f, 0.85f, 0.65f), new(0.4f, 0.3f, 0.2f)];

        // Six stalls: three along the back, three along the front, facing the square.
        for (int i = 0; i < 6; i++)
        {
            bool back = i < 3;
            float x = 1.4f + ((i % 3) * ((w - 2.8f) / 2f));
            float z = back ? 1.2f : h - 1.2f;
            float facing = back ? 0f : 180f;
            int index = i;
            b.At(new Vector3(x, 0.06f, z), facing, () => Stall(b, awnings[index], goods[index], goods[(index + 2) % goods.Length]));
        }

        // A small well in the middle, crates and sacks about.
        var c = new Vector3(w * 0.5f, 0.06f, h * 0.5f);
        b.Cylinder(c, c + new Vector3(0f, 0.6f, 0f), 0.5f, 0.48f, 10, Surface.Stone, new Color(0.86f, 0.83f, 0.76f), caps: Surface.Stone, capTint: new Color(0.1f, 0.12f, 0.14f));
        b.At(new Vector3(c.X - 1.6f, 0.06f, c.Z + 0.4f), () => Crate(b, 0.45f));
        b.At(new Vector3(c.X + 1.5f, 0.06f, c.Z - 0.3f), 25f, () => Crate(b, 0.4f));
        b.At(new Vector3(c.X + 1.2f, 0.06f, c.Z + 0.9f), () => Sack(b));
        b.At(new Vector3(c.X - 1.0f, 0.06f, c.Z - 1.0f), () => Barrel(b));
    }

    /// <summary>A market stall: a counter with goods, two posts and a sloping striped awning (built facing +Z).</summary>
    private static void Stall(ModelBuilder b, Color awning, Color goodA, Color goodB)
    {
        b.Box(new Vector3(-0.8f, 0f, -0.3f), new Vector3(0.8f, 0.75f, 0.3f), Surface.Planks, new Color(0.8f, 0.62f, 0.45f));
        for (int i = 0; i < 4; i++)
        {
            float x = -0.6f + (i * 0.4f);
            b.Blob(new Vector3(x, 0.82f, 0f), new Vector3(0.15f, 0.08f, 0.18f), 3, 6, Surface.Plain, i % 2 == 0 ? goodA : goodB);
        }

        foreach (float x in (ReadOnlySpan<float>)[-0.8f, 0.8f])
        {
            Post(b, x, -0.35f, 0f, 1.75f, 0.06f);
            Post(b, x, 0.45f, 0f, 1.45f, 0.06f);
        }

        // The awning slopes one way only: what burns is the band along its middle.
        _ridges?.Add(new Ridge(b.Transform * new Vector3(-0.9f, 1.64f, 0.075f), b.Transform * new Vector3(0.9f, 1.64f, 0.075f), 0.25f, (b.Transform * new Vector3(0f, 1.56f, 0f)).Y));
        for (int s = 0; s < 4; s++)
        {
            float x0 = -0.9f + (s * 0.45f);
            b.Slab(
                new Vector3(x0, 1.78f, -0.45f), new Vector3(x0 + 0.45f, 1.78f, -0.45f),
                new Vector3(x0 + 0.45f, 1.45f, 0.6f), new Vector3(x0, 1.45f, 0.6f), 0.03f, Surface.Canvas, s % 2 == 0 ? awning : new Color(0.95f, 0.93f, 0.88f));
        }
    }

    /// <summary>A hospital: a long rubble-stone ward with round-headed windows, a porch and a herb garden.</summary>
    private static void Hospital(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.4f, x1 = w - 0.4f, z0 = 0.5f, z1 = h - 1.6f;
        Footing(b, x0, z0, x1, z1, 0.25f);
        Hall(b, x0, z0, x1, z1, 0.25f, 2.3f, 1.7f, ridgeAlongX: true, Surface.Rubble, _tiled, eave: 0.35f, gable: 0.3f, frame: false, braces: false);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid, 0.25f, z1), () => Door(b, 0.8f, 1.35f));
        for (float x = x0 + 0.6f; x < x1 - 0.3f; x += 1.0f)
        {
            if (Math.Abs(x - mid) > 0.6f)
            {
                b.At(new Vector3(x, 1.2f, z1), () => Window(b, 0.45f, 0.6f, shutters: true));
            }

            b.At(new Vector3(x, 1.2f, z0), 180f, () => Window(b, 0.45f, 0.6f, shutters: true));
        }

        smoke.Add(Chimney(b, x0 + 0.6f, z0 + 0.6f, 0.4f, 0.4f, 4.6f));
        smoke.Add(Chimney(b, x1 - 0.6f, z0 + 0.6f, 0.4f, 0.4f, 4.6f));

        // Porch over the door, and a small walled herb garden in front.
        b.Slab(new Vector3(mid - 1f, 2.0f, z1), new Vector3(mid + 1f, 2.0f, z1), new Vector3(mid + 1f, 1.7f, z1 + 0.8f), new Vector3(mid - 1f, 1.7f, z1 + 0.8f), 0.08f, _tiled);
        Post(b, mid - 0.9f, z1 + 0.72f, 0f, 1.72f, 0.09f);
        Post(b, mid + 0.9f, z1 + 0.72f, 0f, 1.72f, 0.09f);
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            float gx0 = side < 0 ? x0 + 0.1f : mid + 1.3f;
            float gx1 = side < 0 ? mid - 1.3f : x1 - 0.1f;
            b.Box(new Vector3(gx0, 0f, z1 + 0.3f), new Vector3(gx1, 0.22f, h - 0.2f), Surface.Rubble);
            b.Box(new Vector3(gx0 + 0.1f, 0.22f, z1 + 0.4f), new Vector3(gx1 - 0.1f, 0.26f, h - 0.3f), Surface.Dirt);
            for (float x = gx0 + 0.3f; x < gx1 - 0.1f; x += 0.4f)
            {
                b.Blob(new Vector3(x, 0.32f, (z1 + h) * 0.5f), new Vector3(0.14f, 0.12f, 0.14f), 3, 6, Surface.Foliage, new Color(0.35f, 0.55f, 0.25f));
            }
        }
    }

    /// <summary>A herbalist's: a low log hut with bunches of herbs drying under the eaves, baskets and a bench.</summary>
    private static void Herbalist(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 0.6f, z0 = 0.6f, z1 = h - 1.2f;
        Footing(b, x0, z0, x1, z1, 0.18f);
        Hall(b, x0, z0, x1, z1, 0.18f, 1.45f, 1.15f, ridgeAlongX: true, Surface.Logs, Surface.Thatch, eave: 0.5f, gable: 0.3f, frame: false, braces: false);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid - 0.4f, 0.18f, z1), () => Door(b, 0.58f, 1.1f));
        b.At(new Vector3(mid + 0.55f, 0.85f, z1), () => Window(b, 0.4f, 0.4f, shutters: true));
        smoke.Add(Chimney(b, x0 + 0.3f, z0 + 0.3f, 0.32f, 0.32f, 2.9f));

        // Bunches of herbs hung under the front eave.
        Color[] greens = [new(0.36f, 0.5f, 0.2f), new(0.5f, 0.55f, 0.25f), new(0.42f, 0.36f, 0.5f), new(0.62f, 0.55f, 0.22f)];
        b.Beam(new Vector3(x0 - 0.2f, 1.45f, z1 + 0.35f), new Vector3(x1 + 0.2f, 1.45f, z1 + 0.35f), 0.03f, 0.03f, Surface.Timber, DarkStain);
        for (int i = 0; i < 9; i++)
        {
            float x = x0 + 0.1f + (i * (x1 - x0 - 0.2f) / 8f);
            b.Cylinder(new Vector3(x, 1.43f, z1 + 0.35f), new Vector3(x, 1.12f, z1 + 0.35f), 0.03f, 0.08f, 5, Surface.Foliage, greens[i % greens.Length]);
        }

        b.At(new Vector3(x1 + 0.25f, 0f, z1 - 0.2f), () => Basket(b, greens[0]));
        b.At(new Vector3(x1 + 0.25f, 0f, z1 - 0.8f), () => Basket(b, greens[2]));
        b.At(new Vector3(mid, 0f, h - 0.4f), () => Bench(b, 1.1f));
    }

    /// <summary>A well: a round stone ring, a little shingle roof on two posts, a windlass and a bucket.</summary>
    private static void Well(ModelBuilder b, int w, int h)
    {
        var c = new Vector3(w * 0.5f, 0f, h * 0.5f);
        var stone = new Color(0.86f, 0.83f, 0.76f);
        b.Cylinder(c, c + new Vector3(0f, 0.7f, 0f), 0.62f, 0.6f, 12, Surface.Stone, stone, caps: Surface.Stone, capTint: new Color(0.1f, 0.12f, 0.14f));
        b.Cylinder(c + new Vector3(0f, 0.7f, 0f), c + new Vector3(0f, 0.78f, 0f), 0.66f, 0.66f, 12, Surface.Stone, stone * 1.05f);
        foreach (float side in (ReadOnlySpan<float>)[-0.55f, 0.55f])
        {
            Post(b, c.X + side, c.Z, 0.7f, 1.95f, 0.09f);
        }

        b.Cylinder(c + new Vector3(-0.55f, 1.35f, 0f), c + new Vector3(0.55f, 1.35f, 0f), 0.08f, 0.08f, 8, Surface.Timber, caps: Surface.Timber);
        b.Beam(c + new Vector3(0f, 1.32f, 0f), c + new Vector3(0f, 0.95f, 0f), 0.015f, 0.015f, Surface.Plain, new Color(0.45f, 0.38f, 0.28f));
        b.Cylinder(c + new Vector3(0f, 0.8f, 0f), c + new Vector3(0f, 0.98f, 0f), 0.1f, 0.12f, 8, Surface.Planks, DarkStain, caps: Surface.Planks, capTint: DarkStain);
        b.Slab(
            c + new Vector3(-0.75f, 2.25f, 0f), c + new Vector3(0.75f, 2.25f, 0f),
            c + new Vector3(0.75f, 1.85f, 0.7f), c + new Vector3(-0.75f, 1.85f, 0.7f), 0.06f, Surface.Shingles);
        b.Slab(
            c + new Vector3(0.75f, 2.25f, 0f), c + new Vector3(-0.75f, 2.25f, 0f),
            c + new Vector3(-0.75f, 1.85f, -0.7f), c + new Vector3(0.75f, 1.85f, -0.7f), 0.06f, Surface.Shingles);
        b.At(new Vector3(c.X + 0.75f, 0f, c.Z + 0.55f), () => Barrel(b));
    }

    /// <summary>
    /// A Romanesque chapel: a long rubble nave under a steep roof, buttresses
    /// between round-headed windows of coloured glass, and a square bell tower
    /// with a spire over an arched door.
    /// </summary>
    private static void Chapel(ModelBuilder b, int w, int h)
    {
        float x0 = 0.5f, x1 = w - 0.5f, z0 = 0.4f, z1 = h - 1.9f;
        Footing(b, x0, z0, x1, z1, 0.2f);
        Hall(b, x0, z0, x1, z1, 0.2f, 2.6f, 2.2f, ridgeAlongX: false, Surface.Rubble, _tiled, eave: 0.3f, gable: 0.28f, frame: false, braces: false);

        // Narrow windows along both sides, buttresses between them.
        for (float z = z0 + 0.9f; z < z1 - 0.5f; z += 1.2f)
        {
            b.At(new Vector3(x0, 1.25f, z), -90f, () => Window(b, 0.32f, 0.85f, shutters: false));
            b.At(new Vector3(x1, 1.25f, z), 90f, () => Window(b, 0.32f, 0.85f, shutters: false));
        }

        for (float z = z0 + 0.3f; z < z1; z += 1.2f)
        {
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                float wall = side < 0 ? x0 : x1;
                b.Box(new Vector3(Math.Min(wall, wall + (side * 0.3f)), 0f, z - 0.13f), new Vector3(Math.Max(wall, wall + (side * 0.3f)), 1.3f, z + 0.13f), Surface.Rubble);
                b.Box(new Vector3(Math.Min(wall, wall + (side * 0.18f)), 1.3f, z - 0.11f), new Vector3(Math.Max(wall, wall + (side * 0.18f)), 2.3f, z + 0.11f), Surface.Rubble);
            }
        }

        // Bell tower in front of the nave, with the door, the belfry openings and a spire.
        float mid = w * 0.5f, t0 = z1, t1 = z1 + 1.5f;
        b.Box(new Vector3(mid - 0.85f, 0f, t0 - 0.1f), new Vector3(mid + 0.85f, 5.2f, t1), Surface.Rubble);
        foreach (float y in (ReadOnlySpan<float>)[1.95f, 4.0f])
        {
            b.Box(new Vector3(mid - 0.9f, y, t0 - 0.15f), new Vector3(mid + 0.9f, y + 0.1f, t1 + 0.05f), Surface.Stone, Dressed); // string courses
        }

        b.At(new Vector3(mid, 0.05f, t1), () => Door(b, 0.75f, 1.65f));
        _stained = false;
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.At(new Vector3(mid + (side * 0.86f), 4.35f, (t0 + t1) * 0.5f), side * 90f, () => Window(b, 0.4f, 0.55f, shutters: false));
        }

        b.At(new Vector3(mid, 4.35f, t1), () => Window(b, 0.4f, 0.55f, shutters: false));
        b.At(new Vector3(mid, 2.5f, t1), () => Window(b, 0.24f, 0.5f, shutters: false));
        Color spire = Weathered;
        float top = 7.8f;
        Vector3 apex = new(mid, top, (t0 + t1) * 0.5f);
        Vector3 a = new(mid - 0.95f, 5.2f, t0 - 0.2f), bb = new(mid + 0.95f, 5.2f, t0 - 0.2f), cc = new(mid + 0.95f, 5.2f, t1 + 0.1f), d = new(mid - 0.95f, 5.2f, t1 + 0.1f);
        b.Triangle(a, bb, apex, Vector3.Forward, Surface.Shingles, spire);
        b.Triangle(bb, cc, apex, Vector3.Right, Surface.Shingles, spire);
        b.Triangle(cc, d, apex, Vector3.Back, Surface.Shingles, spire);
        b.Triangle(d, a, apex, Vector3.Left, Surface.Shingles, spire);
        b.Beam(apex, apex + new Vector3(0f, 0.5f, 0f), 0.05f, 0.05f, Surface.Timber, DarkStain);
        b.Beam(apex + new Vector3(-0.18f, 0.36f, 0f), apex + new Vector3(0.18f, 0.36f, 0f), 0.05f, 0.05f, Surface.Timber, DarkStain);
    }

    /// <summary>
    /// A tavern: a rubble ground floor with a half-timbered upper floor jutting out
    /// over the street, a sign on a bracket, barrels by the door, a trestle table and benches outside.
    /// </summary>
    private static void Tavern(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.45f, x1 = w - 0.45f, z0 = 0.5f, z1 = h - 1.4f;
        const float Jetty = 0.26f;
        Footing(b, x0, z0, x1, z1, 0.2f);
        b.Box(new Vector3(x0, 0.2f, z0), new Vector3(x1, 1.5f, z1), Surface.Rubble);
        Jettying(b, x0 - 0.06f, x1 + 0.06f, z1, Jetty, 1.5f);
        Hall(b, x0 - 0.06f, z0 - 0.06f, x1 + 0.06f, z1 + Jetty, 1.5f, 2.8f, 1.7f, ridgeAlongX: true, Surface.Plaster, _tiled, eave: 0.35f, gable: 0.3f, frame: true, braces: true, wallTint: new Color(0.99f, 0.91f, 0.74f));
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid - 0.6f, 0.2f, z1), () => Door(b, 0.7f, 1.2f));
        b.At(new Vector3(mid + 0.7f, 0.85f, z1), () => Window(b, 0.55f, 0.45f, shutters: true));
        b.At(new Vector3(mid - 0.6f, 2.15f, z1 + Jetty), () => Window(b, 0.45f, 0.45f, shutters: true));
        b.At(new Vector3(mid + 0.7f, 2.15f, z1 + Jetty), () => Window(b, 0.45f, 0.45f, shutters: true));
        smoke.Add(Chimney(b, x1 - 0.5f, z0 + 0.2f, 0.42f, 0.42f, 4.9f));

        // The sign on a bracket over the door.
        b.Beam(new Vector3(mid - 1.2f, 1.75f, z1 + Jetty), new Vector3(mid - 1.2f, 1.75f, z1 + 0.85f), 0.06f, 0.06f, Surface.Timber, DarkOak);
        b.Box(new Vector3(mid - 1.23f, 1.2f, z1 + 0.5f), new Vector3(mid - 1.17f, 1.67f, z1 + 0.83f), Surface.Planks, new Color(0.62f, 0.32f, 0.16f));

        for (int i = 0; i < 3; i++)
        {
            b.At(new Vector3(x0 + 0.35f + (i * 0.5f), 0f, z1 + 0.3f), () => Barrel(b));
        }

        b.At(new Vector3(x1 - 1.0f, 0f, h - 0.55f), () => Table(b, 1.0f, 0.55f, 0.48f));
        b.At(new Vector3(x1 - 1.0f, 0f, h - 0.15f), () => Bench(b, 1.0f));
        b.At(new Vector3(x1 - 1.0f, 0f, h - 0.95f), () => Bench(b, 1.0f));
    }

    /// <summary>A school (task 12.1): a half-timbered hall with windows along both sides and a bell turret over the door.</summary>
    private static void School(ModelBuilder b, int w, int h)
    {
        float x0 = 0.4f, x1 = w - 0.4f, z0 = 0.4f, z1 = h - 1.7f;
        var plaster = new Color(0.98f, 0.93f, 0.80f);
        Footing(b, x0, z0, x1, z1, 0.2f);
        Hall(b, x0, z0, x1, z1, 0.2f, 2.5f, 2.1f, ridgeAlongX: false, Surface.Plaster, _tiled, eave: 0.3f, gable: 0.26f, frame: true, braces: true, wallTint: plaster);

        // Windows along both sides.
        for (float z = z0 + 0.8f; z < z1 - 0.5f; z += 1.1f)
        {
            b.At(new Vector3(x0, 1.3f, z), -90f, () => Window(b, 0.5f, 0.7f, shutters: true));
            b.At(new Vector3(x1, 1.3f, z), 90f, () => Window(b, 0.5f, 0.7f, shutters: true));
        }

        // Bell turret over the porch, with the door below it.
        float mid = w * 0.5f, t0 = z1 - 0.1f, t1 = z1 + 1.1f;
        b.Box(new Vector3(mid - 0.6f, 0f, t0), new Vector3(mid + 0.6f, 3.9f, t1), Surface.Plaster, plaster);
        b.At(new Vector3(mid, 0.05f, t1), () => Door(b, 0.8f, 1.6f));
        b.At(new Vector3(mid, 2.2f, t1), () => Window(b, 0.4f, 0.5f, shutters: false));
        Color roof = Weathered;
        Vector3 apex = new(mid, 5.2f, (t0 + t1) * 0.5f);
        Vector3 a = new(mid - 0.75f, 3.9f, t0 - 0.1f), bb = new(mid + 0.75f, 3.9f, t0 - 0.1f), cc = new(mid + 0.75f, 3.9f, t1 + 0.1f), d = new(mid - 0.75f, 3.9f, t1 + 0.1f);
        b.Triangle(a, bb, apex, Vector3.Forward, Surface.Shingles, roof);
        b.Triangle(bb, cc, apex, Vector3.Right, Surface.Shingles, roof);
        b.Triangle(cc, d, apex, Vector3.Back, Surface.Shingles, roof);
        b.Triangle(d, a, apex, Vector3.Left, Surface.Shingles, roof);
        b.Beam(apex, apex + new Vector3(0f, 0.45f, 0f), 0.05f, 0.05f, Surface.Timber, DarkStain);
        b.Box(new Vector3(mid - 0.12f, 3.35f, t1 - 0.25f), new Vector3(mid + 0.12f, 3.6f, t1 - 0.05f), Surface.Stone, Iron);
    }

    /// <summary>A town hall (task 12.4): a stone hall with two rows of round-headed windows, and a belfry tower with a banner over an arched door.</summary>
    private static void TownHall(ModelBuilder b, int w, int h)
    {
        float x0 = 0.4f, x1 = w - 0.4f, z0 = 0.4f, z1 = h - 1.8f;
        var stone = new Color(0.9f, 0.86f, 0.78f);
        Footing(b, x0, z0, x1, z1, 0.25f);
        Hall(b, x0, z0, x1, z1, 0.25f, 3.6f, 2.8f, ridgeAlongX: true, Surface.Stone, _tiled, eave: 0.35f, gable: 0.3f, frame: false, braces: false, wallTint: stone);

        // Two rows of tall windows along the sides.
        for (float z = z0 + 0.9f; z < z1 - 0.6f; z += 1.3f)
        {
            foreach (float y in (ReadOnlySpan<float>)[0.95f, 2.45f])
            {
                b.At(new Vector3(x0, y, z), -90f, () => Window(b, 0.6f, 0.9f, shutters: true));
                b.At(new Vector3(x1, y, z), 90f, () => Window(b, 0.6f, 0.9f, shutters: true));
            }
        }

        // Belfry tower in front, with steps up to an arched door.
        float mid = w * 0.5f;
        float t0 = z1 + 0.2f, t1 = z1 + 1.6f;
        b.Box(new Vector3(mid - 0.9f, 0f, t0 - 0.1f), new Vector3(mid + 0.9f, 6.2f, t1), Surface.Stone, stone);
        b.Box(new Vector3(mid - 0.8f, 0f, t1), new Vector3(mid + 0.8f, 0.14f, t1 + 0.14f), Surface.Stone, stone * 1.04f);
        b.At(new Vector3(mid, 0.14f, t1), () => Door(b, 0.95f, 2.0f));
        b.At(new Vector3(mid, 3.3f, t1), () => Window(b, 0.4f, 0.55f, shutters: true));
        b.At(new Vector3(mid, 5.0f, t1), () => Window(b, 0.5f, 0.6f, shutters: false));
        foreach (float y in (ReadOnlySpan<float>)[2.6f, 4.4f])
        {
            b.Box(new Vector3(mid - 0.95f, y, t0 - 0.15f), new Vector3(mid + 0.95f, y + 0.1f, t1 + 0.05f), Surface.Stone, Dressed); // string courses
        }
        Color shingle = Weathered;
        Vector3 apex = new(mid, 7.6f, (t0 + t1) * 0.5f);
        Vector3 a = new(mid - 1.05f, 6.2f, t0 - 0.25f), bb = new(mid + 1.05f, 6.2f, t0 - 0.25f), cc = new(mid + 1.05f, 6.2f, t1 + 0.15f), d = new(mid - 1.05f, 6.2f, t1 + 0.15f);
        b.Triangle(a, bb, apex, Vector3.Forward, Surface.Shingles, shingle);
        b.Triangle(bb, cc, apex, Vector3.Right, Surface.Shingles, shingle);
        b.Triangle(cc, d, apex, Vector3.Back, Surface.Shingles, shingle);
        b.Triangle(d, a, apex, Vector3.Left, Surface.Shingles, shingle);
        b.Beam(apex, apex + new Vector3(0f, 1.6f, 0f), 0.06f, 0.06f, Surface.Timber, DarkStain);
        b.Box(new Vector3(apex.X, apex.Y + 1.2f, apex.Z), new Vector3(apex.X + 0.7f, apex.Y + 1.6f, apex.Z + 0.02f), Surface.Planks, new Color(0.7f, 0.2f, 0.2f));
    }

    /// <summary>A cemetery: a low dry-stone wall with a lych gate in the middle of the south side.</summary>
    private static void CemeteryWall(ModelBuilder b, int w, int h)
    {
        var stone = new Color(0.92f, 0.9f, 0.86f);
        const float In = 0.15f, Thick = 0.32f, High = 0.55f;
        float gate0 = (w * 0.5f) - 0.7f, gate1 = (w * 0.5f) + 0.7f;
        b.Box(new Vector3(In, 0f, In), new Vector3(w - In, High, In + Thick), Surface.Rubble, stone);
        b.Box(new Vector3(In, 0f, In), new Vector3(In + Thick, High, h - In), Surface.Rubble, stone);
        b.Box(new Vector3(w - In - Thick, 0f, In), new Vector3(w - In, High, h - In), Surface.Rubble, stone);
        b.Box(new Vector3(In, 0f, h - In - Thick), new Vector3(gate0, High, h - In), Surface.Rubble, stone);
        b.Box(new Vector3(gate1, 0f, h - In - Thick), new Vector3(w - In, High, h - In), Surface.Rubble, stone);

        // Lych gate: two posts and a small roof.
        foreach (float x in (ReadOnlySpan<float>)[gate0, gate1])
        {
            Post(b, x, h - In - (Thick * 0.5f), 0f, 1.7f, 0.1f);
        }

        float zc = h - In - (Thick * 0.5f);
        b.Slab(new Vector3(gate0 - 0.2f, 2.05f, zc), new Vector3(gate1 + 0.2f, 2.05f, zc), new Vector3(gate1 + 0.2f, 1.65f, zc + 0.5f), new Vector3(gate0 - 0.2f, 1.65f, zc + 0.5f), 0.06f, _tiled);
        b.Slab(new Vector3(gate1 + 0.2f, 2.05f, zc), new Vector3(gate0 - 0.2f, 2.05f, zc), new Vector3(gate0 - 0.2f, 1.65f, zc - 0.5f), new Vector3(gate1 + 0.2f, 1.65f, zc - 0.5f), 0.06f, _tiled);
    }

    /// <summary>A gravestone on its mound, for one cemetery cell (drawn per grave).</summary>
    public static ArrayMesh Gravestone()
    {
        var b = new ModelBuilder();
        b.Blob(new Vector3(0f, 0f, 0.08f), new Vector3(0.28f, 0.08f, 0.42f), 4, 8, Surface.Dirt, new Color(0.55f, 0.5f, 0.42f));
        b.Box(new Vector3(-0.17f, 0f, -0.36f), new Vector3(0.17f, 0.5f, -0.27f), Surface.Stone, new Color(0.78f, 0.77f, 0.74f));
        b.Cylinder(new Vector3(0f, 0.5f, -0.36f), new Vector3(0f, 0.5f, -0.27f), 0.17f, 0.17f, 8, Surface.Stone, new Color(0.78f, 0.77f, 0.74f), caps: Surface.Stone, capTint: new Color(0.78f, 0.77f, 0.74f));
        return b.ToMesh();
    }

    /// <summary>A stone cottage: thick fieldstone walls with dressed quoins, a tiled roof, an arched door, a chimney at each gable.</summary>
    private static void StoneHouse(ModelBuilder b, int w, int h, int variant, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 0.5f, z0 = 0.7f, z1 = h - 0.75f;
        var tint = variant == 1 ? new Color(1f, 0.97f, 0.92f) : variant == 2 ? new Color(0.93f, 0.92f, 0.92f) : new Color(1f, 0.95f, 0.88f);
        Hall(b, x0, z0, x1, z1, 0f, 1.85f, 1.45f, ridgeAlongX: true, Surface.Rubble, _tiled, eave: 0.3f, gable: 0.26f, frame: false, braces: false, wallTint: tint);

        // Quoins: lighter dressed stones up the corners.
        foreach (float cx in (ReadOnlySpan<float>)[x0, x1])
        {
            foreach (float cz in (ReadOnlySpan<float>)[z0, z1])
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.05f + (i * 0.45f);
                    b.Box(new Vector3(cx - 0.12f, y, cz - 0.12f), new Vector3(cx + 0.12f, y + 0.3f, cz + 0.12f), Surface.Stone, Dressed);
                }
            }
        }

        float doorX = variant == 2 ? w - 1.45f : 1.45f;
        float windowX = w - doorX;
        b.At(new Vector3(doorX, 0f, z1), () => Door(b, 0.64f, 1.4f));
        b.At(new Vector3(windowX, 0.95f, z1), () => Window(b, 0.5f, 0.5f, shutters: true));
        b.At(new Vector3(1.3f, 0.95f, z0), 180f, () => Window(b, 0.46f, 0.5f, shutters: true));
        b.At(new Vector3(w - 1.3f, 0.95f, z0), 180f, () => Window(b, 0.46f, 0.5f, shutters: true));
        b.Box(new Vector3(doorX - 0.5f, 0f, z1), new Vector3(doorX + 0.5f, 0.1f, z1 + 0.5f), Surface.Stone);

        smoke.Add(Chimney(b, x0 - 0.3f, (z0 + z1) * 0.5f - 0.25f, 0.45f, 0.5f, 3.85f));
        if (variant != 0)
        {
            smoke.Add(Chimney(b, x1 - 0.15f, (z0 + z1) * 0.5f - 0.25f, 0.45f, 0.5f, 3.85f));
        }

        b.At(new Vector3(windowX + 0.6f, 0f, z1 + 0.3f), () => Barrel(b));
        b.At(new Vector3(x1 + 0.08f, 0f, z0 + 0.4f), () => FirewoodStack(b, 0.32f, (z1 - z0) * 0.5f, 0.6f));
    }

    /// <summary>
    /// A boarding house: a long half-timbered upper floor jutting out over a
    /// rubble ground floor, several doors and windows, two chimneys and an outside stair.
    /// </summary>
    private static void BoardingHouse(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.4f, x1 = w - 0.4f, z0 = 0.6f, z1 = h - 0.9f;
        const float Jetty = 0.26f;
        Footing(b, x0, z0, x1, z1, 0.2f);
        b.Box(new Vector3(x0, 0.2f, z0), new Vector3(x1, 1.6f, z1), Surface.Rubble);
        Jettying(b, x0 - 0.05f, x1 + 0.05f, z1, Jetty, 1.6f);
        b.Box(new Vector3(x0 - 0.08f, 1.6f, z0 - 0.08f), new Vector3(x1 + 0.08f, 1.72f, z0 + 0.1f), Surface.Timber, DarkOak);
        Hall(b, x0 - 0.05f, z0 - 0.05f, x1 + 0.05f, z1 + Jetty, 1.72f, 3.2f, 1.7f, ridgeAlongX: true, Surface.Plaster, _tiled, eave: 0.35f, gable: 0.3f, frame: true, braces: true, wallTint: new Color(0.98f, 0.95f, 0.86f));

        // Three doors on the ground floor, a row of windows upstairs and down.
        for (int i = 0; i < 3; i++)
        {
            float x = x0 + ((x1 - x0) * (i + 0.5f) / 3f);
            b.At(new Vector3(x - 0.35f, 0.2f, z1), () => Door(b, 0.58f, 1.2f));
            b.At(new Vector3(x + 0.4f, 0.9f, z1), () => Window(b, 0.4f, 0.42f, shutters: true));
            b.At(new Vector3(x - 0.3f, 2.3f, z1 + Jetty), () => Window(b, 0.42f, 0.46f, shutters: true));
            b.At(new Vector3(x + 0.35f, 2.3f, z1 + Jetty), () => Window(b, 0.42f, 0.46f, shutters: true));
            b.At(new Vector3(x, 2.25f, z0 - 0.05f), 180f, () => Window(b, 0.42f, 0.46f, shutters: true));
        }

        // Outside stair up the east gable to an upper door.
        for (int step = 0; step < 7; step++)
        {
            float y = 0.2f + (step * 0.22f);
            float z = z1 - 0.2f - (step * 0.28f);
            b.Box(new Vector3(x1 + 0.1f, y, z - 0.28f), new Vector3(x1 + 0.7f, y + 0.08f, z), Surface.Planks);
        }

        Post(b, x1 + 0.7f, z1 - 0.2f, 0f, 1.0f, 0.06f);
        b.At(new Vector3(x1 + 0.05f, 1.72f, (z0 + z1) * 0.5f - 0.3f), 90f, () => Door(b, 0.55f, 1.1f));

        smoke.Add(Chimney(b, x0 + 1.2f, z0 + 0.1f, 0.42f, 0.42f, 5.6f));
        smoke.Add(Chimney(b, x1 - 1.2f, z0 + 0.1f, 0.42f, 0.42f, 5.6f));
        b.At(new Vector3(x0 + 0.4f, 0f, z1 + 0.35f), () => Barrel(b));
        b.At(new Vector3(x0 + 0.95f, 0f, z1 + 0.3f), () => Bench(b, 0.9f));
        b.At(new Vector3(x0 - 0.05f, 0f, z0 + 0.3f), () => FirewoodStack(b, 0.36f, z1 - z0 - 0.6f, 0.85f));
    }

    /// <summary>A tithe barn: boarded walls on a rubble plinth under a steep thatch, great ledged doors and a hay door above.</summary>
    private static void Barn(ModelBuilder b, int w, int h)
    {
        float x0 = 0.45f, x1 = w - 0.45f, z0 = 0.5f, z1 = h - 0.6f;
        Footing(b, x0, z0, x1, z1, 0.45f);
        Hall(b, x0, z0, x1, z1, 0.45f, 2.5f, 2.2f, ridgeAlongX: false, Surface.Planks, Surface.Thatch, eave: 0.38f, gable: 0.3f, frame: true, braces: false, wallTint: new Color(0.9f, 0.84f, 0.76f));

        // Double doors of boards on ledges and braces, and a hay door in the gable above.
        float mid = w * 0.5f;
        b.At(new Vector3(mid, 0.45f, z1), () =>
        {
            BeginOpening(b, new Vector3(0f, 0.875f, 0.06f), 1.1f, 1.0f);
            b.Box(new Vector3(-0.95f, 0f, 0f), new Vector3(0.95f, 1.75f, 0.05f), Surface.Planks, Oak);
            b.Tag = 0f;
            foreach (float side in (ReadOnlySpan<float>)[-0.48f, 0.48f])
            {
                foreach (float y in (ReadOnlySpan<float>)[0.25f, 1.45f])
                {
                    b.Beam(new Vector3(side - 0.42f, y, 0.07f), new Vector3(side + 0.42f, y, 0.07f), 0.04f, 0.1f, Surface.Timber, DarkOak);
                    b.Box(new Vector3(side - 0.45f, y - 0.02f, 0.09f), new Vector3(side - 0.05f, y + 0.02f, 0.1f), Surface.Plain, Iron);
                }

                b.Beam(new Vector3(side - (0.38f * MathF.Sign(side)), 0.3f, 0.07f), new Vector3(side + (0.38f * MathF.Sign(side)), 1.4f, 0.07f), 0.04f, 0.09f, Surface.Timber, DarkOak);
            }

            Frame(b, 1.9f, 1.75f, 0.12f);
            b.Beam(new Vector3(0f, 0f, 0.06f), new Vector3(0f, 1.75f, 0.06f), 0.05f, 0.04f, Surface.Timber);
        });
        b.At(new Vector3(mid, 2.75f, z1), () =>
        {
            BeginOpening(b, new Vector3(0f, 0.35f, 0.06f), 0.45f, 0.45f);
            b.Box(new Vector3(-0.35f, 0f, 0f), new Vector3(0.35f, 0.7f, 0.04f), Surface.Planks, Oak);
            b.Tag = 0f;
            Frame(b, 0.7f, 0.7f, 0.08f);
        });
        b.Beam(new Vector3(mid, 3.62f, z1 + 0.05f), new Vector3(mid, 3.62f, z1 + 0.7f), 0.1f, 0.1f, Surface.Timber, DarkOak); // hoist beam
        // A ramp of earth and boards up to the threshold.
        b.Slab(new Vector3(mid - 1.05f, 0.45f, z1 + 0.07f), new Vector3(mid + 1.05f, 0.45f, z1 + 0.07f), new Vector3(mid + 1.05f, 0.02f, z1 + 0.55f), new Vector3(mid - 1.05f, 0.02f, z1 + 0.55f), 0.06f, Surface.Planks, Oak);

        // A lean-to along one side, open at the front, with stores under it.
        float lx0 = 0.02f, lx1 = x0;
        _ = lx0;
        b.At(new Vector3(x1 + 0.12f, 0f, z0 + 0.6f), () => Crate(b, 0.5f));
        b.At(new Vector3(x1 + 0.1f, 0f, z0 + 1.25f), 20f, () => Crate(b, 0.42f));
        b.At(new Vector3(x1 + 0.2f, 0.5f, z0 + 0.62f), 35f, () => Crate(b, 0.34f));
        b.At(new Vector3(x1 + 0.22f, 0f, z0 + 2.1f), () => Sack(b));
        b.At(new Vector3(x1 + 0.2f, 0f, z0 + 2.55f), 70f, () => Sack(b));
        b.At(new Vector3(lx1 - 0.22f, 0f, z1 - 0.5f), () => Barrel(b));
        b.At(new Vector3(lx1 - 0.22f, 0f, z1 - 1.0f), () => Barrel(b));
        b.At(new Vector3(lx1 - 0.2f, 0f, z0 + 1.2f), () => HayBale(b));
        for (int i = 0; i < 4; i++)
        {
            b.At(new Vector3(x0 + 0.9f + (i * ((x1 - x0 - 1.8f) / 3f)), 1.5f, z0), 180f, () => Window(b, 0.3f, 0.36f, shutters: false));
        }
    }

    private static void GatherersHut(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.45f, x1 = w - 1.3f, z0 = 0.6f, z1 = h - 1.0f;
        Footing(b, x0, z0, x1, z1, 0.18f);
        Hall(b, x0, z0, x1, z1, 0.16f, 1.45f, 1.15f, ridgeAlongX: false, Surface.Planks, Surface.Thatch, eave: 0.34f, gable: 0.28f, frame: true, braces: false);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid, 0.16f, z1), () => Door(b, 0.58f, 1.15f));
        b.At(new Vector3(x1, 0.95f, (z0 + z1) * 0.5f), 90f, () => Window(b, 0.45f, 0.45f, shutters: true));
        smoke.Add(Chimney(b, x0 + 0.5f, z0 + 0.5f, 0.36f, 0.36f, 3.0f));

        // An awning with a table of produce, baskets and a drying rack.
        float ax0 = x1 + 0.1f, ax1 = w - 0.15f;
        b.Slab(new Vector3(x1, 1.5f, z0 + 0.3f), new Vector3(x1, 1.5f, z1 - 0.1f), new Vector3(ax1, 1.2f, z1 - 0.1f), new Vector3(ax1, 1.2f, z0 + 0.3f), 0.07f, Surface.Thatch);
        Post(b, ax1 - 0.08f, z0 + 0.4f, 0f, 1.18f, 0.08f);
        Post(b, ax1 - 0.08f, z1 - 0.2f, 0f, 1.18f, 0.08f);
        b.At(new Vector3((ax0 + ax1) * 0.5f, 0f, (z0 + z1) * 0.5f), () =>
        {
            Table(b, 0.6f, 1.3f, 0.5f);
            b.At(new Vector3(0f, 0.5f, -0.35f), () => Basket(b, new Color(0.62f, 0.14f, 0.2f)));
            b.At(new Vector3(0.02f, 0.5f, 0.05f), () => Basket(b, new Color(0.75f, 0.62f, 0.3f)));
            b.At(new Vector3(-0.03f, 0.5f, 0.42f), () => Basket(b, new Color(0.35f, 0.48f, 0.2f)));
        });
        b.At(new Vector3(0.9f, 0f, h - 0.5f), () => DryingRack(b, 1.5f, herbs: true));
        b.At(new Vector3(x1 - 0.3f, 0f, h - 0.55f), () => Basket(b, new Color(0.62f, 0.14f, 0.2f)));
        b.At(new Vector3(x1 + 0.2f, 0f, h - 0.5f), () => Sack(b));
    }

    private static void HuntingCabin(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 1.2f, z0 = 0.6f, z1 = h - 0.95f;
        Footing(b, x0, z0, x1, z1, 0.2f);
        Hall(b, x0, z0, x1, z1, 0.18f, 1.5f, 1.2f, ridgeAlongX: true, Surface.Logs, Surface.Shingles, eave: 0.3f, gable: 0.26f, frame: false, braces: false);
        float doorX = x0 + 0.95f;
        b.At(new Vector3(doorX, 0.18f, z1), () => Door(b, 0.6f, 1.15f));
        b.At(new Vector3(x1 - 0.75f, 0.95f, z1), () => Window(b, 0.42f, 0.42f, shutters: true));
        b.At(new Vector3(doorX, 1.5f, z1 + 0.06f), () => Antlers(b));
        smoke.Add(Chimney(b, x1 - 0.55f, z0 + 0.35f, 0.4f, 0.4f, 3.15f));

        // Hides stretched on frames, and game hanging from a rack.
        b.At(new Vector3(w - 0.55f, 0f, 1.3f), 90f, () => HideFrame(b));
        b.At(new Vector3(w - 0.55f, 0f, 2.6f), 90f, () => HideFrame(b));
        b.At(new Vector3(1.6f, 0f, h - 0.4f), () => DryingRack(b, 1.6f, herbs: false));
        b.At(new Vector3(x1 - 0.2f, 0f, h - 0.5f), () => ChoppingBlock(b));
        b.At(new Vector3(x0 - 0.2f, 0f, z1 - 0.4f), () => Barrel(b));
    }

    /// <summary>
    /// A fisherman's hut at the back of the plot, a plank landing in front and
    /// a pier running out over the water past the +Z edge (the view turns the
    /// model so that edge faces the water), with a moored boat, nets and fish drying.
    /// </summary>
    private static void FishingDock(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.35f, x1 = w * 0.55f, z0 = 0.3f, z1 = h * 0.55f;
        Footing(b, x0, z0, x1, z1, 0.18f);
        Hall(b, x0, z0, x1, z1, 0.16f, 1.35f, 1.0f, ridgeAlongX: true, Surface.Planks, Surface.Thatch, eave: 0.28f, gable: 0.22f, frame: false, braces: false, wallTint: DarkStain);
        b.At(new Vector3((x0 + x1) * 0.5f, 0.16f, z1), () => Door(b, 0.55f, 1.05f));
        smoke.Add(Chimney(b, x0 + 0.3f, z0 + 0.25f, 0.34f, 0.34f, 2.8f));

        // Landing: planks from the hut to the water's edge, and the pier beyond it.
        float deckY = 0.22f;
        float pierX0 = w * 0.62f, pierX1 = pierX0 + 1.0f, pierEnd = h + 2.6f;
        b.Box(new Vector3(0.2f, 0.02f, z1 + 0.1f), new Vector3(w - 0.2f, deckY, h - 0.05f), Surface.Planks, new Color(0.85f, 0.8f, 0.72f), bottom: true);
        b.Box(new Vector3(pierX0, deckY - 0.12f, h - 0.1f), new Vector3(pierX1, deckY, pierEnd), Surface.Planks, new Color(0.8f, 0.75f, 0.68f), bottom: true);
        for (float z = h + 0.3f; z <= pierEnd; z += 1.1f)
        {
            foreach (float x in (ReadOnlySpan<float>)[pierX0 + 0.05f, pierX1 - 0.05f])
            {
                b.Cylinder(new Vector3(x, -1.4f, z), new Vector3(x, deckY + 0.18f, z), 0.07f, 0.06f, 6, Surface.Bark);
            }
        }

        // A rowing boat tied alongside the pier.
        b.At(new Vector3(pierX1 + 0.55f, -0.05f, pierEnd - 1.0f), () => Boat(b));

        // Fish drying on a rack, a net hung between two poles, baskets and a barrel.
        b.At(new Vector3(x1 + 0.6f, deckY, z0 + 0.6f), 90f, () => FishRack(b, 1.3f));
        b.At(new Vector3(0.9f, deckY, h - 0.45f), () => NetFrame(b, 1.3f));
        b.At(new Vector3(pierX0 - 0.35f, deckY, h - 0.4f), () => Basket(b, new Color(0.62f, 0.66f, 0.7f)));
        b.At(new Vector3(x1 + 0.25f, deckY, z1 + 0.35f), () => Barrel(b));
    }

    /// <summary>A split-rail fence round the orchard with a gate gap in the middle of the +Z side (the trees are drawn by OrchardView).</summary>
    private static void OrchardFence(ModelBuilder b, int w, int h)
    {
        const float Inset = 0.12f;
        float x0 = Inset, x1 = w - Inset, z0 = Inset, z1 = h - Inset;
        float gate0 = (w * 0.5f) - 0.6f, gate1 = (w * 0.5f) + 0.6f;
        void Run(Vector3 from, Vector3 to)
        {
            float length = from.DistanceTo(to);
            int posts = Math.Max(1, (int)MathF.Ceiling(length / 1.6f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 at = from.Lerp(to, (float)i / posts);
                Post(b, at.X, at.Z, 0f, 0.72f, 0.07f);
            }

            foreach (float y in (ReadOnlySpan<float>)[0.32f, 0.6f])
            {
                b.Beam(from + new Vector3(0f, y, 0f), to + new Vector3(0f, y, 0f), 0.045f, 0.06f, Surface.Timber, DarkStain);
            }
        }

        Run(new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0));
        Run(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1));
        Run(new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1));
        Run(new Vector3(x0, 0f, z1), new Vector3(gate0, 0f, z1));
        Run(new Vector3(gate1, 0f, z1), new Vector3(x1, 0f, z1));
    }

    /// <summary>A tailor's: a half-timbered workshop, cloth and hides hung to air, a cutting table under an awning.</summary>
    private static void Tailor(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.45f, x1 = w - 1.2f, z0 = 0.55f, z1 = h - 1.05f;
        Footing(b, x0, z0, x1, z1, 0.2f);
        Hall(b, x0, z0, x1, z1, 0.18f, 1.55f, 1.2f, ridgeAlongX: true, Surface.Plaster, _tiled, eave: 0.3f, gable: 0.26f, frame: true, braces: true);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid - 0.35f, 0.18f, z1), () => Door(b, 0.58f, 1.15f));
        b.At(new Vector3(mid + 0.55f, 0.95f, z1), () => Window(b, 0.44f, 0.44f, shutters: true));
        smoke.Add(Chimney(b, x1 - 0.35f, z0 + 0.3f, 0.34f, 0.34f, 3.2f));

        // Lengths of cloth and two hides on a line, in different colours.
        float lx = w - 0.6f;
        Post(b, lx, 0.5f, 0f, 1.35f, 0.06f);
        Post(b, lx, h - 0.4f, 0f, 1.35f, 0.06f);
        b.Beam(new Vector3(lx, 1.32f, 0.5f), new Vector3(lx, 1.32f, h - 0.4f), 0.03f, 0.03f, Surface.Timber);
        Color[] cloths = [new(0.62f, 0.22f, 0.18f), new(0.25f, 0.35f, 0.55f), new(0.85f, 0.8f, 0.68f), new(0.55f, 0.38f, 0.24f)];
        for (int i = 0; i < cloths.Length; i++)
        {
            float z = 0.8f + (i * ((h - 1.6f) / cloths.Length));
            b.Quad(new Vector3(lx, 1.3f, z), new Vector3(lx, 1.3f, z + 0.45f), new Vector3(lx, 0.55f, z + 0.45f), new Vector3(lx, 0.55f, z), Vector3.Right, Surface.Canvas, cloths[i]);
            b.Quad(new Vector3(lx, 1.3f, z), new Vector3(lx, 1.3f, z + 0.45f), new Vector3(lx, 0.55f, z + 0.45f), new Vector3(lx, 0.55f, z), Vector3.Left, Surface.Canvas, cloths[i] * 0.8f);
        }

        // A cutting table with a bolt of cloth, and a basket of wool.
        b.At(new Vector3(mid, 0f, h - 0.45f), () => Table(b, 1.2f, 0.55f, 0.5f));
        b.Cylinder(new Vector3(mid - 0.4f, 0.62f, h - 0.45f), new Vector3(mid + 0.2f, 0.62f, h - 0.45f), 0.1f, 0.1f, 8, Surface.Canvas, cloths[1], caps: Surface.Canvas, capTint: cloths[1] * 0.8f);
        b.At(new Vector3(x0 + 0.3f, 0f, h - 0.4f), () => Basket(b, new Color(0.9f, 0.88f, 0.82f)));
    }

    /// <summary>
    /// A quarry: a stepped stone face being cut back, squared blocks waiting,
    /// a timber derrick with its rope, and a lean-to for the tools.
    /// </summary>
    private static void Quarry(ModelBuilder b, int w, int h)
    {
        var raw = new Color(0.62f, 0.60f, 0.56f);
        var cut = new Color(0.78f, 0.75f, 0.70f);
        b.Box(new Vector3(0.2f, 0f, 0.2f), new Vector3(w - 0.2f, 0.05f, h - 0.2f), Surface.Dirt);

        // The face: three terraces of rough stone at the back, cut in uneven
        // blocks, with loose rock at their feet.
        uint seed = 17;
        for (int step = 0; step < 3; step++)
        {
            float z0 = 0.3f + (step * 0.9f);
            float z1 = z0 + 0.95f;
            float top = 1.5f - (step * 0.45f);
            for (float x = 0.3f; x < w - 0.35f; x += 0.85f)
            {
                float jitter = Hash01(seed++) * 0.35f;
                float x1 = Math.Min(w - 0.3f, x + 0.85f);
                b.Box(new Vector3(x, 0f, z0), new Vector3(x1, top - jitter, z1), Surface.Rock, raw * (0.86f + (Hash01(seed++) * 0.14f)));
            }
        }

        for (int i = 0; i < 6; i++)
        {
            var at = new Vector3(0.6f + (Hash01(seed++) * (w - 1.2f)), 0.12f, 3.1f + (Hash01(seed++) * 0.6f));
            b.Blob(at, new Vector3(0.22f, 0.15f, 0.2f), 3, 6, Surface.Rock, raw, seed++, 0.25f);
        }

        // Cut blocks stacked in front.
        for (int i = 0; i < 5; i++)
        {
            float x = 0.7f + (i * 0.75f);
            b.Box(new Vector3(x, 0.05f, h - 1.6f), new Vector3(x + 0.6f, 0.45f, h - 1.1f), Surface.Stone, cut);
            if (i % 2 == 0)
            {
                b.Box(new Vector3(x + 0.1f, 0.45f, h - 1.55f), new Vector3(x + 0.55f, 0.82f, h - 1.15f), Surface.Stone, cut * 0.95f);
            }
        }

        // A derrick: mast, boom and a block hanging from the rope.
        var foot = new Vector3(w - 1.3f, 0f, h * 0.55f);
        b.Beam(foot, foot + new Vector3(0f, 3.4f, 0f), 0.14f, 0.14f, Surface.Timber);
        b.Beam(foot + new Vector3(0f, 3.1f, 0f), foot + new Vector3(-2.4f, 2.6f, -1.2f), 0.1f, 0.1f, Surface.Timber);
        b.Beam(foot + new Vector3(0f, 3.3f, 0f), foot + new Vector3(0.9f, 0f, 0.9f), 0.06f, 0.06f, Surface.Timber);
        b.Beam(foot + new Vector3(-2.4f, 2.6f, -1.2f), foot + new Vector3(-2.4f, 1.2f, -1.2f), 0.02f, 0.02f, Surface.Plain, new Color(0.5f, 0.42f, 0.3f));
        b.Box(foot + new Vector3(-2.65f, 0.9f, -1.4f), foot + new Vector3(-2.15f, 1.2f, -1.0f), Surface.Stone, cut);

        // A lean-to with picks and a barrel.
        float sx = 0.4f, sz = h - 0.9f;
        Post(b, sx, sz, 0f, 1.3f, 0.08f);
        Post(b, sx + 1.4f, sz, 0f, 1.3f, 0.08f);
        b.Slab(new Vector3(sx - 0.1f, 1.45f, sz - 0.7f), new Vector3(sx + 1.5f, 1.45f, sz - 0.7f), new Vector3(sx + 1.5f, 1.25f, sz + 0.2f), new Vector3(sx - 0.1f, 1.25f, sz + 0.2f), 0.06f, Surface.Planks);
        b.At(new Vector3(sx + 1.0f, 0.05f, sz - 0.2f), () => Barrel(b));
    }

    /// <summary>
    /// A mine: a timber portal into the hillside at the +Z edge (the view turns
    /// it to face the mountain), rails out to a cart, and heaps of ore and spoil.
    /// </summary>
    private static void Mine(ModelBuilder b, int w, int h)
    {
        b.Box(new Vector3(0.2f, 0f, 0.2f), new Vector3(w - 0.2f, 0.05f, h - 0.2f), Surface.Dirt);
        float cx = w * 0.5f;
        float z = h - 0.15f;

        // The portal: two posts, a lintel and a dark mouth behind them.
        b.Box(new Vector3(cx - 0.75f, 0f, z - 0.05f), new Vector3(cx + 0.75f, 1.6f, z + 0.6f), Surface.Plain, new Color(0.05f, 0.05f, 0.05f));
        foreach (float x in (ReadOnlySpan<float>)[cx - 0.85f, cx + 0.85f])
        {
            b.Beam(new Vector3(x, 0f, z - 0.1f), new Vector3(x, 1.75f, z - 0.1f), 0.2f, 0.2f, Surface.Bark);
        }

        b.Beam(new Vector3(cx - 1.05f, 1.8f, z - 0.1f), new Vector3(cx + 1.05f, 1.8f, z - 0.1f), 0.22f, 0.24f, Surface.Bark);

        // The hillside the mouth is cut into: a mass of rock over and around the portal.
        var rock = new Color(0.55f, 0.53f, 0.5f);
        b.Blob(new Vector3(cx, 1.3f, z + 1.6f), new Vector3(2.0f, 1.5f, 1.3f), 5, 9, Surface.Rock, rock, 51, 0.18f);
        b.Blob(new Vector3(cx - 1.55f, 0.55f, z + 0.55f), new Vector3(0.6f, 0.6f, 0.6f), 4, 7, Surface.Rock, rock * 0.95f, 52, 0.22f);
        b.Blob(new Vector3(cx + 1.55f, 0.6f, z + 0.55f), new Vector3(0.6f, 0.65f, 0.6f), 4, 7, Surface.Rock, rock * 1.03f, 53, 0.22f);

        // Rails out of the mouth, and a cart.
        foreach (float x in (ReadOnlySpan<float>)[cx - 0.3f, cx + 0.3f])
        {
            b.Beam(new Vector3(x, 0.08f, z - 0.1f), new Vector3(x, 0.08f, 0.6f), 0.05f, 0.04f, Surface.Plain, Iron);
        }

        for (float sz = 0.7f; sz < z; sz += 0.45f)
        {
            b.Box(new Vector3(cx - 0.45f, 0.02f, sz), new Vector3(cx + 0.45f, 0.07f, sz + 0.12f), Surface.Timber);
        }

        b.Box(new Vector3(cx - 0.4f, 0.25f, 1.0f), new Vector3(cx + 0.4f, 0.7f, 1.8f), Surface.Planks, DarkStain);
        b.Blob(new Vector3(cx, 0.72f, 1.4f), new Vector3(0.32f, 0.12f, 0.36f), 3, 6, Surface.Rock, new Color(0.35f, 0.3f, 0.28f), 41, 0.25f);
        foreach (float x in (ReadOnlySpan<float>)[cx - 0.42f, cx + 0.42f])
        {
            foreach (float wz in (ReadOnlySpan<float>)[1.15f, 1.65f])
            {
                b.Cylinder(new Vector3(x, 0.17f, wz), new Vector3(x + (x < cx ? -0.04f : 0.04f), 0.17f, wz), 0.13f, 0.13f, 8, Surface.Plain, Iron, caps: Surface.Plain, capTint: Iron);
            }
        }

        // Ore and spoil heaps either side.
        b.Blob(new Vector3(0.9f, 0.2f, h * 0.45f), new Vector3(0.7f, 0.35f, 0.8f), 4, 7, Surface.Rock, new Color(0.46f, 0.30f, 0.22f), 43, 0.3f);
        b.Blob(new Vector3(w - 0.9f, 0.2f, h * 0.4f), new Vector3(0.7f, 0.4f, 0.8f), 4, 7, Surface.Rock, new Color(0.22f, 0.21f, 0.2f), 47, 0.3f);
        b.At(new Vector3(w - 0.6f, 0.05f, 0.6f), () => Barrel(b));
    }

    private static float Hash01(uint n)
    {
        n ^= n >> 16;
        n *= 0x7FEB352Du;
        n ^= n >> 15;
        n *= 0x846CA68Bu;
        n ^= n >> 16;
        return (n & 0xFFFFFF) / 16777216f;
    }

    /// <summary>A plank water trough on short legs.</summary>
    private static void Trough(ModelBuilder b)
    {
        b.Box(new Vector3(-0.6f, 0.15f, -0.2f), new Vector3(0.6f, 0.45f, 0.2f), Surface.Planks, DarkStain, bottom: true);
        b.Box(new Vector3(-0.52f, 0.4f, -0.13f), new Vector3(0.52f, 0.43f, 0.13f), Surface.Plain, new Color(0.16f, 0.24f, 0.30f));
        foreach (float x in (ReadOnlySpan<float>)[-0.5f, 0.5f])
        {
            b.Box(new Vector3(x - 0.05f, 0f, -0.18f), new Vector3(x + 0.05f, 0.16f, 0.18f), Surface.Timber);
        }
    }

    /// <summary>A small clinker rowing boat, about 2.2 long, bow towards +Z.</summary>
    private static void Boat(ModelBuilder b)
    {
        var hull = new Color(0.62f, 0.5f, 0.38f);
        const float L = 1.1f, W = 0.42f, D = 0.32f;
        Vector3 bow = new(0f, D, L), stern = new(0f, D * 0.85f, -L), keelBow = new(0f, 0f, L * 0.7f), keelStern = new(0f, 0.02f, -L * 0.8f);
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var rim = new Vector3(W * side, D, 0f);
            var bilge = new Vector3(W * 0.6f * side, 0.04f, 0f);
            Vector3 outward = new(side, -0.3f, 0f);
            b.Quad(stern + new Vector3(W * 0.7f * side, 0f, 0f), rim, bilge, keelStern, outward, Surface.Planks, hull);
            b.Quad(rim, bow, keelBow, bilge, outward, Surface.Planks, hull);
            b.Quad(stern + new Vector3(W * 0.7f * side, 0f, 0f), rim, bilge, keelStern, -outward, Surface.Planks, hull * 0.7f);
            b.Quad(rim, bow, keelBow, bilge, -outward, Surface.Planks, hull * 0.7f);
            b.Beam(stern + new Vector3(W * 0.7f * side, 0f, 0f), rim, 0.04f, 0.05f, Surface.Timber);
            b.Beam(rim, bow, 0.04f, 0.05f, Surface.Timber);
        }

        b.Quad(stern + new Vector3(-W * 0.7f, 0f, 0f), stern + new Vector3(W * 0.7f, 0f, 0f), keelStern + new Vector3(W * 0.3f, 0f, 0f), keelStern + new Vector3(-W * 0.3f, 0f, 0f), Vector3.Forward, Surface.Planks, hull);
        b.Box(new Vector3(-W * 0.55f, 0.04f, keelStern.Z + 0.1f), new Vector3(W * 0.55f, 0.06f, keelBow.Z - 0.1f), Surface.Planks, hull * 0.6f);
        b.Box(new Vector3(-W * 0.8f, D - 0.1f, -0.15f), new Vector3(W * 0.8f, D - 0.05f, 0.1f), Surface.Planks, hull); // thwart
        b.Beam(new Vector3(-0.1f, D, -0.3f), new Vector3(0.5f, D + 0.05f, 0.9f), 0.03f, 0.03f, Surface.Timber); // oar
    }

    /// <summary>Fish hung by the tail from a rail.</summary>
    private static void FishRack(ModelBuilder b, float length)
    {
        float hl = length * 0.5f;
        Post(b, -hl, 0f, 0f, 1.0f, 0.07f);
        Post(b, hl, 0f, 0f, 1.0f, 0.07f);
        b.Beam(new Vector3(-hl - 0.08f, 0.97f, 0f), new Vector3(hl + 0.08f, 0.97f, 0f), 0.05f, 0.05f, Surface.Timber);
        int count = (int)(length / 0.2f);
        for (int i = 0; i < count; i++)
        {
            float x = -hl + 0.15f + (i * ((length - 0.3f) / Math.Max(1, count - 1)));
            var scales = new Color(0.62f + ((i % 3) * 0.05f), 0.66f, 0.68f);
            b.Blob(new Vector3(x, 0.74f, 0f), new Vector3(0.045f, 0.17f, 0.03f), 3, 5, Surface.Plain, scales, (uint)i + 5, 0.08f);
        }
    }

    /// <summary>A fishing net hung to dry between two poles.</summary>
    private static void NetFrame(ModelBuilder b, float length)
    {
        float hl = length * 0.5f;
        Post(b, -hl, 0f, 0f, 1.25f, 0.06f);
        Post(b, hl, 0f, 0f, 1.25f, 0.06f);
        b.Beam(new Vector3(-hl, 1.2f, 0f), new Vector3(hl, 1.2f, 0f), 0.03f, 0.03f, Surface.Timber);
        var net = new Color(0.55f, 0.5f, 0.42f);
        for (int i = 0; i <= 6; i++)
        {
            float x = -hl + 0.08f + (i * (length - 0.16f) / 6f);
            b.Beam(new Vector3(x, 1.18f, 0f), new Vector3(x + 0.04f, 0.35f, 0.02f), 0.012f, 0.012f, Surface.Plain, net);
        }

        for (int j = 0; j < 5; j++)
        {
            float y = 0.4f + (j * 0.17f);
            b.Beam(new Vector3(-hl + 0.08f, y, 0.01f), new Vector3(hl - 0.08f, y - 0.03f, 0.01f), 0.012f, 0.012f, Surface.Plain, net);
        }
    }

    private static void WoodCutter(ModelBuilder b, int w, int h)
    {
        // An open shed on posts: a work floor with a chopping block, firewood stacked under the roof.
        float x0 = 0.4f, x1 = w - 1.5f, z0 = 0.45f, z1 = h - 0.55f;
        b.Box(new Vector3(x0 - 0.1f, 0f, z0 - 0.1f), new Vector3(x1 + 0.1f, 0.06f, z1 + 0.1f), Surface.Dirt);
        float eaveY = 1.55f, ridgeY = 2.35f, zm = (z0 + z1) * 0.5f;
        foreach (float x in (ReadOnlySpan<float>)[x0, (x0 + x1) * 0.5f, x1])
        {
            Post(b, x, z0, 0f, eaveY, 0.12f);
            Post(b, x, z1, 0f, eaveY, 0.12f);
            b.Beam(new Vector3(x, eaveY, z0), new Vector3(x, ridgeY - 0.08f, zm), 0.08f, 0.1f, Surface.Timber);
            b.Beam(new Vector3(x, eaveY, z1), new Vector3(x, ridgeY - 0.08f, zm), 0.08f, 0.1f, Surface.Timber);
            b.Beam(new Vector3(x, eaveY, z0), new Vector3(x, eaveY, z1), 0.08f, 0.1f, Surface.Timber);
        }

        b.Beam(new Vector3(x0, eaveY, z0), new Vector3(x1, eaveY, z0), 0.1f, 0.1f, Surface.Timber);
        b.Beam(new Vector3(x0, eaveY, z1), new Vector3(x1, eaveY, z1), 0.1f, 0.1f, Surface.Timber);
        _ = Roof(b, x0, z0, x1, z1, eaveY, ridgeY - eaveY, ridgeAlongX: true, Surface.Thatch, eave: 0.3f, gable: 0.25f, thickness: 0.2f, hip: HalfHip);
        b.Box(new Vector3(x0, 0.06f, z0 - 0.04f), new Vector3(x1, 1.1f, z0 + 0.03f), Surface.Planks, DarkStain); // back wall
        b.At(new Vector3(x0 + 0.15f, 0.06f, z0 + 0.15f), () => FirewoodStack(b, x1 - x0 - 0.3f, 0.4f, 0.95f, alongX: true));
        b.At(new Vector3(x0 + 0.1f, 0.06f, z0 + 0.7f), () => FirewoodStack(b, 0.4f, 0.9f, 0.7f));
        b.At(new Vector3((x0 + x1) * 0.5f + 0.3f, 0.06f, z1 - 0.55f), () => ChoppingBlock(b));

        // Logs waiting to be split, and a saw horse.
        b.At(new Vector3(w - 1.0f, 0f, 0.5f), () => LogPile(b, h - 1.0f, 3));
        b.At(new Vector3(x1 - 0.5f, 0f, z1 + 0.25f), () => Barrel(b));
    }

    private static void ForesterLodge(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 0.9f, z0 = 0.55f, z1 = h - 1.2f;
        Footing(b, x0, z0, x1, z1, 0.25f);
        Hall(b, x0, z0, x1, z1, 0.23f, 1.6f, 1.35f, ridgeAlongX: true, Surface.Logs, Surface.Shingles, eave: 0.3f, gable: 0.26f, frame: false, braces: false);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid, 0.23f, z1), () => Door(b, 0.62f, 1.2f));
        b.At(new Vector3(mid - 0.95f, 1.0f, z1), () => Window(b, 0.44f, 0.46f, shutters: true));
        b.At(new Vector3(mid + 0.95f, 1.0f, z1), () => Window(b, 0.44f, 0.46f, shutters: true));
        smoke.Add(Chimney(b, x0 - 0.28f, (z0 + z1) * 0.5f - 0.22f, 0.4f, 0.44f, 3.5f));

        // A full-width porch with a plank floor and rail.
        float pz = z1 + 0.75f;
        b.Box(new Vector3(x0, 0f, z1), new Vector3(x1, 0.2f, pz), Surface.Planks);
        b.Slab(new Vector3(x0 - 0.1f, 1.72f, z1), new Vector3(x1 + 0.1f, 1.72f, z1), new Vector3(x1 + 0.1f, 1.42f, pz + 0.12f), new Vector3(x0 - 0.1f, 1.42f, pz + 0.12f), 0.12f, Surface.Shingles);
        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.06f, mid - 0.45f, mid + 0.45f, x1 - 0.06f])
        {
            Post(b, x, pz - 0.06f, 0.2f, 1.42f, 0.09f);
        }

        b.Beam(new Vector3(x0 + 0.06f, 0.65f, pz - 0.06f), new Vector3(mid - 0.45f, 0.65f, pz - 0.06f), 0.05f, 0.06f, Surface.Timber);
        b.Beam(new Vector3(mid + 0.45f, 0.65f, pz - 0.06f), new Vector3(x1 - 0.06f, 0.65f, pz - 0.06f), 0.05f, 0.06f, Surface.Timber);

        // Saplings in tubs and tools by the wall.
        for (int i = 0; i < 3; i++)
        {
            b.At(new Vector3(w - 0.45f, 0f, 0.9f + (i * 0.75f)), () => SaplingTub(b));
        }

        b.At(new Vector3(x1 + 0.1f, 0f, z1 - 0.3f), () => LogPile(b, 0.9f, 2));
        b.At(new Vector3(x0 + 0.4f, 0.2f, z1 + 0.25f), () => Barrel(b));
    }

    private static void Blacksmith(ModelBuilder b, int w, int h, List<Vector3> smoke)
    {
        float x0 = 0.5f, x1 = w - 1.9f, z0 = 0.55f, z1 = h - 0.7f;
        Footing(b, x0, z0, x1, z1, 0.25f);
        Hall(b, x0, z0, x1, z1, 0.23f, 1.9f, 1.4f, ridgeAlongX: false, Surface.Rubble, _tiled, eave: 0.28f, gable: 0.28f, frame: false, braces: false);
        float mid = (x0 + x1) * 0.5f;
        b.At(new Vector3(mid, 0.23f, z1), () => Door(b, 0.66f, 1.25f));
        b.At(new Vector3(x0, 1.1f, (z0 + z1) * 0.5f), -90f, () => Window(b, 0.45f, 0.5f, shutters: true));
        b.At(new Vector3(mid, 2.4f, z1), () => Window(b, 0.34f, 0.36f, shutters: false));

        // The forge under a lean-to: a stone hearth with a tall chimney, anvil, quench barrel, coal.
        float fx0 = x1, fx1 = w - 0.25f;
        b.Slab(new Vector3(fx0, 2.0f, z0 + 0.2f), new Vector3(fx0, 2.0f, z1 - 0.1f), new Vector3(fx1 + 0.15f, 1.55f, z1 - 0.1f), new Vector3(fx1 + 0.15f, 1.55f, z0 + 0.2f), 0.1f, _tiled);
        Post(b, fx1, z0 + 0.3f, 0f, 1.55f, 0.12f);
        Post(b, fx1, z1 - 0.2f, 0f, 1.55f, 0.12f);
        b.Beam(new Vector3(fx1, 1.5f, z0 + 0.3f), new Vector3(fx1, 1.5f, z1 - 0.2f), 0.1f, 0.1f, Surface.Timber);
        b.Box(new Vector3(fx0, 0f, z0 + 0.2f), new Vector3(fx1 + 0.1f, 0.05f, z1 - 0.1f), Surface.Dirt, new Color(0.7f, 0.7f, 0.7f));
        b.Box(new Vector3(fx0 + 0.05f, 0f, z0 + 0.25f), new Vector3(fx0 + 0.95f, 0.7f, z0 + 1.05f), Surface.Rubble); // hearth
        b.Box(new Vector3(fx0 + 0.2f, 0.7f, z0 + 0.4f), new Vector3(fx0 + 0.8f, 0.76f, z0 + 0.9f), Surface.Plain, new Color(0.95f, 0.35f, 0.08f)); // embers
        smoke.Add(Chimney(b, fx0 + 0.25f, z0 + 0.05f, 0.5f, 0.5f, 3.9f, baseY: 0.7f));
        b.At(new Vector3(fx0 + 0.85f, 0f, z0 + 1.75f), () => Anvil(b));
        b.At(new Vector3(fx1 - 0.3f, 0f, z1 - 0.55f), () => Barrel(b));
        b.At(new Vector3(fx0 + 0.3f, 0f, z1 - 0.6f), () =>
        {
            b.Blob(new Vector3(0f, 0.12f, 0f), new Vector3(0.38f, 0.22f, 0.32f), 3, 6, Surface.Plain, new Color(0.12f, 0.12f, 0.13f), 5, 0.25f); // coal
        });
        b.At(new Vector3(fx1 - 0.15f, 0f, z0 + 0.9f), 90f, () => Bench(b, 0.9f));
    }

    private static void Cart(ModelBuilder b)
    {
        // 3 x 2 cells: a covered wagon with spoked wheels, a draw bar and its load.
        var wood = new Color(0.9f, 0.82f, 0.72f);
        float y = 0.5f;
        b.Box(new Vector3(0.55f, y, 0.55f), new Vector3(2.65f, y + 0.08f, 1.45f), Surface.Planks, wood, bottom: true);
        b.Box(new Vector3(0.55f, y, 0.52f), new Vector3(2.65f, y + 0.42f, 0.57f), Surface.Planks, wood, bottom: true);
        b.Box(new Vector3(0.55f, y, 1.43f), new Vector3(2.65f, y + 0.42f, 1.48f), Surface.Planks, wood, bottom: true);
        b.Box(new Vector3(0.52f, y, 0.55f), new Vector3(0.57f, y + 0.42f, 1.45f), Surface.Planks, wood, bottom: true);
        b.Box(new Vector3(2.63f, y, 0.55f), new Vector3(2.68f, y + 0.3f, 1.45f), Surface.Planks, wood, bottom: true);

        // Canvas tilt over hoops.
        const int Arcs = 7;
        for (int i = 0; i < Arcs; i++)
        {
            float a0 = Mathf.Pi * i / Arcs;
            float a1 = Mathf.Pi * (i + 1) / Arcs;
            Vector3 p0 = new(0f, y + 0.42f + (Mathf.Sin(a0) * 0.62f), 1.0f - (Mathf.Cos(a0) * 0.47f));
            Vector3 p1 = new(0f, y + 0.42f + (Mathf.Sin(a1) * 0.62f), 1.0f - (Mathf.Cos(a1) * 0.47f));
            Vector3 outward = new(0f, Mathf.Sin((a0 + a1) * 0.5f), -Mathf.Cos((a0 + a1) * 0.5f));
            b.Quad(p0 + new Vector3(0.6f, 0f, 0f), p0 + new Vector3(2.45f, 0f, 0f), p1 + new Vector3(2.45f, 0f, 0f), p1 + new Vector3(0.6f, 0f, 0f), outward, Surface.Canvas);
            b.Quad(p0 + new Vector3(0.6f, 0f, 0f), p0 + new Vector3(2.45f, 0f, 0f), p1 + new Vector3(2.45f, 0f, 0f), p1 + new Vector3(0.6f, 0f, 0f), -outward, Surface.Canvas, new Color(0.6f, 0.58f, 0.5f));
        }

        foreach (float x in (ReadOnlySpan<float>)[1.0f, 2.25f])
        {
            foreach (float z in (ReadOnlySpan<float>)[0.42f, 1.58f])
            {
                b.At(new Vector3(x, 0.36f, z), () => Wheel(b, 0.36f));
            }

            b.Cylinder(new Vector3(x, 0.36f, 0.42f), new Vector3(x, 0.36f, 1.58f), 0.04f, 0.04f, 5, Surface.Timber);
        }

        b.Beam(new Vector3(0.55f, y - 0.02f, 1.0f), new Vector3(-0.55f, 0.3f, 1.0f), 0.07f, 0.07f, Surface.Timber);
        b.Beam(new Vector3(-0.5f, 0.3f, 0.6f), new Vector3(-0.5f, 0.3f, 1.4f), 0.06f, 0.06f, Surface.Timber);
        b.At(new Vector3(2.9f, 0f, 0.5f), () => Crate(b, 0.45f));
        b.At(new Vector3(2.85f, 0f, 1.2f), 25f, () => Barrel(b));
        b.At(new Vector3(2.2f, 0f, 1.85f), 80f, () => Sack(b));
    }

    // --- Structure ------------------------------------------------------------------

    private static void Footing(ModelBuilder b, float x0, float z0, float x1, float z1, float height) =>
        b.Box(new Vector3(x0 - 0.07f, 0f, z0 - 0.07f), new Vector3(x1 + 0.07f, height, z1 + 0.07f), Surface.Rubble);

    private static void Post(ModelBuilder b, float x, float z, float y0, float y1, float size, Color? tint = null) =>
        b.Beam(new Vector3(x, y0, z), new Vector3(x, y1, z), size, size, Surface.Timber, tint);

    /// <summary>
    /// A walled hall with a gable roof: four walls, the two gable ends, a roof
    /// with eaves, and optionally a timber frame (corner posts and plates) and
    /// half-timbering over the walls (<paramref name="braces"/>), drawn once the
    /// openings are known (<see cref="HalfTimbering"/>). Thatch is half-hipped
    /// (task 29.4): the gable walls stop under the hips.
    /// </summary>
    private static void Hall(
        ModelBuilder b, float x0, float z0, float x1, float z1, float baseY, float wallTop, float rise, bool ridgeAlongX,
        Surface walls, Surface roof, float eave, float gable, bool frame, bool braces, Color? wallTint = null, Color? roofTint = null)
    {
        bool thatch = roof == Surface.Thatch;
        float gableTop = Roof(b, x0, z0, x1, z1, wallTop, rise, ridgeAlongX, roof, eave, gable, thatch ? 0.32f : 0.1f, roofTint, thatch ? HalfHip : 0f);

        b.Quad(new Vector3(x0, baseY, z0), new Vector3(x1, baseY, z0), new Vector3(x1, wallTop, z0), new Vector3(x0, wallTop, z0), Vector3.Forward, walls, wallTint);
        b.Quad(new Vector3(x0, baseY, z1), new Vector3(x1, baseY, z1), new Vector3(x1, wallTop, z1), new Vector3(x0, wallTop, z1), Vector3.Back, walls, wallTint);
        b.Quad(new Vector3(x0, baseY, z0), new Vector3(x0, baseY, z1), new Vector3(x0, wallTop, z1), new Vector3(x0, wallTop, z0), Vector3.Left, walls, wallTint);
        b.Quad(new Vector3(x1, baseY, z0), new Vector3(x1, baseY, z1), new Vector3(x1, wallTop, z1), new Vector3(x1, wallTop, z0), Vector3.Right, walls, wallTint);

        float ridgeY = wallTop + rise;
        Surface gableWall = walls == Surface.Logs ? Surface.Planks : walls;
        if (ridgeAlongX)
        {
            float zm = (z0 + z1) * 0.5f;
            GableEnd(new Vector3(x0, wallTop, z0), new Vector3(x0, wallTop, z1), new Vector3(x0, ridgeY, zm), Vector3.Left);
            GableEnd(new Vector3(x1, wallTop, z0), new Vector3(x1, wallTop, z1), new Vector3(x1, ridgeY, zm), Vector3.Right);
        }
        else
        {
            float xm = (x0 + x1) * 0.5f;
            GableEnd(new Vector3(x0, wallTop, z0), new Vector3(x1, wallTop, z0), new Vector3(xm, ridgeY, z0), Vector3.Forward);
            GableEnd(new Vector3(x0, wallTop, z1), new Vector3(x1, wallTop, z1), new Vector3(xm, ridgeY, z1), Vector3.Back);
        }

        // A gable wall up to the ridge, or cut level where a half-hip comes down over it.
        void GableEnd(Vector3 left, Vector3 right, Vector3 apex, Vector3 outward)
        {
            if (gableTop >= apex.Y)
            {
                b.Triangle(left, right, apex, outward, gableWall, wallTint);
            }
            else if (gableTop > wallTop)
            {
                float t = (gableTop - wallTop) / (apex.Y - wallTop);
                b.Quad(left, right, right.Lerp(apex, t), left.Lerp(apex, t), outward, gableWall, wallTint);
            }
        }

        if (frame)
        {
            const float P = 0.13f;
            Color? oak = braces ? DarkOak : null;
            foreach ((float x, float z) in (ReadOnlySpan<(float, float)>)[(x0, z0), (x1, z0), (x0, z1), (x1, z1)])
            {
                Post(b, x, z, baseY, wallTop, P, oak);
            }

            foreach (float y in (ReadOnlySpan<float>)[wallTop - 0.05f, baseY + 0.05f])
            {
                b.Beam(new Vector3(x0, y, z0), new Vector3(x1, y, z0), P, 0.1f, Surface.Timber, oak);
                b.Beam(new Vector3(x0, y, z1), new Vector3(x1, y, z1), P, 0.1f, Surface.Timber, oak);
                b.Beam(new Vector3(x0, y, z0), new Vector3(x0, y, z1), P, 0.1f, Surface.Timber, oak);
                b.Beam(new Vector3(x1, y, z0), new Vector3(x1, y, z1), P, 0.1f, Surface.Timber, oak);
            }
        }

        if (braces)
        {
            _timbering?.Add(new Timbering(b.Transform, x0, z0, x1, z1, baseY, wallTop, rise, ridgeAlongX, gableTop));
        }
    }

    /// <summary>
    /// Half-timbering (task 29.1): on every wall of the halls built with braces,
    /// studs about every 0.42, a middle rail, braces in the corner panels and
    /// studs up into the gables, in dark oak over the plaster. Drawn last, so no
    /// timber crosses a window or a door.
    /// </summary>
    private static void HalfTimbering(ModelBuilder b, List<Timbering> halls, List<Hole> holes)
    {
        Transform3D saved = b.Transform;
        var blocked = new List<(float S0, float S1, float Y0, float Y1)>();
        foreach (Timbering t in halls)
        {
            b.Transform = t.Transform;
            Transform3D toLocal = t.Transform.AffineInverse();
            foreach ((bool alongX, float at) in (ReadOnlySpan<(bool, float)>)[(true, t.Z0), (true, t.Z1), (false, t.X0), (false, t.X1)])
            {
                blocked.Clear();
                foreach (Hole hole in holes)
                {
                    Vector3 p = toLocal * hole.At;
                    if (MathF.Abs(alongX ? p.Z - at : p.X - at) < 0.3f)
                    {
                        float s = alongX ? p.X : p.Z;
                        blocked.Add((s - hole.HalfWidth - 0.05f, s + hole.HalfWidth + 0.05f, p.Y - hole.HalfHeight - 0.06f, p.Y + hole.HalfHeight + 0.08f));
                    }
                }

                WallTimbers(b, t, alongX, at, blocked);
            }
        }

        b.Transform = saved;
    }

    private static void WallTimbers(ModelBuilder b, Timbering t, bool alongX, float at, List<(float S0, float S1, float Y0, float Y1)> blocked)
    {
        const float Size = 0.08f;
        float s0 = alongX ? t.X0 : t.Z0, s1 = alongX ? t.X1 : t.Z1;
        bool gable = alongX != t.RidgeAlongX;
        float mid = (s0 + s1) * 0.5f, half = (s1 - s0) * 0.5f;
        float rail = t.BaseY + ((t.WallTop - t.BaseY) * 0.45f);
        int panels = Math.Max(2, (int)MathF.Round((s1 - s0) / 0.42f));
        float pw = (s1 - s0) / panels;

        Vector3 P(float s, float y) => alongX ? new Vector3(s, y, at) : new Vector3(at, y, s);

        bool Free(float a0, float a1, float y0, float y1)
        {
            foreach ((float S0, float S1, float Y0, float Y1) r in blocked)
            {
                if (r.S0 < a1 && r.S1 > a0 && r.Y0 < y1 && r.Y1 > y0)
                {
                    return false;
                }
            }

            return true;
        }

        // A straight member along the wall (upright at s, or level at y), broken where an opening is.
        void Pieces(bool upright, float fixedAt, float from, float to)
        {
            var cuts = new List<(float A, float B)>();
            foreach ((float S0, float S1, float Y0, float Y1) r in blocked)
            {
                if (upright ? fixedAt >= r.S0 && fixedAt <= r.S1 : fixedAt >= r.Y0 && fixedAt <= r.Y1)
                {
                    cuts.Add(upright ? (r.Y0, r.Y1) : (r.S0, r.S1));
                }
            }

            cuts.Sort((p, q) => p.A.CompareTo(q.A));
            float cursor = from;
            foreach ((float a, float c) in cuts)
            {
                if (a > cursor + 0.06f)
                {
                    Draw(cursor, Math.Min(a, to));
                }

                cursor = Math.Max(cursor, c);
                if (cursor >= to)
                {
                    return;
                }
            }

            if (to > cursor + 0.06f)
            {
                Draw(cursor, to);
            }

            void Draw(float p, float q) => b.Beam(
                upright ? P(fixedAt, p) : P(p, fixedAt), upright ? P(fixedAt, q) : P(q, fixedAt), Size, Size, Surface.Timber, DarkOak);
        }

        for (int i = 1; i < panels; i++)
        {
            float s = s0 + (pw * i);
            float top = gable ? Math.Min(t.WallTop + (t.Rise * (1f - (MathF.Abs(s - mid) / half))), t.GableTop) - 0.05f : t.WallTop;
            Pieces(upright: true, s, t.BaseY, top);
        }

        Pieces(upright: false, rail, s0, s1);
        if (gable && t.WallTop + (t.Rise * 0.42f) < t.GableTop - 0.1f)
        {
            float y = t.WallTop + (t.Rise * 0.42f);
            float reach = half * 0.58f;
            Pieces(upright: false, y, mid - reach, mid + reach);
        }

        // Braces in the end panels: up from the corner to the rail, and on up to the plate.
        foreach ((float corner, float inner) in (ReadOnlySpan<(float, float)>)[(s0, s0 + pw), (s1, s1 - pw)])
        {
            float lo = Math.Min(corner, inner), hi = Math.Max(corner, inner);
            if (Free(lo, hi, t.BaseY, rail))
            {
                b.Beam(P(corner, t.BaseY + 0.06f), P(inner, rail), 0.07f, 0.07f, Surface.Timber, DarkOak);
            }

            if (Free(lo, hi, rail, t.WallTop))
            {
                b.Beam(P(inner, rail), P(corner, t.WallTop - 0.06f), 0.07f, 0.07f, Surface.Timber, DarkOak);
            }
        }

        // A saltire in the middle panel of a long wall.
        if (panels >= 5)
        {
            int middle = panels / 2;
            float a0 = s0 + (pw * middle), a1 = a0 + pw;
            if (Free(a0, a1, t.BaseY, rail))
            {
                b.Beam(P(a0, t.BaseY + 0.06f), P(a1, rail), 0.07f, 0.07f, Surface.Timber, DarkOak);
                b.Beam(P(a1, t.BaseY + 0.06f), P(a0, rail), 0.07f, 0.07f, Surface.Timber, DarkOak);
            }
        }
    }

    /// <summary>
    /// The floor of a jettied upper storey (task 29.2): a beam along the front
    /// at <paramref name="y"/>, carried on joist ends that stick out of the wall
    /// below by <paramref name="jetty"/>, with a curved bracket at each end.
    /// </summary>
    private static void Jettying(ModelBuilder b, float x0, float x1, float z, float jetty, float y)
    {
        b.Beam(new Vector3(x0, y + 0.05f, z + jetty - 0.04f), new Vector3(x1, y + 0.05f, z + jetty - 0.04f), 0.12f, 0.14f, Surface.Timber, DarkOak);
        for (float x = x0 + 0.15f; x < x1 - 0.05f; x += 0.38f)
        {
            b.Box(new Vector3(x - 0.05f, y - 0.07f, z), new Vector3(x + 0.05f, y + 0.02f, z + jetty), Surface.Timber, DarkOak);
        }

        foreach (float x in (ReadOnlySpan<float>)[x0 + 0.06f, x1 - 0.06f])
        {
            b.Beam(new Vector3(x, y - 0.55f, z), new Vector3(x, y - 0.02f, z + jetty - 0.02f), 0.08f, 0.08f, Surface.Timber, DarkOak);
        }
    }

    /// <summary>Share of a thatched roof's height that is hipped back at each gable (task 29.4).</summary>
    private const float HalfHip = 0.42f;

    /// <summary>
    /// A gable roof of two thick slabs with eaves, barge boards at the gables and
    /// a ridge cap: half-round ridge tiles on clay tiles. Thatch (task 29.4) is
    /// thick, its eaves and verges rolled round, with a block-cut ridge whose
    /// lower edge is cut into points; when <paramref name="hip"/> is above 0 the
    /// top of each gable is hipped back for that share of the roof's height.
    /// Returns the height the gable walls stop at under a half-hip (infinity without one).
    /// </summary>
    private static float Roof(ModelBuilder b, float x0, float z0, float x1, float z1, float wallTop, float rise, bool ridgeAlongX, Surface surface, float eave, float gable, float thickness, Color? tint = null, float hip = 0f)
    {
        const float Lift = 0.04f;
        bool thatch = surface == Surface.Thatch;

        // The roof's own frame: s along the ridge, a across it (the eaves at a0 and a1, the ridge at am).
        float s0 = (ridgeAlongX ? x0 : z0) - gable, s1 = (ridgeAlongX ? x1 : z1) + gable;
        float wa0 = ridgeAlongX ? z0 : x0, wa1 = ridgeAlongX ? z1 : x1;
        float am = (wa0 + wa1) * 0.5f, a0 = wa0 - eave, a1 = wa1 + eave;
        float slope = rise / (am - wa0);
        float eaveY = wallTop - (eave * slope) + Lift + thickness;
        float ridgeY = wallTop + rise + Lift + thickness;
        Vector3 P(float s, float a, float y) => ridgeAlongX ? new Vector3(s, y, a) : new Vector3(a, y, s);

        // A half-hip starts at a knee on each verge and pulls the ridge in by as much.
        float q = 1f - hip;
        float ka0 = a0 + ((am - a0) * q), ka1 = a1 - ((a1 - am) * q), kneeY = eaveY + ((ridgeY - eaveY) * q);
        float pull = hip > 0f ? am - ka0 : 0f;
        float r0 = s0 + pull, r1 = s1 - pull;
        _ridges?.Add(new Ridge(b.Transform * P(r0, am, ridgeY), b.Transform * P(r1, am, ridgeY), am - a0, (b.Transform * new Vector3(0f, eaveY, 0f)).Y));

        if (hip > 0f)
        {
            b.Plate([P(s0, a0, eaveY), P(s1, a0, eaveY), P(s1, ka0, kneeY), P(r1, am, ridgeY), P(r0, am, ridgeY), P(s0, ka0, kneeY)], thickness, surface, tint);
            b.Plate([P(s0, a1, eaveY), P(s1, a1, eaveY), P(s1, ka1, kneeY), P(r1, am, ridgeY), P(r0, am, ridgeY), P(s0, ka1, kneeY)], thickness, surface, tint);
            b.Plate([P(s0, ka0, kneeY), P(s0, ka1, kneeY), P(r0, am, ridgeY)], thickness, surface, tint);
            b.Plate([P(s1, ka0, kneeY), P(s1, ka1, kneeY), P(r1, am, ridgeY)], thickness, surface, tint);
        }
        else
        {
            b.Slab(P(s0, a0, eaveY), P(s1, a0, eaveY), P(s1, am, ridgeY), P(s0, am, ridgeY), thickness, surface, tint);
            b.Slab(P(s0, a1, eaveY), P(s1, a1, eaveY), P(s1, am, ridgeY), P(s0, am, ridgeY), thickness, surface, tint);
        }

        // The ridge cap is of the roof's own material, a shade darker; the barge boards are old oak.
        Color? ridge = surface switch
        {
            Surface.Tiles or Surface.StoneSlates => (tint ?? b.RoofColour) * 0.8f,
            Surface.Thatch or Surface.Shingles => (tint ?? Colors.White) * 0.85f,
            _ => tint,
        };
        if (thatch)
        {
            ThatchEdges(b, P, s0, s1, r0, r1, a0, a1, am, ka0, ka1, eaveY, kneeY, ridgeY, thickness, hip > 0f, tint, ridge);
        }
        else
        {
            if (surface == Surface.Tiles)
            {
                b.Cylinder(P(s0 - 0.02f, am, ridgeY - 0.02f), P(s1 + 0.02f, am, ridgeY - 0.02f), 0.1f, 0.1f, 8, surface, ridge, caps: surface, capTint: ridge);
            }
            else
            {
                b.Beam(P(s0 - 0.02f, am, ridgeY + 0.02f), P(s1 + 0.02f, am, ridgeY + 0.02f), 0.2f, 0.1f, surface, ridge);
            }

            foreach (float s in (ReadOnlySpan<float>)[s0 + 0.03f, s1 - 0.03f])
            {
                b.Beam(P(s, a0, eaveY - thickness), P(s, am, ridgeY - thickness), 0.07f, 0.12f, Surface.Timber, DarkOak);
                b.Beam(P(s, a1, eaveY - thickness), P(s, am, ridgeY - thickness), 0.07f, 0.12f, Surface.Timber, DarkOak);
            }
        }

        if (hip <= 0f)
        {
            return float.PositiveInfinity;
        }

        // Where the underside of the hip crosses the gable wall, a gable's overhang in from the verge.
        float hipRise = ridgeY - kneeY;
        float over = kneeY + (hipRise * MathF.Min(1f, gable / pull));
        return over - (thickness * MathF.Sqrt((pull * pull) + (hipRise * hipRise)) / pull) - Lift;
    }

    /// <summary>
    /// The straw bent round a thatched roof's edges (task 29.4): rolls along the
    /// eaves, the verges and the hips, a raised band over the ridge with its
    /// lower edge cut into points, and a roll along the crest.
    /// </summary>
    private static void ThatchEdges(
        ModelBuilder b, Func<float, float, float, Vector3> P, float s0, float s1, float r0, float r1, float a0, float a1, float am,
        float ka0, float ka1, float eaveY, float kneeY, float ridgeY, float thickness, bool hipped, Color? tint, Color? ridge)
    {
        float roll = thickness * 0.62f;
        Vector3 origin = P(0f, 0f, 0f);
        Vector3 n0 = (P(0f, -(ridgeY - eaveY), am - a0) - origin).Normalized();
        Vector3 n1 = (P(0f, ridgeY - eaveY, a1 - am) - origin).Normalized();
        Vector3 half0 = n0 * (thickness * 0.5f), half1 = n1 * (thickness * 0.5f);

        void Roll(Vector3 from, Vector3 to, float radius, Color? colour = null) =>
            b.Cylinder(from, to, radius, radius, 8, Surface.Thatch, colour ?? tint, caps: Surface.Thatch, capTint: colour ?? tint);

        // Eaves, and the verges up to the knees (or the ridge).
        Roll(P(s0, a0, eaveY) - half0, P(s1, a0, eaveY) - half0, roll);
        Roll(P(s0, a1, eaveY) - half1, P(s1, a1, eaveY) - half1, roll);
        foreach (float s in (ReadOnlySpan<float>)[s0, s1])
        {
            Roll(P(s, a0, eaveY) - half0, (hipped ? P(s, ka0, kneeY) : P(s, am, ridgeY)) - half0, roll);
            Roll(P(s, a1, eaveY) - half1, (hipped ? P(s, ka1, kneeY) : P(s, am, ridgeY)) - half1, roll);
        }

        // The hips: rolled along their foot and up both their edges.
        if (hipped)
        {
            var sink = new Vector3(0f, thickness * 0.3f, 0f);
            foreach ((float s, float r) in (ReadOnlySpan<(float, float)>)[(s0, r0), (s1, r1)])
            {
                Roll(P(s, ka0, kneeY) - sink, P(s, ka1, kneeY) - sink, roll);
                Roll(P(s, ka0, kneeY) - sink, P(r, am, ridgeY) - sink, roll * 0.8f);
                Roll(P(s, ka1, kneeY) - sink, P(r, am, ridgeY) - sink, roll * 0.8f);
            }
        }

        // The block-cut ridge: a band of straw over the top on both sides, its lower edge cut into points.
        const float Band = 0.3f, Point = 0.17f, Raise = 0.06f;
        float span = r1 - r0;
        int points = Math.Max(2, (int)MathF.Round(span / 0.3f));
        float width = span / points;
        foreach ((float edge, Vector3 n) in (ReadOnlySpan<(float, Vector3)>)[(a0, n0), (a1, n1)])
        {
            Vector3 down = (P(0f, edge, eaveY) - P(0f, am, ridgeY)).Normalized();
            Vector3 top = n * Raise;
            Vector3 At(float s, float d) => P(s, am, ridgeY) + (down * d) + top;
            b.Plate([At(r0 - 0.05f, 0f), At(r1 + 0.05f, 0f), At(r1 + 0.05f, Band), At(r0 - 0.05f, Band)], Raise, Surface.Thatch, tint);
            for (int i = 0; i < points; i++)
            {
                float s = r0 + (width * i);
                b.Plate([At(s, Band), At(s + width, Band), At(s + (width * 0.5f), Band + Point)], Raise, Surface.Thatch, tint);
            }
        }

        Roll(P(r0 - 0.1f, am, ridgeY + 0.04f), P(r1 + 0.1f, am, ridgeY + 0.04f), 0.12f, ridge);
    }

    /// <summary>
    /// A rough stone stack, a little wider below, capped by a slab raised on two
    /// stones so the smoke comes out at the sides; returns the point smoke rises from.
    /// </summary>
    private static Vector3 Chimney(ModelBuilder b, float x, float z, float width, float depth, float top, float baseY = 0f)
    {
        var stone = new Color(0.94f, 0.9f, 0.84f);
        float waist = baseY + ((top - baseY) * 0.55f);
        b.Box(new Vector3(x - 0.04f, baseY, z - 0.04f), new Vector3(x + width + 0.04f, waist, z + depth + 0.04f), Surface.Rubble, stone);
        b.Box(new Vector3(x, waist, z), new Vector3(x + width, top, z + depth), Surface.Rubble, stone);
        b.Box(new Vector3(x + 0.08f, top - 0.01f, z + 0.08f), new Vector3(x + width - 0.08f, top + 0.005f, z + depth - 0.08f), Surface.Plain, Inside * 0.5f);
        b.Box(new Vector3(x + 0.01f, top, z + 0.03f), new Vector3(x + 0.09f, top + 0.12f, z + depth - 0.03f), Surface.Stone, Dressed * 0.9f, bottom: true);
        b.Box(new Vector3(x + width - 0.09f, top, z + 0.03f), new Vector3(x + width - 0.01f, top + 0.12f, z + depth - 0.03f), Surface.Stone, Dressed * 0.9f, bottom: true);
        b.Box(new Vector3(x - 0.05f, top + 0.12f, z - 0.05f), new Vector3(x + width + 0.05f, top + 0.19f, z + depth + 0.05f), Surface.Stone, Dressed * 0.86f, bottom: true);
        return new Vector3(x + (width * 0.5f), top + 0.2f, z + (depth * 0.5f));
    }

    // Openings are modelled on the plane z = 0 facing +Z, centred on x = 0.

    /// <summary>
    /// A door of upright oak boards with iron strap hinges and a ring, in a
    /// timber frame; in stone walls, round-headed under an arch of dressed stones
    /// (its top at <paramref name="height"/>).
    /// </summary>
    private static void Door(ModelBuilder b, float width, float height)
    {
        float hw = width * 0.5f;
        float spring = _masonry ? height - hw : height;
        BeginOpening(b, new Vector3(0f, height * 0.5f, 0.06f), hw + 0.12f, (height * 0.5f) + 0.12f);
        b.Box(new Vector3(-hw, 0f, 0f), new Vector3(hw, spring, 0.05f), Surface.Planks, Oak);
        if (_masonry)
        {
            HalfDisc(b, new Vector3(0f, spring, 0.05f), hw, Surface.Planks, Oak);
        }

        b.Tag = 0f;
        foreach (float y in (ReadOnlySpan<float>)[spring * 0.16f, spring * 0.8f])
        {
            b.Box(new Vector3(-hw + 0.03f, y, 0.05f), new Vector3(hw * 0.4f, y + 0.045f, 0.062f), Surface.Plain, Iron);
        }

        b.Box(new Vector3(hw - 0.15f, spring * 0.48f, 0.05f), new Vector3(hw - 0.09f, (spring * 0.48f) + 0.07f, 0.09f), Surface.Plain, Iron);
        if (_masonry)
        {
            Arch(b, hw, spring, 0.13f, 0f);
        }
        else
        {
            Frame(b, width, height, 0.1f);
        }
    }

    /// <summary>
    /// Marks the faces that follow as an opening (UV2.y = 1: fire shows through
    /// them, model shader) and records where it is and how big (the half-timbering
    /// keeps clear of it); the caller sets the tag back to 0.
    /// </summary>
    private static void BeginOpening(ModelBuilder b, Vector3 middle, float halfWidth, float halfHeight)
    {
        _openings?.Add(new Opening(b.Transform * middle, (b.Transform.Basis * Vector3.Back).Normalized()));
        _holes?.Add(new Hole(b.Transform * middle, halfWidth, halfHeight));
        b.Tag = 1f;
    }

    /// <summary>A timber surround for an opening whose bottom centre is the origin: two jambs and a lintel standing proud of them.</summary>
    private static void Frame(ModelBuilder b, float width, float height, float size)
    {
        float hw = (width * 0.5f) + (size * 0.5f);
        b.Beam(new Vector3(-hw, 0f, 0.03f), new Vector3(-hw, height + size, 0.03f), size, 0.1f, Surface.Timber, DarkOak);
        b.Beam(new Vector3(hw, 0f, 0.03f), new Vector3(hw, height + size, 0.03f), size, 0.1f, Surface.Timber, DarkOak);
        b.Beam(new Vector3(-hw - (size * 1.2f), height + (size * 0.6f), 0.045f), new Vector3(hw + (size * 1.2f), height + (size * 0.6f), 0.045f), 0.12f, size * 1.3f, Surface.Timber, DarkOak);
    }

    /// <summary>A round arch of dressed stones: jambs from <paramref name="foot"/> up to <paramref name="spring"/>, then a half circle round the opening.</summary>
    private static void Arch(ModelBuilder b, float inner, float spring, float size, float foot)
    {
        float r = inner + (size * 0.5f);
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Beam(new Vector3(side * r, foot, 0.035f), new Vector3(side * r, spring, 0.035f), size, 0.09f, Surface.Stone, Dressed);
        }

        const int Stones = 7;
        for (int i = 0; i < Stones; i++)
        {
            float a0 = Mathf.Pi * i / Stones, a1 = Mathf.Pi * (i + 1) / Stones;
            var p0 = new Vector3(Mathf.Cos(a0) * r, spring + (Mathf.Sin(a0) * r), 0.04f);
            var p1 = new Vector3(Mathf.Cos(a1) * r, spring + (Mathf.Sin(a1) * r), 0.04f);
            b.Beam(p0, p1, 0.1f, size, Surface.Stone, Dressed * (i % 2 == 0 ? 1f : 0.93f));
        }
    }

    /// <summary>A flat half disc facing +Z, round side up: the head of a round-headed opening.</summary>
    private static void HalfDisc(ModelBuilder b, Vector3 centre, float radius, Surface surface, Color tint)
    {
        const int Segments = 8;
        for (int i = 0; i < Segments; i++)
        {
            float a0 = Mathf.Pi * i / Segments, a1 = Mathf.Pi * (i + 1) / Segments;
            b.Triangle(
                centre, centre + new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f),
                centre + new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f), Vector3.Back, surface, tint);
        }
    }

    /// <summary>
    /// A small window whose centre is the origin (task 29.1): an unglazed
    /// opening, dark inside, in a frame of old oak with a mullion and a sill, and
    /// plank shutters hung open either side. In stone walls it has a round stone
    /// head and a stone sill; the chapel's are glazed with coloured glass.
    /// </summary>
    private static void Window(ModelBuilder b, float width, float height, bool shutters)
    {
        width *= 0.86f;
        height *= 0.9f;
        float hw = width * 0.5f, hh = height * 0.5f;
        const float S = 0.06f;
        float sw = width * 0.5f;
        BeginOpening(b, new Vector3(0f, _masonry ? hw * 0.5f : 0f, 0.06f), hw + S + (shutters ? sw : 0f), hh + S + (_masonry ? hw * 0.5f : 0f));
        if (_stained)
        {
            Leaded(b, hw, hh);
        }
        else
        {
            b.Box(new Vector3(-hw, -hh, 0f), new Vector3(hw, hh, 0.02f), Surface.Plain, Inside);
        }

        if (_masonry)
        {
            HalfDisc(b, new Vector3(0f, hh, _stained ? 0.025f : 0.02f), hw, Surface.Plain, _stained ? Stained[0] : Inside);
        }

        b.Tag = 0f;
        if (_masonry)
        {
            Arch(b, hw, hh, 0.1f, -hh);
            b.Box(new Vector3(-hw - 0.1f, -hh - 0.08f, 0f), new Vector3(hw + 0.1f, -hh, 0.09f), Surface.Stone, Dressed, bottom: true);
        }
        else
        {
            b.Beam(new Vector3(-hw - (S * 0.5f), -hh - S, 0.03f), new Vector3(-hw - (S * 0.5f), hh + S, 0.03f), S, 0.07f, Surface.Timber, DarkOak);
            b.Beam(new Vector3(hw + (S * 0.5f), -hh - S, 0.03f), new Vector3(hw + (S * 0.5f), hh + S, 0.03f), S, 0.07f, Surface.Timber, DarkOak);
            b.Beam(new Vector3(-hw - S - 0.05f, hh + (S * 0.6f), 0.04f), new Vector3(hw + S + 0.05f, hh + (S * 0.6f), 0.04f), 0.09f, S * 1.3f, Surface.Timber, DarkOak);
            b.Beam(new Vector3(-hw - S - 0.03f, -hh - (S * 0.5f), 0.05f), new Vector3(hw + S + 0.03f, -hh - (S * 0.5f), 0.05f), 0.11f, S, Surface.Timber, DarkOak);
            if (width > 0.3f)
            {
                b.Beam(new Vector3(0f, -hh, 0.025f), new Vector3(0f, hh, 0.025f), 0.04f, 0.04f, Surface.Timber, DarkOak);
            }
        }

        if (shutters)
        {
            foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                float inner = side * (hw + S), outer = side * (hw + S + sw);
                b.Box(new Vector3(Math.Min(inner, outer), -hh, 0.01f), new Vector3(Math.Max(inner, outer), hh, 0.045f), Surface.Planks, Oak, bottom: true);
                foreach (float y in (ReadOnlySpan<float>)[-hh * 0.6f, hh * 0.6f])
                {
                    b.Box(new Vector3(Math.Min(inner, outer) + 0.01f, y, 0.045f), new Vector3(Math.Max(inner, outer) - 0.01f, y + 0.035f, 0.055f), Surface.Plain, Iron);
                }
            }
        }
    }

    /// <summary>Coloured glass in lead: a grid of small panes over the dark lead.</summary>
    private static void Leaded(ModelBuilder b, float hw, float hh)
    {
        b.Box(new Vector3(-hw, -hh, 0f), new Vector3(hw, hh, 0.02f), Surface.Plain, Inside * 0.6f);
        int columns = Math.Max(2, (int)MathF.Round(hw * 2f / 0.13f));
        int rows = Math.Max(2, (int)MathF.Round(hh * 2f / 0.16f));
        float cw = hw * 2f / columns, ch = hh * 2f / rows;
        for (int i = 0; i < columns; i++)
        {
            for (int j = 0; j < rows; j++)
            {
                float x = -hw + (i * cw), y = -hh + (j * ch);
                b.Box(new Vector3(x + 0.012f, y + 0.012f, 0.02f), new Vector3(x + cw - 0.012f, y + ch - 0.012f, 0.025f), Surface.Plain, Stained[(i + (j * 3)) % Stained.Length]);
            }
        }
    }

    // --- Props (modelled at the origin, standing on y = 0) ----------------------------

    private static void Barrel(ModelBuilder b)
    {
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.25f, 0f), 0.17f, 0.21f, 9, Surface.Planks, new Color(0.9f, 0.8f, 0.7f));
        b.Cylinder(new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0.5f, 0f), 0.21f, 0.17f, 9, Surface.Planks, new Color(0.9f, 0.8f, 0.7f), caps: Surface.Planks, capTint: new Color(0.7f, 0.6f, 0.5f));
        b.Cylinder(new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0.14f, 0f), 0.195f, 0.205f, 9, Surface.Plain, Iron);
        b.Cylinder(new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0.4f, 0f), 0.205f, 0.195f, 9, Surface.Plain, Iron);
    }

    private static void Crate(ModelBuilder b, float size)
    {
        float s = size * 0.5f;
        b.Box(new Vector3(-s, 0f, -s), new Vector3(s, size, s), Surface.Planks, new Color(1f, 0.92f, 0.8f));
        const float E = 0.035f;
        foreach ((float x, float z) in (ReadOnlySpan<(float, float)>)[(-s, -s), (s, -s), (-s, s), (s, s)])
        {
            b.Beam(new Vector3(x, 0f, z), new Vector3(x, size, z), E * 2f, E * 2f, Surface.Timber);
        }

        b.Beam(new Vector3(-s, size, -s), new Vector3(s, size, -s), E * 2f, E * 2f, Surface.Timber);
        b.Beam(new Vector3(-s, size, s), new Vector3(s, size, s), E * 2f, E * 2f, Surface.Timber);
        b.Beam(new Vector3(-s, size, -s), new Vector3(-s, size, s), E * 2f, E * 2f, Surface.Timber);
        b.Beam(new Vector3(s, size, -s), new Vector3(s, size, s), E * 2f, E * 2f, Surface.Timber);
    }

    private static void Sack(ModelBuilder b)
    {
        b.Blob(new Vector3(0f, 0.2f, 0f), new Vector3(0.2f, 0.22f, 0.16f), 4, 7, Surface.Canvas, new Color(0.85f, 0.75f, 0.58f), 3, 0.08f);
        b.Blob(new Vector3(0f, 0.43f, 0f), new Vector3(0.07f, 0.06f, 0.07f), 2, 5, Surface.Canvas, new Color(0.75f, 0.65f, 0.5f));
    }

    private static void HayBale(ModelBuilder b)
    {
        b.Cylinder(new Vector3(0f, 0.3f, -0.3f), new Vector3(0f, 0.3f, 0.3f), 0.3f, 0.3f, 10, Surface.Thatch, Hay, caps: Surface.Thatch, capTint: Hay);
    }

    private static void Bench(ModelBuilder b, float length)
    {
        float hl = length * 0.5f;
        b.Box(new Vector3(-hl, 0.26f, -0.11f), new Vector3(hl, 0.31f, 0.11f), Surface.Planks, bottom: true);
        b.Box(new Vector3(-hl + 0.06f, 0f, -0.09f), new Vector3(-hl + 0.12f, 0.26f, 0.09f), Surface.Timber);
        b.Box(new Vector3(hl - 0.12f, 0f, -0.09f), new Vector3(hl - 0.06f, 0.26f, 0.09f), Surface.Timber);
    }

    /// <summary>A board on two trestles, each a pair of splayed legs under a cross piece.</summary>
    private static void Table(ModelBuilder b, float width, float length, float height)
    {
        float hw = width * 0.5f, hl = length * 0.5f;
        b.Box(new Vector3(-hw, height - 0.05f, -hl), new Vector3(hw, height, hl), Surface.Planks, bottom: true);
        foreach (float x in (ReadOnlySpan<float>)[-hw + 0.12f, hw - 0.12f])
        {
            b.Beam(new Vector3(x, height - 0.08f, -hl + 0.04f), new Vector3(x, height - 0.08f, hl - 0.04f), 0.06f, 0.06f, Surface.Timber);
            foreach (float z in (ReadOnlySpan<float>)[-hl * 0.55f, hl * 0.55f])
            {
                b.Beam(new Vector3(x - 0.06f, 0f, z), new Vector3(x, height - 0.1f, z * 0.7f), 0.05f, 0.05f, Surface.Timber);
                b.Beam(new Vector3(x + 0.06f, 0f, z), new Vector3(x, height - 0.1f, z * 0.7f), 0.05f, 0.05f, Surface.Timber);
            }
        }
    }

    /// <summary>A wicker basket heaped with something of the given colour.</summary>
    private static void Basket(ModelBuilder b, Color contents)
    {
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.16f, 0f), 0.11f, 0.15f, 8, Surface.Thatch, new Color(0.8f, 0.7f, 0.55f));
        b.Blob(new Vector3(0f, 0.16f, 0f), new Vector3(0.14f, 0.07f, 0.14f), 3, 7, Surface.Plain, contents, 9, 0.15f);
    }

    /// <summary>Two posts and a rail with things hanging from it (bunches of herbs, or game).</summary>
    private static void DryingRack(ModelBuilder b, float length, bool herbs)
    {
        float hl = length * 0.5f;
        Post(b, -hl, 0f, 0f, 1.0f, 0.07f);
        Post(b, hl, 0f, 0f, 1.0f, 0.07f);
        b.Beam(new Vector3(-hl - 0.08f, 0.97f, 0f), new Vector3(hl + 0.08f, 0.97f, 0f), 0.05f, 0.05f, Surface.Timber);
        int count = (int)(length / 0.28f);
        for (int i = 0; i < count; i++)
        {
            float x = -hl + 0.2f + (i * ((length - 0.4f) / Math.Max(1, count - 1)));
            if (herbs)
            {
                var green = new Color(0.35f + ((i % 3) * 0.08f), 0.45f, 0.2f);
                b.Cylinder(new Vector3(x, 0.95f, 0f), new Vector3(x, 0.6f, 0f), 0.02f, 0.08f, 5, Surface.Plain, green, caps: Surface.Plain);
            }
            else
            {
                var meat = new Color(0.5f, 0.2f + ((i % 2) * 0.06f), 0.16f);
                b.Blob(new Vector3(x, 0.72f, 0f), new Vector3(0.07f, 0.2f, 0.05f), 3, 5, Surface.Plain, meat, (uint)i + 2, 0.12f);
            }
        }
    }

    /// <summary>A hide laced into a square frame of poles, leaning back a little.</summary>
    private static void HideFrame(ModelBuilder b)
    {
        b.At(new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(-12f)), Vector3.Zero), () =>
        {
            b.Beam(new Vector3(-0.45f, 0f, 0f), new Vector3(-0.45f, 1.15f, 0f), 0.05f, 0.05f, Surface.Timber);
            b.Beam(new Vector3(0.45f, 0f, 0f), new Vector3(0.45f, 1.15f, 0f), 0.05f, 0.05f, Surface.Timber);
            b.Beam(new Vector3(-0.5f, 1.1f, 0f), new Vector3(0.5f, 1.1f, 0f), 0.05f, 0.05f, Surface.Timber);
            b.Beam(new Vector3(-0.5f, 0.2f, 0f), new Vector3(0.5f, 0.2f, 0f), 0.05f, 0.05f, Surface.Timber);
            var hide = new Color(0.62f, 0.46f, 0.3f);
            Vector3[] p = [new(-0.36f, 0.3f, 0.01f), new(-0.3f, 1.0f, 0.01f), new(0.3f, 1.02f, 0.01f), new(0.37f, 0.28f, 0.01f), new(0f, 0.36f, 0.01f)];
            b.Quad(p[0], p[1], p[2], p[3], Vector3.Back, Surface.Canvas, hide);
            b.Quad(p[0], p[1], p[2], p[3], Vector3.Forward, Surface.Canvas, hide * 0.8f);
        });
    }

    private static void Antlers(ModelBuilder b)
    {
        var bone = new Color(0.85f, 0.8f, 0.68f);
        foreach (float s in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Beam(new Vector3(0.03f * s, 0f, 0f), new Vector3(0.2f * s, 0.2f, 0.05f), 0.03f, 0.03f, Surface.Plain, bone);
            b.Beam(new Vector3(0.2f * s, 0.2f, 0.05f), new Vector3(0.26f * s, 0.38f, 0.02f), 0.025f, 0.025f, Surface.Plain, bone);
            b.Beam(new Vector3(0.12f * s, 0.12f, 0.03f), new Vector3(0.1f * s, 0.3f, 0.08f), 0.02f, 0.02f, Surface.Plain, bone);
        }
    }

    private static void ChoppingBlock(ModelBuilder b)
    {
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.3f, 0f), 0.22f, 0.2f, 9, Surface.Bark, caps: Surface.Plain, capTint: CutWood);
        b.Beam(new Vector3(0.05f, 0.3f, 0f), new Vector3(0.3f, 0.62f, 0.05f), 0.03f, 0.03f, Surface.Timber); // axe haft
        b.Box(new Vector3(0f, 0.3f, -0.02f), new Vector3(0.12f, 0.42f, 0.02f), Surface.Plain, Iron, bottom: true);
        b.At(new Vector3(0.4f, 0f, 0.25f), 30f, () => b.Cylinder(new Vector3(0f, 0.05f, -0.15f), new Vector3(0f, 0.05f, 0.15f), 0.05f, 0.05f, 5, Surface.Bark, caps: Surface.Plain, capTint: CutWood));
        b.At(new Vector3(-0.35f, 0f, 0.3f), -50f, () => b.Cylinder(new Vector3(0f, 0.05f, -0.15f), new Vector3(0f, 0.05f, 0.15f), 0.05f, 0.05f, 5, Surface.Bark, caps: Surface.Plain, capTint: CutWood));
    }

    private static void Anvil(ModelBuilder b)
    {
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.3f, 0f), 0.2f, 0.18f, 8, Surface.Bark, caps: Surface.Plain, capTint: CutWood);
        b.Box(new Vector3(-0.1f, 0.3f, -0.07f), new Vector3(0.1f, 0.38f, 0.07f), Surface.Plain, Iron);
        b.Box(new Vector3(-0.2f, 0.38f, -0.08f), new Vector3(0.22f, 0.48f, 0.08f), Surface.Plain, Iron, bottom: true);
    }

    /// <summary>Split firewood stacked between end posts, cut ends showing. Fills (0..width, 0..length).</summary>
    private static void FirewoodStack(ModelBuilder b, float width, float length, float height, bool alongX = false)
    {
        if (alongX)
        {
            // Pieces lie along z; the stack runs along x.
            (width, length) = (length, width);
            b.At(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(90f)), new Vector3(0f, 0f, width)), () => FirewoodStack(b, width, length, height));
            return;
        }

        const float R = 0.065f;
        int rows = Math.Max(1, (int)(height / (R * 1.8f)));
        int columns = Math.Max(1, (int)(length / (R * 2f)));
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                float z = R + (column * (length - (2f * R)) / Math.Max(1, columns - 1)) + (row % 2 == 0 ? 0f : R * 0.5f);
                float y = R + (row * R * 1.8f);
                float tone = 0.8f + (((row * 7) + (column * 13)) % 5 * 0.05f);
                b.Cylinder(new Vector3(0.02f, y, z), new Vector3(width, y, z), R, R, 5, Surface.Bark, caps: Surface.Plain, capTint: CutWood * tone);
            }
        }

        Post(b, width * 0.5f, -0.02f, 0f, height + 0.1f, 0.06f);
        Post(b, width * 0.5f, length + 0.02f, 0f, height + 0.1f, 0.06f);
    }

    /// <summary>A pyramid of whole logs lying along z from the origin.</summary>
    private static void LogPile(ModelBuilder b, float length, int baseCount)
    {
        const float R = 0.14f;
        for (int row = 0; row < baseCount; row++)
        {
            for (int i = 0; i < baseCount - row; i++)
            {
                float x = (i * R * 2f) + (row * R) + R;
                float y = R + (row * R * 1.72f);
                float shift = ((row + i) % 3) * 0.06f;
                b.Cylinder(new Vector3(x, y, shift), new Vector3(x, y, length + shift), R, R * 0.92f, 7, Surface.Bark, caps: Surface.Plain, capTint: CutWood);
            }
        }
    }

    private static void SaplingTub(ModelBuilder b)
    {
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.2f, 0f), 0.14f, 0.17f, 7, Surface.Planks, caps: Surface.Dirt);
        b.Cylinder(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.6f, 0f), 0.02f, 0.012f, 4, Surface.Bark);
        b.Blob(new Vector3(0f, 0.68f, 0f), new Vector3(0.16f, 0.2f, 0.16f), 3, 6, Surface.Plain, new Color(0.22f, 0.42f, 0.2f), 4, 0.2f);
    }

    /// <summary>A spoked wheel in the XY plane, centred on the origin.</summary>
    private static void Wheel(ModelBuilder b, float radius)
    {
        const int Segments = 10;
        for (int i = 0; i < Segments; i++)
        {
            float a0 = Mathf.Tau * i / Segments;
            float a1 = Mathf.Tau * (i + 1) / Segments;
            var p0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
            var p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
            b.Beam(p0, p1, 0.07f, 0.06f, Surface.Timber);
            if (i % 2 == 0)
            {
                b.Beam(Vector3.Zero, p0, 0.035f, 0.035f, Surface.Timber);
            }
        }

        b.Cylinder(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f), 0.07f, 0.07f, 6, Surface.Timber, caps: Surface.Timber);
    }
}
