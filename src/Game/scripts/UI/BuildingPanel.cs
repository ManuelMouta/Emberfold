using System.Text;
using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// Panel of the selected building: construction progress and missing
/// materials, or the contents of a storage building; buttons to pause and
/// resume a site and to demolish (with a second click to confirm).
/// </summary>
public sealed class BuildingPanel
{
    private readonly Simulation _simulation;
    private readonly Label _text;
    private readonly Button _pause;
    private readonly Button _demolish;
    private readonly HBoxContainer _workersRow;
    private readonly Label _workers;
    private readonly Button _fallow;
    private EntityId _shown = EntityId.None;
    private bool _confirming;

    public BuildingPanel(Simulation simulation)
    {
        _simulation = simulation;
        _text = Ui.Label(string.Empty, 14);
        _pause = Ui.Button("Pausar", TogglePause, 120);
        _demolish = Ui.Button("Demolir", Demolish, 120);
        _pause.FocusMode = Control.FocusModeEnum.None;
        _demolish.FocusMode = Control.FocusModeEnum.None;
        _workers = Ui.Label(string.Empty, 14);
        Button fewer = Ui.Button("−", () => ChangeWorkers(-1), 34);
        Button more = Ui.Button("+", () => ChangeWorkers(1), 34);
        fewer.FocusMode = Control.FocusModeEnum.None;
        more.FocusMode = Control.FocusModeEnum.None;
        fewer.TooltipText = "Menos trabalhadores";
        more.TooltipText = "Mais trabalhadores";
        _workersRow = Ui.HBox(8, _workers, fewer, more);
        _fallow = Ui.Button("Pousio", ToggleFallow, 120);
        _fallow.FocusMode = Control.FocusModeEnum.None;
        _fallow.TooltipText = "Deixar o campo descansar no próximo ano (recupera a fertilidade)";
        Root = Ui.Panel(Ui.VBox(8, _text, _workersRow, Ui.HBox(8, _pause, _fallow, _demolish)));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public void Show(EntityId building)
    {
        if (building != _shown)
        {
            _confirming = false;
            _shown = building;
        }

        BuildingStore buildings = _simulation.Buildings;
        if (!buildings.Slots.IsAlive(building))
        {
            Hide();
            return;
        }

        int slot = building.Slot;
        BuildingDef def = buildings.DefOf(slot);
        var text = new StringBuilder();
        text.Append(def.Name);
        if (def.Inactive)
        {
            text.Append(" (função na próxima fase)");
        }

        text.Append('\n');
        switch (buildings.StateOf(slot))
        {
            case BuildState.Clearing:
                text.Append("A limpar o terreno\n");
                AppendMaterials(text, slot);
                break;
            case BuildState.Building:
                text.Append($"Em construção · {buildings.Progress(slot) * 100:F0}%");
                text.Append(buildings.IsPaused(slot) ? " · em pausa\n" : "\n");
                AppendMaterials(text, slot);
                int labor = buildings.LaborRequiredTicks(slot);
                if (labor > 0)
                {
                    text.Append($"Trabalho: {buildings.LaborDone(slot) * 100 / labor}%");
                    if (_simulation.Villagers.Store.CountWith(Sim.Villagers.Profession.Builder) == 0)
                    {
                        text.Append(" · não há construtores!");
                    }
                }

                break;
            default:
                if (def.IsField)
                {
                    AppendField(text, slot);
                }
                else if (def.IsHouse)
                {
                    AppendHouse(text, slot);
                }
                else if (def.IsWorkplace)
                {
                    AppendWorkplace(text, slot, def);
                }
                else if (def.IsStorage)
                {
                    int capacity = buildings.Capacity(slot);
                    text.Append($"Ocupado: {buildings.StoredWeight(slot)} de {capacity} ({buildings.StoredWeight(slot) * 100 / Math.Max(1, capacity)}%)\n");
                    foreach (ResourceDef resource in _simulation.Data.Resources)
                    {
                        int amount = buildings.AmountOf(slot, resource.Index);
                        if (amount > 0)
                        {
                            text.Append($"  {resource.Name}: {amount}\n");
                        }
                    }

                    if (buildings.StoredWeight(slot) == 0)
                    {
                        text.Append("Vazio\n");
                    }
                }
                else
                {
                    text.Append("Concluído");
                }

                break;
        }

        _text.Text = text.ToString().TrimEnd();
        _workersRow.Visible = def.IsWorkplace && buildings.IsComplete(slot);
        _fallow.Visible = def.IsField && buildings.IsComplete(slot);
        _fallow.Text = buildings.IsFallow(slot) ? "Voltar a semear" : "Pousio";
        if (_workersRow.Visible)
        {
            _workers.Text = $"Trabalhadores: {_simulation.Villagers.WorkersAt(slot)} (quer {buildings.WorkerLimit(slot)} de {buildings.MaxWorkers(slot)})";
        }

        _pause.Visible = buildings.StateOf(slot) != BuildState.Complete;
        _pause.Text = buildings.IsPaused(slot) ? "Retomar" : "Pausar";
        _demolish.Visible = def.Buildable;
        _demolish.Text = _confirming
            ? "Confirmar?"
            : buildings.IsComplete(slot) ? "Demolir" : "Cancelar obra";
        Root.Visible = true;
    }

    public void Hide()
    {
        Root.Visible = false;
        _shown = EntityId.None;
        _confirming = false;
    }

    private void AppendField(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        FarmingConfig farming = _simulation.Data.Config.Farming;
        int area = buildings.Area(slot);
        int fertility = 0;
        for (int number = 0; number < area; number++)
        {
            fertility += _simulation.Grid.Fertility[buildings.FieldCell(slot, number)];
        }

        fertility /= Math.Max(1, area);
        int planted = buildings.CropPlanted(slot);
        int harvested = buildings.CropHarvested(slot);
        CropStage stage = buildings.CropStageOf(slot);
        string state = stage switch
        {
            CropStage.Waiting => "À espera da sementeira (primavera)",
            CropStage.Sowing => $"Sementeira: {planted} de {area} células",
            CropStage.Growing => $"A crescer: {Math.Min(100, buildings.CropGrowth(slot) * 100 / farming.DegreeDaysToRipe)}%",
            CropStage.Ripe => $"Pronto a colher: {harvested} de {planted} células",
            _ when planted == 0 && buildings.IsFallow(slot) => "Em pousio este ano",
            _ when planted == 0 => "Nada semeado este ano",
            _ when harvested < planted => "Perdido com a geada",
            _ => "Colhido",
        };
        text.Append(state).Append('\n');
        if (planted > harvested && stage != CropStage.Done)
        {
            int expected = Sim.Farming.FarmingSystem.CellYield(farming, fertility, buildings.CropHealth(slot), _simulation.Climate.Summer) * (planted - harvested);
            text.Append($"Saúde da cultura: {buildings.CropHealth(slot)}% · colheita prevista: {expected}\n");
        }

        text.Append($"Fertilidade média: {fertility}%");
        if (buildings.IsFallow(slot))
        {
            text.Append(" · em pousio a partir do próximo ano");
        }

        text.Append('\n');
        AppendWorkplace(text, slot, buildings.DefOf(slot));
    }

    private void ToggleFallow()
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _simulation.Commands.Enqueue(new SetFallowCommand(_shown.Slot, _shown.Generation, !_simulation.Buildings.IsFallow(_shown.Slot)));
        }
    }

    private void AppendHouse(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        int residents = _simulation.Villagers.ResidentsOf(slot);
        text.Append(residents == 0 ? "Vazia\n" : $"Moradores ({residents} de {buildings.DefOf(slot).HousingCapacity}):\n");
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        Sim.Villagers.VillagerStore store = villagers.Store;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && villagers.HomeOf(person) == slot)
            {
                text.Append($"  {villagers.NameOf(person)}, {villagers.AgeOf(person)} anos · {Texts.Stage(villagers.StageOf(person), store.Sex[person])}\n");
            }
        }

        text.Append($"Comida: {buildings.AmountOfCategory(slot, ResourceCategory.Food)} · lenha: {buildings.AmountOfCategory(slot, ResourceCategory.Fuel)}\n");
        if (_simulation.Villagers.ColdDegrees > 0 && residents > 0)
        {
            text.Append(buildings.HeatOf(slot) > 0 ? "Lareira acesa" : "Lareira apagada!");
        }
    }

    private void AppendWorkplace(StringBuilder text, int slot, BuildingDef def)
    {
        BuildingStore buildings = _simulation.Buildings;
        AppendProduction(text, def);
        AppendWorkers(text, slot);
        bool header = false;
        if (def.Hunt is not null && buildings.ReadyAt(slot) > _simulation.Clock.Tick)
        {
            long days = (buildings.ReadyAt(slot) - _simulation.Clock.Tick) / _simulation.Data.Config.Time.TicksPerDay;
            text.Append($"Próxima caça daqui a {days} dias\n");
        }

        foreach (ResourceDef resource in _simulation.Data.Resources)
        {
            int amount = buildings.AmountOf(slot, resource.Index);
            if (amount > 0)
            {
                if (!header)
                {
                    text.Append(def.WorkStorageCapacity > 0 ? $"No local ({buildings.StoredWeight(slot)} de {buildings.Capacity(slot)}):\n" : "No local:\n");
                    header = true;
                }

                text.Append($"  {resource.Name}: {amount}\n");
            }
        }
    }

    /// <summary>What the building makes, in one line.</summary>
    private void AppendProduction(StringBuilder text, BuildingDef def)
    {
        GameData data = _simulation.Data;
        int ticksPerDay = data.Config.Time.TicksPerDay;
        if (def.Recipe is { } recipe)
        {
            text.Append("Produz: ").Append(Amounts(data, recipe.ResolvedOutputs));
            if (recipe.ResolvedInputs.Length > 0)
            {
                text.Append(" a partir de ").Append(Amounts(data, recipe.ResolvedInputs));
            }

            text.Append($" · {Texts.Days(recipe.WorkTicks, ticksPerDay)} de trabalho por ciclo\n");
        }
        else if (def.Hunt is { } hunt)
        {
            text.Append($"Caça veados: {hunt.Amount} de {data.Resources[hunt.ResourceIndex].Name.ToLowerInvariant()} por animal, no máximo um a cada {hunt.CooldownTicks / ticksPerDay} dias\n");
        }
        else if (def.Forestry is not null)
        {
            text.Append($"Planta e abate árvores num raio de {def.WorkDiameter / 2:F0} células\n");
        }
        else if (def.Profession == Sim.Villagers.Profession.Gatherer)
        {
            text.Append($"Apanha bagas, cogumelos e raízes num raio de {def.WorkDiameter / 2:F0} células\n");
        }
    }

    private static string Amounts(GameData data, ResourceAmount[] amounts)
    {
        var parts = new string[amounts.Length];
        for (int i = 0; i < amounts.Length; i++)
        {
            parts[i] = $"{amounts[i].Amount} {data.Resources[amounts[i].ResourceIndex].Name.ToLowerInvariant()}";
        }

        return string.Join(" + ", parts);
    }

    /// <summary>Who works here: name, skill and what they are doing now.</summary>
    private void AppendWorkers(StringBuilder text, int slot)
    {
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        Sim.Villagers.VillagerStore store = villagers.Store;
        bool header = false;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && villagers.WorkplaceOf(person) == slot)
            {
                if (!header)
                {
                    text.Append("Quem trabalha aqui:\n");
                    header = true;
                }

                Sim.Villagers.Profession profession = store.Profession[person];
                text.Append($"  {villagers.NameOf(person)} · competência {villagers.SkillOf(person, profession)} · {Texts.Activity(villagers.ActivityOf(person)).ToLowerInvariant()}\n");
            }
        }
    }

    private void ChangeWorkers(int delta)
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            int count = Math.Clamp(_simulation.Buildings.WorkerLimit(_shown.Slot) + delta, 0, _simulation.Buildings.MaxWorkers(_shown.Slot));
            _simulation.Commands.Enqueue(new SetWorkersCommand(_shown.Slot, _shown.Generation, count));
        }
    }

    private void AppendMaterials(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        foreach (ResourceDef resource in _simulation.Data.Resources)
        {
            int required = buildings.RequiredAmount(slot, resource.Index);
            if (required > 0)
            {
                text.Append($"{resource.Name}: {buildings.DeliveredAmount(slot, resource.Index)} de {required}");
                if (_simulation.Buildings.TotalStock(resource.Index) == 0 && buildings.MissingAmount(slot, resource.Index) > 0)
                {
                    text.Append(" (não há em armazém)");
                }

                text.Append('\n');
            }
        }
    }

    private void TogglePause()
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _simulation.Commands.Enqueue(new SetPausedCommand(_shown.Slot, _shown.Generation, !_simulation.Buildings.IsPaused(_shown.Slot)));
        }
    }

    private void Demolish()
    {
        if (!_confirming)
        {
            _confirming = true;
            return;
        }

        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _simulation.Commands.Enqueue(new DemolishCommand(_shown.Slot, _shown.Generation));
        }

        _confirming = false;
    }
}
