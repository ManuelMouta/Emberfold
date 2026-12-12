using Emberfold.Sim;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// A ring on the ground around the selected person, and a fainter one around the
/// person under the cursor (task 22.2). They follow the drawn position each frame.
/// </summary>
public partial class SelectionRings : Node3D
{
    private const float AboveGround = 0.07f;

    private Simulation _simulation = null!;
    private Interaction _interaction = null!;
    private VillagerView _villagers = null!;
    private MeshInstance3D _selected = null!;
    private MeshInstance3D _hovered = null!;

    public void Setup(Simulation simulation, Interaction interaction, VillagerView villagers)
    {
        _simulation = simulation;
        _interaction = interaction;
        _villagers = villagers;
        _selected = Ring(new Color(1f, 0.8f, 0.25f, 0.95f), 0.10f);
        _hovered = Ring(new Color(1f, 1f, 0.85f, 0.6f), 0.06f);
    }

    public override void _Process(double delta)
    {
        int selected = _interaction.HasVillagerSelected ? _interaction.SelectedVillager.Slot : -1;
        int hovered = _interaction.Hovered.As(MapObjectKind.Villager);
        Place(_selected, selected);
        Place(_hovered, hovered == selected ? -1 : hovered);
    }

    private void Place(MeshInstance3D ring, int villager)
    {
        bool shown = villager >= 0 && _simulation.Villagers.Store.Slots.IsAlive(villager);
        ring.Visible = shown;
        if (shown)
        {
            ring.Position = _villagers.PositionOf(villager) + new Vector3(0f, AboveGround, 0f);
        }
    }

    private MeshInstance3D Ring(Color colour, float width)
    {
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.42f, OuterRadius = 0.42f + width, Rings = 40, RingSegments = 6 },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = colour,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
        };
        AddChild(ring);
        return ring;
    }
}
