using System.Text;
using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Trade;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// Panel of the selected building: construction progress and missing
/// materials, or the contents of a storage building; buttons to pause and
/// resume a site and to demolish (with a second click to confirm). A trading
/// post also shows its merchant and order, and opens its trade window.
/// </summary>
public sealed class BuildingPanel
{
    private readonly Simulation _simulation;
    private readonly Action<EntityId> _openTrade;
    private readonly Action<EntityId> _openTownHall;
    private readonly Label _text;
    private readonly Label _stop;
    private readonly Button _pause;
    private readonly Button _demolish;
    private readonly HBoxContainer _workersRow;
    private readonly Label _workers;
    private readonly Button _fallow;
    private readonly CheckBox _autoFallow;
    private readonly HBoxContainer _cropRow;
    private readonly Label _crop;
    private readonly Button _trade;
    private readonly Button _townHall;
    /// <summary>Widest the panel's text gets, and the width of the cell and villager notes above it.</summary>
    public const float Width = 360f;

    /// <summary>Narrowest it gets: a short note makes a small panel, not a wide empty one.</summary>
    private const float MinWidth = 230f;

    private EntityId _shown = EntityId.None;
    private bool _confirming;

    public BuildingPanel(Simulation simulation, Action<EntityId> openTrade, Action<EntityId> openTownHall)
    {
        _simulation = simulation;
        _openTrade = openTrade;
        _openTownHall = openTownHall;
        _text = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart; // long lines wrap instead of stretching across the map
        _text.CustomMinimumSize = new Vector2(MinWidth, 0);
        _stop = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent);
        _stop.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _stop.CustomMinimumSize = new Vector2(MinWidth, 0);
        _pause = Ui.Button(Texts.PanelPause, TogglePause, 120);
        _demolish = Ui.Button(Texts.PanelDemolish, Demolish, 120);
        _pause.FocusMode = Control.FocusModeEnum.None;
        _demolish.FocusMode = Control.FocusModeEnum.None;
        _workers = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        Button fewer = Ui.Button("−", () => ChangeWorkers(-1), 30);
        Button more = Ui.Button("+", () => ChangeWorkers(1), 30);
        fewer.FocusMode = Control.FocusModeEnum.None;
        more.FocusMode = Control.FocusModeEnum.None;
        fewer.TooltipText = Texts.PanelFewerWorkers;
        more.TooltipText = Texts.PanelMoreWorkers;
        _workersRow = Ui.HBox(8, _workers, fewer, more);
        _fallow = Ui.Button(Texts.PanelFallow, ToggleFallow, 120);
        _fallow.FocusMode = Control.FocusModeEnum.None;
        _fallow.TooltipText = Texts.PanelFallowTip;
        _autoFallow = new CheckBox { Text = Texts.PanelAutoFallow, TooltipText = Texts.PanelAutoFallowTip, FocusMode = Control.FocusModeEnum.None };
        _autoFallow.Toggled += SetAutoFallow;
        _crop = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        Button previous = Ui.Button("◀", () => CycleCrop(-1), 30);
        Button next = Ui.Button("▶", () => CycleCrop(1), 30);
        previous.FocusMode = Control.FocusModeEnum.None;
        next.FocusMode = Control.FocusModeEnum.None;
        previous.TooltipText = Texts.PanelCropTip;
        next.TooltipText = Texts.PanelCropTip;
        _cropRow = Ui.HBox(8, _crop, previous, next);
        _trade = Ui.Button(Texts.PanelTrade, OpenTradeWindow, 120);
        _trade.FocusMode = Control.FocusModeEnum.None;
        _townHall = Ui.Button(Texts.PanelTownHall, OpenTownHallWindow, 120);
        _townHall.FocusMode = Control.FocusModeEnum.None;
        Root = Ui.Panel(Ui.VBox(8, _text, _stop, _cropRow, _workersRow, _trade, _townHall, _autoFallow, Ui.HBox(8, _pause, _fallow, _demolish)));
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
        text.Append(def.Inactive ? Texts.NameInactive(Lang.Name(def)) : Lang.Name(def));
        text.Append('\n');
        switch (buildings.StateOf(slot))
        {
            case BuildState.Clearing:
                text.Append(Texts.PanelClearing).Append('\n');
                AppendMaterials(text, slot);
                break;
            case BuildState.Building:
                text.Append(Texts.PanelBuilding(buildings.Progress(slot), buildings.IsPaused(slot))).Append('\n');
                AppendMaterials(text, slot);
                int labor = buildings.LaborRequiredTicks(slot);
                if (labor > 0)
                {
                    text.Append(Texts.PanelLabor(buildings.LaborDone(slot) * 100 / labor));
                }

                break;
            default:
                int fire = _simulation.Fire.IndexOf(slot);
                if (fire >= 0)
                {
                    text.Append(Texts.PanelBurning(_simulation.Fire.ProgressPercent(fire))).Append('\n');
                }

                if (def.WearPerYear > 0)
                {
                    WearConfig wear = _simulation.Data.Config.Wear;
                    int percent = buildings.ConditionPercent(slot);
                    text.Append(Texts.PanelCondition(percent, buildings.RepairerOf(slot) >= 0, percent < wear.PoorBelow, percent < wear.WarnBelow)).Append('\n');
                }

                if (def.IsField)
                {
                    AppendField(text, slot);
                }
                else if (def.IsOrchard)
                {
                    AppendOrchard(text, slot);
                }
                else if (def.IsPasture)
                {
                    AppendPasture(text, slot);
                }
                else if (def.IsHouse)
                {
                    AppendHouse(text, slot);
                }
                else if (def.IsTradingPost)
                {
                    AppendTradingPost(text, slot);
                    AppendWorkplace(text, slot, def);
                }
                else if (def.IsWorkplace)
                {
                    AppendService(text, slot, def); // chapel, tavern, herbalist
                    if (def.Pupils > 0)
                    {
                        AppendSchool(text, slot, def);
                    }

                    AppendWorkplace(text, slot, def);
                    if (def.IsMarket)
                    {
                        text.Append(Texts.MarketNote(def.WorkDiameter / 2)).Append('\n');
                        AppendStorage(text, slot);
                    }
                }
                else if (def.IsCemetery || def.HappinessNearby != 0)
                {
                    AppendService(text, slot, def);
                }
                else if (def.IsTownHall)
                {
                    AppendTownHall(text);
                }
                else if (def.IsStorage)
                {
                    AppendStorage(text, slot);
                }
                else
                {
                    text.Append(Texts.PanelFinished);
                }

                break;
        }

        _text.Text = text.ToString().TrimEnd();
        FitWidth();
        ShowStop(slot);
        _workersRow.Visible = def.IsWorkplace && buildings.IsComplete(slot);
        _fallow.Visible = def.IsField && buildings.IsComplete(slot);
        _autoFallow.Visible = _fallow.Visible;
        _trade.Visible = def.IsTradingPost && buildings.IsComplete(slot);
        _townHall.Visible = def.IsTownHall && buildings.IsComplete(slot);
        bool mine = def.Extraction is { Outputs.Length: > 1 };
        bool recipes = def.Recipes.Length > 1;
        _cropRow.Visible = _fallow.Visible || ((def.IsOrchard || def.IsPasture || mine || recipes) && buildings.IsComplete(slot));
        if (recipes && _cropRow.Visible)
        {
            RecipeDef recipe = buildings.RecipeOf(slot)!;
            _crop.Text = Texts.Makes(Lang.Name(_simulation.Data.Resources[recipe.ResolvedOutputs[0].ResourceIndex]));
        }
        else if (mine && _cropRow.Visible)
        {
            _crop.Text = Texts.MineDigs(Lang.Name(_simulation.Data.Resources[def.Extraction!.Outputs[buildings.CropOf(slot)].ResourceIndex]));
        }
        else if (def.IsPasture && _cropRow.Visible)
        {
            AnimalDef[] animals = _simulation.Data.Config.Livestock.Animals;
            _crop.Text = Texts.PanelAnimals(Texts.Animals(animals[buildings.CropOf(slot)].Id), Texts.Animals(animals[buildings.NextCropOf(slot)].Id), _simulation.Seeds.AnimalCount, animals.Length);
        }
        else if (def.IsOrchard && _cropRow.Visible)
        {
            FruitTreeDef[] trees = _simulation.Data.Config.Orchard.Trees;
            string now = Lang.Name(_simulation.Data.Resources[trees[buildings.CropOf(slot)].ResourceIndex]);
            string next = Lang.Name(_simulation.Data.Resources[trees[buildings.NextCropOf(slot)].ResourceIndex]);
            _crop.Text = Texts.PanelTree(now, next, _simulation.Seeds.TreeCount, trees.Length);
        }
        else if (_cropRow.Visible)
        {
            CropDef[] crops = _simulation.Data.Config.Farming.Crops;
            string now = Lang.Name(_simulation.Data.Resources[crops[buildings.CropOf(slot)].ResourceIndex]);
            string next = Lang.Name(_simulation.Data.Resources[crops[buildings.NextCropOf(slot)].ResourceIndex]);
            _crop.Text = Texts.PanelCrop(now, next, _simulation.Seeds.Count, crops.Length);
        }
        _fallow.Text = buildings.IsFallow(slot) ? Texts.PanelSowAgain : Texts.PanelFallow;
        _autoFallow.SetPressedNoSignal(buildings.IsAutoFallow(slot));
        if (_workersRow.Visible)
        {
            _workers.Text = Texts.PanelWorkers(_simulation.Villagers.WorkersAt(slot), buildings.WorkerLimit(slot), buildings.MaxWorkers(slot));
        }

        _pause.Visible = buildings.StateOf(slot) != BuildState.Complete;
        _pause.Text = buildings.IsPaused(slot) ? Texts.PanelResume : Texts.PanelPause;
        _demolish.Visible = def.Buildable;
        _demolish.Text = _confirming
            ? Texts.Confirm
            : buildings.IsComplete(slot) ? Texts.PanelDemolish : Texts.PanelCancelSite;
        Root.Visible = true;
    }

    /// <summary>Why the building stands still, in its own line and colour (task 24.3).</summary>
    private void ShowStop(int slot)
    {
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        Sim.Villagers.BuildingStop stop = villagers.StopOf(slot, villagers.WorkersAt(slot), ordinary: true);
        _stop.Visible = stop.Reason != Sim.Villagers.StopReason.None;
        if (!_stop.Visible)
        {
            return;
        }

        string resource = stop.Resource >= 0 ? Lang.Name(_simulation.Data.Resources[stop.Resource]).ToLowerInvariant() : string.Empty;
        _stop.Text = Texts.Stop(stop.Reason, resource);
        _stop.CustomMinimumSize = new Vector2(_text.CustomMinimumSize.X, 0);
    }

    /// <summary>As wide as the longest line needs, between the narrowest and the widest; longer lines wrap.</summary>
    private void FitWidth()
    {
        Font font = _text.GetThemeFont(FontName);
        int size = _text.GetThemeFontSize(FontSizeName);
        float widest = 0f;
        foreach (string line in _text.Text.Split('\n'))
        {
            widest = Math.Max(widest, font.GetStringSize(line, HorizontalAlignment.Left, -1, size).X);
        }

        float width = Math.Clamp(widest + 4f, MinWidth, Width);
        if (Math.Abs(_text.CustomMinimumSize.X - width) > 1f)
        {
            _text.CustomMinimumSize = new Vector2(width, 0);
            Root.ResetSize();
        }
    }

    private static readonly StringName FontName = "font";
    private static readonly StringName FontSizeName = "font_size";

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
        int fertility = Sim.Farming.FarmingSystem.AverageFertility(buildings, _simulation.Grid, slot);
        int planted = buildings.CropPlanted(slot);
        int harvested = buildings.CropHarvested(slot);
        CropStage stage = buildings.CropStageOf(slot);
        string state = stage switch
        {
            CropStage.Waiting => Texts.CropWaiting,
            CropStage.Sowing => Texts.CropSowing(planted, area),
            CropStage.Growing => Texts.CropGrowing(Math.Min(100, buildings.CropGrowth(slot) * 100 / farming.Crops[buildings.CropOf(slot)].DegreeDaysToRipe)),
            CropStage.Ripe => Texts.CropRipe(harvested, planted),
            _ when planted == 0 && buildings.IsFallow(slot) => Texts.CropFallow,
            _ when planted == 0 => Texts.CropNothing,
            _ when harvested < planted => Texts.CropLost,
            _ => Texts.CropHarvested,
        };
        text.Append(state).Append('\n');
        if (_simulation.Blight.IsBlighted(slot))
        {
            text.Append(Texts.PanelBlight).Append('\n');
        }
        else if (_simulation.Blight.RepeatYears(slot) > 0)
        {
            text.Append(Texts.PanelBlightRepeat(_simulation.Blight.RepeatYears(slot) + 1)).Append('\n');
        }

        if (planted > harvested && stage != CropStage.Done)
        {
            int expected = Sim.Farming.FarmingSystem.CellYield(farming, farming.Crops[buildings.CropOf(slot)], fertility, buildings.CropHealth(slot), _simulation.Climate.Summer) * (planted - harvested);
            text.Append(Texts.CropForecast(buildings.CropHealth(slot), expected)).Append('\n');
        }

        text.Append(Texts.FieldFertility(fertility, buildings.IsFallow(slot))).Append('\n');
        if (buildings.IsFallow(slot) ? fertility >= farming.RestedFertility : fertility < farming.TiredFertility)
        {
            text.Append(buildings.IsFallow(slot) ? Texts.FieldRested : Texts.FieldTired).Append('\n');
        }

        AppendWorkplace(text, slot, buildings.DefOf(slot));
    }

    /// <summary>Steps to the previous or next crop the village has seeds for.</summary>
    private void CycleCrop(int step)
    {
        if (!_simulation.Buildings.Slots.IsAlive(_shown))
        {
            return;
        }

        BuildingDef def = _simulation.Buildings.DefOf(_shown.Slot);
        bool orchard = def.IsOrchard;
        bool pasture = def.IsPasture;
        int options = def.Extraction?.Outputs.Length ?? def.Recipes.Length;
        if (def.Extraction is not null || def.Recipes.Length > 1)
        {
            int next = (_simulation.Buildings.CropOf(_shown.Slot) + step + options) % options;
            _simulation.Commands.Enqueue(new ChooseCropCommand(_shown.Slot, _shown.Generation, next));
            return;
        }

        int count = pasture ? _simulation.Data.Config.Livestock.Animals.Length : orchard ? _simulation.Data.Config.Orchard.Trees.Length : _simulation.Data.Config.Farming.Crops.Length;
        int crop = _simulation.Buildings.NextCropOf(_shown.Slot);
        for (int i = 0; i < count; i++)
        {
            crop = (crop + step + count) % count;
            if (pasture ? _simulation.Seeds.KnowsAnimal(crop) : orchard ? _simulation.Seeds.KnowsTree(crop) : _simulation.Seeds.Knows(crop))
            {
                _simulation.Commands.Enqueue(new ChooseCropCommand(_shown.Slot, _shown.Generation, crop));
                return;
            }
        }
    }

    private void AppendPasture(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        LivestockConfig config = _simulation.Data.Config.Livestock;
        AnimalDef animal = config.Animals[buildings.CropOf(slot)];
        int animals = buildings.AnimalsIn(slot);
        text.Append(animals == 0 && !_simulation.Seeds.KnowsAnimal(buildings.CropOf(slot))
            ? Texts.HerdEmpty(Texts.Animals(animal.Id))
            : Texts.Herd(animals, Sim.Farming.LivestockSystem.Capacity(buildings, config, slot))).Append('\n');
        if (_simulation.Blight.IsSick(slot))
        {
            text.Append(Texts.PanelSick).Append('\n');
        }

        if (animal.ProductIndex >= 0)
        {
            text.Append(Texts.ProductsWaiting(buildings.ProductsOf(slot) / _simulation.Data.Config.Time.DaysPerMonth, Lang.Name(_simulation.Data.Resources[animal.ProductIndex]))).Append('\n');
        }

        if (animals > 0)
        {
            text.Append(Texts.Manure(config.ManureRadius)).Append('\n');
        }

        AppendWorkplace(text, slot, buildings.DefOf(slot));
    }

    private void AppendOrchard(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        OrchardConfig config = _simulation.Data.Config.Orchard;
        (_, _, int width, int height) = buildings.RectOf(slot);
        int trees = Sim.Farming.OrchardSystem.TreeCount(config, width, height);
        int planted = buildings.CropPlanted(slot);
        int age = buildings.OrchardAgeDays(slot);
        int years = age / Sim.Farming.OrchardSystem.DaysPerYear(_simulation.Data.Config);
        int maturity = Sim.Farming.OrchardSystem.MaturityPercent(_simulation.Data.Config, age);
        text.Append(Texts.OrchardTrees(planted, trees)).Append('\n');
        if (_simulation.Blight.IsBlighted(slot))
        {
            text.Append(Texts.PanelBlight).Append('\n');
        }

        if (planted > 0)
        {
            text.Append(maturity == 0 ? Texts.OrchardYoung(years, config.YearsToFruit - years) : Texts.OrchardBearing(years, maturity)).Append('\n');
            int harvested = buildings.CropHarvested(slot);
            string state = buildings.CropStageOf(slot) switch
            {
                CropStage.Growing => Texts.FruitGrowing(Math.Min(100, buildings.CropGrowth(slot) * 100 / config.Trees[buildings.CropOf(slot)].DegreeDaysToRipe)),
                CropStage.Ripe => Texts.FruitRipe(harvested, planted),
                CropStage.Done when harvested < planted => Texts.CropLost,
                CropStage.Done => Texts.CropHarvested,
                _ => string.Empty,
            };
            if (state.Length > 0)
            {
                text.Append(state).Append('\n');
            }
        }

        AppendWorkplace(text, slot, buildings.DefOf(slot));
    }

    private void SetAutoFallow(bool on)
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _simulation.Commands.Enqueue(new SetAutoFallowCommand(_shown.Slot, _shown.Generation, on));
        }
    }

    private void ToggleFallow()
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _simulation.Commands.Enqueue(new SetFallowCommand(_shown.Slot, _shown.Generation, !_simulation.Buildings.IsFallow(_shown.Slot)));
        }
    }

    /// <summary>The merchant moored (and when it sails), or when the next one comes; the order waiting (task 11.4).</summary>
    private void AppendTradingPost(StringBuilder text, int slot)
    {
        TradeSystem trade = _simulation.Trade;
        int ticksPerDay = _simulation.Data.Config.Time.TicksPerDay;
        int merchant = trade.MerchantAt(slot);
        if (merchant >= 0)
        {
            int leaves = (int)Math.Max(0, trade.LeavesAt(slot) - _simulation.Clock.Tick);
            text.Append(Texts.TradeMerchant(Lang.Name(_simulation.Data.Config.Trade.Merchants[merchant]), Texts.Days(leaves, ticksPerDay))).Append('\n');
        }
        else
        {
            int next = (int)Math.Max(0, trade.NextVisit(slot) - _simulation.Clock.Tick);
            text.Append(Texts.TradeNextMerchant(Texts.Days(next, ticksPerDay))).Append('\n');
        }

        (OfferKind kind, int index, int amount) = trade.OrderAt(slot);
        text.Append(amount > 0 ? Texts.TradeOrderCurrent(amount, TradePanel.ItemName(_simulation, kind, index)) : Texts.TradeOrderNone).Append('\n');
    }

    private void OpenTradeWindow()
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _openTrade(_shown);
        }
    }

    private void OpenTownHallWindow()
    {
        if (_simulation.Buildings.Slots.IsAlive(_shown))
        {
            _openTownHall(_shown);
        }
    }

    /// <summary>The school (task 12.1): pupils of the places, whether a teacher is there, and how schooled they are.</summary>
    private void AppendSchool(StringBuilder text, int slot, BuildingDef def)
    {
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        Sim.Villagers.VillagerStore store = villagers.Store;
        int pupils = 0;
        int schooling = 0;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && villagers.SchoolOf(person) == slot)
            {
                pupils++;
                schooling += villagers.SchoolingOf(person);
            }
        }

        text.Append(Texts.SchoolPupils(pupils, def.Pupils)).Append('\n');
        text.Append(Texts.SchoolTeacher(villagers.IsStaffed(slot))).Append('\n');
        text.Append(pupils == 0 ? Texts.SchoolNoPupils : Texts.SchoolAverageSchooling(schooling / pupils)).Append('\n');
    }

    /// <summary>The town hall (task 12.4): the nomads at its door, if any.</summary>
    private void AppendTownHall(StringBuilder text)
    {
        text.Append(Texts.TownHallPanelNomads(_simulation.Nomads.Waiting)).Append('\n');
    }

    /// <summary>How full a storage building is and what it holds.</summary>
    private void AppendStorage(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        text.Append(Texts.PanelStorageUse(buildings.StoredWeight(slot), buildings.Capacity(slot))).Append('\n');
        foreach (ResourceDef resource in _simulation.Data.Resources)
        {
            int amount = buildings.AmountOf(slot, resource.Index);
            if (amount > 0)
            {
                text.Append($"  {Lang.Name(resource)}: {amount}\n");
            }
        }

        if (buildings.StoredWeight(slot) == 0)
        {
            text.Append(Texts.PanelEmptyStorage).Append('\n');
        }

        AppendSpoilage(text, slot);
    }

    /// <summary>With perishable food on (task 14.4): how fast food goes off in this building.</summary>
    private void AppendSpoilage(StringBuilder text, int slot)
    {
        if (_simulation.Spoilage.Enabled && _simulation.Buildings.AmountOfCategory(slot, ResourceCategory.Food) > 0)
        {
            text.Append(Texts.PanelSpoilage(_simulation.Buildings.DefOf(slot).SpoilagePercent, _simulation.Spoilage.LostLastMonth)).Append('\n');
        }
    }

    /// <summary>What a well, chapel, tavern or cemetery does for the village (task 10.4).</summary>
    private void AppendService(StringBuilder text, int slot, BuildingDef def)
    {
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        bool staffed = def.Workers == 0 || villagers.IsStaffed(slot);
        if (def.Seats > 0)
        {
            text.Append(staffed
                ? Texts.ChapelServes(def.Seats, villagers.Store.Slots.Count, _simulation.Data.Config.Happiness.Chapel)
                : Texts.ChapelNeedsCleric).Append('\n');
        }

        if (def.HappinessNearby != 0)
        {
            text.Append(staffed ? Texts.CheersNearby(def.HappinessNearby, def.HappinessRadius) : Texts.CheersWhenStaffed).Append('\n');
        }

        if (def.Beds > 0)
        {
            text.Append(staffed ? Texts.HospitalBeds(villagers.PatientsIn(slot), def.Beds) : Texts.HospitalNeedsPhysician).Append('\n');
        }

        if (def.Herbalism is { } herbalism)
        {
            int trees = villagers.GrownTreesAround(slot);
            text.Append(Texts.HerbalistForest(trees, herbalism.ReferenceTrees, Math.Min(100, trees * 100 / herbalism.ReferenceTrees))).Append('\n');
        }

        if (def.IsCemetery)
        {
            (int _, int _, int width, int height) = _simulation.Buildings.RectOf(slot);
            int plots = Math.Max(0, width - 2) * Math.Max(0, height - 2);
            int used = 0;
            Sim.Villagers.GraveStore graves = villagers.Graves;
            for (int grave = 0; grave < graves.Slots.HighWater; grave++)
            {
                used += graves.Slots.IsAlive(grave) && graves.CemeteryOf(grave) == slot ? 1 : 0;
            }

            text.Append(Texts.CemeteryPlots(used, plots)).Append('\n');
        }
    }

    private void AppendHouse(StringBuilder text, int slot)
    {
        BuildingStore buildings = _simulation.Buildings;
        int residents = _simulation.Villagers.ResidentsOf(slot);
        text.Append(residents == 0 ? Texts.HouseEmpty : Texts.HouseResidents(residents, buildings.DefOf(slot).HousingCapacity)).Append('\n');
        BuildingDef home = buildings.DefOf(slot);
        if (home.IsBoardingHouse)
        {
            text.Append(Texts.BoardingHouseNote(home.Households)).Append('\n');
        }
        else if (home.FuelUsePercent < 100)
        {
            text.Append(Texts.HouseFuelUse(home.FuelUsePercent)).Append('\n');
        }
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        Sim.Villagers.VillagerStore store = villagers.Store;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && villagers.HomeOf(person) == slot)
            {
                text.Append(Texts.HouseResident(villagers.NameOf(person), villagers.AgeOf(person), Texts.Stage(villagers.StageOf(person), store.Sex[person]))).Append('\n');
            }
        }

        text.Append(Texts.HouseSupplies(buildings.AmountOfCategory(slot, ResourceCategory.Food), buildings.AmountOfCategory(slot, ResourceCategory.Fuel))).Append('\n');
        if (residents > 0)
        {
            // Task 32.3: what makes waterborne illness likelier at this address.
            text.Append(Texts.HouseWell(villagers.HasWellNear(slot))).Append('\n');
            if (villagers.IsCrowded(slot))
            {
                text.Append(Texts.HouseCrowded).Append('\n');
            }
        }

        AppendSpoilage(text, slot);
        if (_simulation.Villagers.ColdDegrees > 0 && residents > 0)
        {
            text.Append(buildings.HeatOf(slot) > 0 ? Texts.HouseFireLit : Texts.HouseFireOut);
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
            text.Append(Texts.NextHunt(days)).Append('\n');
        }

        foreach (ResourceDef resource in _simulation.Data.Resources)
        {
            int amount = buildings.AmountOf(slot, resource.Index);
            if (amount > 0)
            {
                if (!header)
                {
                    text.Append(def.WorkStorageCapacity > 0 ? Texts.OnSiteWithCapacity(buildings.StoredWeight(slot), buildings.Capacity(slot)) : Texts.OnSite).Append('\n');
                    header = true;
                }

                text.Append($"  {Lang.Name(resource)}: {amount}\n");
            }
        }
    }

    /// <summary>What the building makes, in one line.</summary>
    private void AppendProduction(StringBuilder text, BuildingDef def)
    {
        GameData data = _simulation.Data;
        int ticksPerDay = data.Config.Time.TicksPerDay;
        if (_shown.Slot >= 0 && _simulation.Buildings.RecipeOf(_shown.Slot) is { } recipe)
        {
            string? inputs = recipe.ResolvedInputs.Length > 0 ? Amounts(data, recipe.ResolvedInputs) : null;
            text.Append(Texts.Production(Amounts(data, recipe.ResolvedOutputs), inputs, Texts.Days(recipe.WorkTicks, ticksPerDay))).Append('\n');
        }
        else if (def.Hunt is { } hunt)
        {
            text.Append(Texts.HuntsDeer(hunt.Amount, Lang.Name(data.Resources[hunt.ResourceIndex]).ToLowerInvariant(), hunt.CooldownTicks / ticksPerDay)).Append('\n');
        }
        else if (def.Extraction is { } extraction && _shown.Slot >= 0)
        {
            int slot = _shown.Slot;
            ExtractionOutputDef output = extraction.Outputs[_simulation.Buildings.CropOf(slot)];
            int reserve = _simulation.Buildings.ReserveOf(slot);
            text.Append(Texts.Extracts(output.AmountPerCycle, Lang.Name(data.Resources[output.ResourceIndex]), Texts.Days(extraction.WorkTicks, ticksPerDay))).Append('\n');
            if (reserve >= output.ReserveCost)
            {
                text.Append(Texts.Deposit(reserve * 100 / extraction.Reserve, reserve / output.ReserveCost * output.AmountPerCycle, Lang.Name(data.Resources[output.ResourceIndex]))).Append('\n');
            }
        }
        else if (def.Fishing is { } fishing && _shown.Slot >= 0)
        {
            (int bx, int by, int width, int height) = _simulation.Buildings.RectOf(_shown.Slot);
            (int water, long fish, long full) = _simulation.Fish.Survey(_simulation.Grid, bx + (width / 2), by + (height / 2), (int)(def.WorkDiameter / 2));
            text.Append(Texts.FishesIn(water, full == 0 ? 0 : (int)(fish * 100 / full), Math.Min(100, water * 100 / fishing.ReferenceWater))).Append('\n');
        }
        else if (def.Forestry is not null)
        {
            text.Append(Texts.ForestsInRadius((int)(def.WorkDiameter / 2))).Append('\n');
        }
        else if (def.Profession == Sim.Villagers.Profession.Gatherer)
        {
            text.Append(Texts.GathersInRadius((int)(def.WorkDiameter / 2))).Append('\n');
        }
    }

    private static string Amounts(GameData data, ResourceAmount[] amounts)
    {
        var parts = new string[amounts.Length];
        for (int i = 0; i < amounts.Length; i++)
        {
            // "lenha ×3" reads right for any number; "1 toros" and "3 lenha" did not.
            parts[i] = Texts.Times(Lang.Name(data.Resources[amounts[i].ResourceIndex]).ToLowerInvariant(), amounts[i].Amount);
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
                    text.Append(Texts.WhoWorksHere).Append('\n');
                    header = true;
                }

                Sim.Villagers.Profession profession = store.Profession[person];
                text.Append(Texts.Worker(villagers.NameOf(person), villagers.SkillOf(person, profession), Texts.Activity(villagers.ActivityOf(person)))).Append('\n');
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
                bool noneInStorage = _simulation.Buildings.TotalStock(resource.Index) == 0 && buildings.MissingAmount(slot, resource.Index) > 0;
                text.Append(Texts.Delivered(Lang.Name(resource), buildings.DeliveredAmount(slot, resource.Index), required, noneInStorage)).Append('\n');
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
