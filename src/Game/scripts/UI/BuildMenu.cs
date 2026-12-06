using System.Text;
using Banished2.Sim;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The toolbar at the bottom of the screen: gather tools and one button per
/// building category; a category opens a row with its buildings. Buildings
/// whose function arrives in a later phase are shown marked.
/// </summary>
public sealed class BuildMenu
{
    private static readonly (BuildingCategory Category, string Name)[] Categories =
    [
        (BuildingCategory.Housing, "Habitação"),
        (BuildingCategory.Storage, "Armazéns"),
        (BuildingCategory.Food, "Comida"),
        (BuildingCategory.Production, "Produção"),
        (BuildingCategory.Infrastructure, "Estradas"),
        (BuildingCategory.Services, "Serviços"),
    ];

    private readonly Simulation _simulation;
    private readonly Interaction _interaction;
    private readonly Button _gather;
    private readonly Button _cancel;
    private readonly Dictionary<BuildingCategory, Button> _categoryButtons = [];
    private readonly Dictionary<string, Button> _buildingButtons = [];
    private readonly HBoxContainer _buildingRow;
    private BuildingCategory? _open;

    public BuildMenu(Simulation simulation, Interaction interaction)
    {
        _simulation = simulation;
        _interaction = interaction;

        _gather = Toggle("Recolher (R)", () => _interaction.SetTool(Tool.Gather));
        _cancel = Toggle("Cancelar recolha (X)", () => _interaction.SetTool(Tool.CancelGather));
        HBoxContainer main = Ui.HBox(8, _gather, _cancel, new VSeparator());
        foreach ((BuildingCategory category, string name) in Categories)
        {
            Button button = Toggle(name, () => OpenCategory(category));
            _categoryButtons[category] = button;
            main.AddChild(button);
        }

        _buildingRow = Ui.HBox(8);
        PanelContainer buildingPanel = Ui.Panel(_buildingRow);
        buildingPanel.Visible = false;

        Root = Ui.VBox(6, buildingPanel, Ui.Panel(main));
        Root.MouseFilter = Control.MouseFilterEnum.Ignore;
        Root.Alignment = BoxContainer.AlignmentMode.End;
    }

    public VBoxContainer Root { get; }

    /// <summary>Text shown above the toolbar for the active tool.</summary>
    public string Hint
    {
        get
        {
            return _interaction.ActiveTool switch
            {
                Tool.Gather => "Arraste para marcar árvores, pedra e ferro para recolha. Esc termina.",
                Tool.CancelGather => "Arraste para desmarcar. Esc termina.",
                Tool.Place when _interaction.PlaceDef is { } def => PlaceHint(def),
                _ => string.Empty,
            };
        }
    }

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
        }
    }

    private void OpenCategory(BuildingCategory category)
    {
        _open = _open == category ? null : category;
        foreach (Node child in _buildingRow.GetChildren())
        {
            child.QueueFree();
        }

        _buildingButtons.Clear();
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

            string label = def.Inactive ? $"{def.Name} ·" : def.Name;
            Button button = Toggle(label, () => _interaction.SetPlacement(def.Id));
            button.TooltipText = CostText(def) + (def.Inactive ? "\nFunção na próxima fase do desenvolvimento." : string.Empty);
            _buildingButtons[def.Id] = button;
            _buildingRow.AddChild(button);
        }
    }

    private string PlaceHint(BuildingDef def)
    {
        string how = def.Shape != PlacementShape.Area
            ? "Arraste em linha reta."
            : def.Resizable ? "Clique (4×4) ou arraste para escolher o tamanho." : "Clique para colocar · T roda.";
        string status = _interaction.PlacementState == Sim.Buildings.PlacementResult.Ok
            ? how
            : Interaction.PlacementText(_interaction.PlacementState);
        string inactive = def.Inactive ? " · função na próxima fase" : string.Empty;
        return $"{def.Name} — {CostText(def)}{inactive}\n{status} Esc termina.";
    }

    private string CostText(BuildingDef def)
    {
        var text = new StringBuilder();
        bool perCell = def.CostPerCell.Labor > 0 || def.CostPerCell.Items.Count > 0;
        foreach (ResourceAmount item in perCell ? def.ResolvedCostPerCell : def.ResolvedCost)
        {
            text.Append($"{item.Amount} {_simulation.Data.Resources[item.ResourceIndex].Name.ToLowerInvariant()}, ");
        }

        int labor = perCell ? def.CostPerCell.Labor : def.Cost.Labor;
        text.Append(labor > 0 ? $"trabalho {labor}" : "sem trabalho de construção");
        if (perCell)
        {
            text.Append(" por célula");
        }

        return text.ToString();
    }

    private static Button Toggle(string text, Action onPressed)
    {
        Button button = Ui.Button(text, onPressed);
        button.ToggleMode = true;
        button.FocusMode = Control.FocusModeEnum.None;
        return button;
    }
}
