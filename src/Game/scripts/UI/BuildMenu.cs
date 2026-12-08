using System.Text;
using Banished2.Sim;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The toolbar at the bottom of the screen: gather tools and one button per
/// building category; a category opens a row with its buildings. Pointing at a
/// building (or placing it) shows a card above the row with what it costs, what the
/// village has of each material, and what it still needs before it can be built
/// (task 21.4). Buildings not yet available are greyed out.
/// </summary>
public sealed class BuildMenu
{
    private static readonly BuildingCategory[] Categories =
    [
        BuildingCategory.Housing,
        BuildingCategory.Storage,
        BuildingCategory.Food,
        BuildingCategory.Production,
        BuildingCategory.Infrastructure,
        BuildingCategory.Services,
    ];

    private readonly Simulation _simulation;
    private readonly Interaction _interaction;
    private readonly Button _gather;
    private readonly Button _cancel;
    private readonly Dictionary<BuildingCategory, Button> _categoryButtons = [];
    private readonly Dictionary<string, Button> _buildingButtons = [];
    private readonly HBoxContainer _buildingRow;
    private readonly PanelContainer _card;
    private readonly Label _cardTitle;
    private readonly RichTextLabel _cardText;
    private BuildingCategory? _open;
    private BuildingDef? _pointed;
    private string _cardShown = string.Empty;

    public BuildMenu(Simulation simulation, Interaction interaction)
    {
        _simulation = simulation;
        _interaction = interaction;

        _gather = Toggle(Texts.GatherButton, () => _interaction.SetTool(Tool.Gather));
        _cancel = Toggle(Texts.CancelGatherButton, () => _interaction.SetTool(Tool.CancelGather));
        HBoxContainer main = Ui.HBox(8, _gather, _cancel, new VSeparator());
        foreach (BuildingCategory category in Categories)
        {
            Button button = Toggle(Texts.Category(category), () => OpenCategory(category));
            _categoryButtons[category] = button;
            main.AddChild(button);
        }

        _buildingRow = Ui.HBox(6);
        PanelContainer buildingPanel = Ui.Panel(_buildingRow);
        buildingPanel.Visible = false;

        _cardTitle = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        _cardText = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(300, 0),
        };
        _cardText.AddThemeFontSizeOverride(NormalFontSize, GameTheme.SmallFontSize);
        _card = Ui.PassivePanel(Ui.VBox(4, _cardTitle, _cardText));
        _card.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _card.Visible = false;

        Root = Ui.VBox(6, _card, buildingPanel, Ui.Panel(main));
        Root.MouseFilter = Control.MouseFilterEnum.Ignore;
        Root.Alignment = BoxContainer.AlignmentMode.End;
    }

    public VBoxContainer Root { get; }

    private static readonly StringName NormalFontSize = "normal_font_size";

    /// <summary>Text shown above the toolbar for the active tool (the card shows the building's name and cost).</summary>
    public string Hint
    {
        get
        {
            return _interaction.ActiveTool switch
            {
                Tool.Gather => Texts.GatherHint,
                Tool.CancelGather => Texts.CancelGatherHint,
                Tool.Place when _interaction.PlaceDef is { } def => PlaceHint(def),
                _ => string.Empty,
            };
        }
    }

    /// <summary>The card shows this building (for the interface tour).</summary>
    public BuildingDef? CardShows => _card.Visible ? _pointed ?? _interaction.PlaceDef : null;

    public void Refresh()
    {
        _gather.SetPressedNoSignal(_interaction.ActiveTool == Tool.Gather);
        _cancel.SetPressedNoSignal(_interaction.ActiveTool == Tool.CancelGather);
        foreach ((BuildingCategory category, Button button) in _categoryButtons)
        {
            button.SetPressedNoSignal(_open == category);
        }

        foreach ((string id, Button button) in _buildingButtons)
        {
            button.SetPressedNoSignal(_interaction.ActiveTool == Tool.Place && _interaction.PlaceDef?.Id == id);
            button.Disabled = !_simulation.Unlocks.IsOpen(_simulation.Data.Building(id).Index);
        }

        RefreshCard();
    }

    /// <summary>The card of the building pointed at, or else of the one being placed.</summary>
    private void RefreshCard()
    {
        BuildingDef? def = _pointed ?? (_interaction.ActiveTool == Tool.Place ? _interaction.PlaceDef : null);
        _card.Visible = def is not null;
        if (def is null)
        {
            return;
        }

        string text = CardText(def);
        if (text == _cardShown && _cardTitle.Text == Lang.Name(def))
        {
            return;
        }

        _cardShown = text;
        _cardTitle.Text = Lang.Name(def);
        _cardText.Text = text;
        _card.ResetSize();
    }

    private static string Coloured(string text, Color colour) => $"[color=#{colour.ToHtml(false)}]{text}[/color]";

    /// <summary>
    /// Each material with what the stores hold (red when short), the work, the workers,
    /// and the rule to unlock it: ticked when met, open circle when not.
    /// </summary>
    private string CardText(BuildingDef def)
    {
        var text = new StringBuilder();
        bool perCell = def.CostPerCell.Labor > 0 || def.CostPerCell.Items.Count > 0;
        ResourceAmount[] items = perCell ? def.ResolvedCostPerCell : def.ResolvedCost;
        text.Append(Coloured(perCell ? Texts.CardMaterialsPerCell : Texts.CardMaterials, GameTheme.TextDim)).Append('\n');
        if (items.Length == 0)
        {
            text.Append("  ").Append(Texts.CardNoMaterials).Append('\n');
        }

        foreach (ResourceAmount item in items)
        {
            int asked = _simulation.Buildings.Material(item.Amount); // task 21.8: less with the skill tree
            int stored = _simulation.Buildings.TotalStock(item.ResourceIndex);
            string have = Texts.CardInStore(stored);
            text.Append("  ").Append(asked).Append(' ').Append(Lang.Name(_simulation.Data.Resources[item.ResourceIndex]).ToLowerInvariant())
                .Append("  ").Append(Coloured(have, stored >= asked ? GameTheme.TextDim : GameTheme.Danger)).Append('\n');
        }

        int labor = perCell ? def.CostPerCell.Labor : def.Cost.Labor;
        text.Append(Coloured(Texts.CardLabor(labor, perCell), GameTheme.TextDim)).Append('\n');
        if (def.Workers > 0)
        {
            text.Append(Coloured(Texts.CardWorkers(def.Workers), GameTheme.TextDim)).Append('\n');
        }

        if (def.Unlock is not { } unlock)
        {
            return text.ToString().TrimEnd();
        }

        bool open = _simulation.Unlocks.IsOpen(def.Index);
        text.Append(Coloured(open ? Texts.CardUnlocked : Texts.CardNeeds, open ? GameTheme.Good : GameTheme.Accent));
        int needed = _simulation.Unlocks.PeopleFor(def);
        if (!open && needed > 0)
        {
            int people = _simulation.Villagers.Store.Slots.Count;
            text.Append('\n').Append(Requirement(people >= needed, Texts.CardPeople(needed, people)));
        }

        for (int i = 0; !open && i < unlock.BuiltIndices.Length; i++)
        {
            int building = unlock.BuiltIndices[i];
            text.Append('\n').Append(Requirement(_simulation.Unlocks.HasFinished(building), Texts.CardBuilt(Lang.Name(_simulation.Data.Buildings[building]))));
        }

        return text.ToString();
    }

    private static string Requirement(bool met, string what) =>
        "  " + Coloured(met ? "✓" : "○", met ? GameTheme.Good : GameTheme.Danger) + " " + what;

    private void Point(BuildingDef? def)
    {
        _pointed = def;
        RefreshCard();
    }

    private void OpenCategory(BuildingCategory category)
    {
        _open = _open == category ? null : category;
        foreach (Node child in _buildingRow.GetChildren())
        {
            child.QueueFree();
        }

        _buildingButtons.Clear();
        _pointed = null;
        RefreshCard();
        ((Control)_buildingRow.GetParent()).Visible = _open is not null;
        if (_open is null)
        {
            return;
        }

        foreach (BuildingDef def in _simulation.Data.Buildings)
        {
            if (def.Category != category || !def.Buildable)
            {
                continue;
            }

            string label = def.Inactive ? $"{Lang.Name(def)} ·" : Lang.Name(def);
            Button button = Toggle(label, () => _interaction.SetPlacement(def.Id));
            button.Disabled = !_simulation.Unlocks.IsOpen(def.Index);
            button.MouseEntered += () => Point(def);
            button.MouseExited += () => Point(null);
            _buildingButtons[def.Id] = button;
            _buildingRow.AddChild(button);
        }
    }

    private string PlaceHint(BuildingDef def)
    {
        string how = def.Shape != PlacementShape.Area
            ? Texts.PlaceStraight
            : def.Resizable ? Texts.PlaceArea : Texts.PlaceClick;
        string status = _interaction.PlacementState == Sim.Buildings.PlacementResult.Ok
            ? how
            : Texts.Placement(_interaction.PlacementState);
        return def.Inactive ? status + " " + Texts.LaterPhase : status;
    }

    private static Button Toggle(string text, Action onPressed)
    {
        Button button = Ui.Button(text, onPressed);

        // The toolbar has the most buttons on screen: a little smaller than the rest, so it leaves room at the sides.
        button.AddThemeFontSizeOverride("font_size", GameTheme.FontSize - 1);
        button.ToggleMode = true;
        button.FocusMode = Control.FocusModeEnum.None;
        return button;
    }
}
