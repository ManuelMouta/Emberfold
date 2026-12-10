using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Trade;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The trade window of a trading post (task 11.4), in three tabs: the stock the
/// post is kept at (targets), the barter with the merchant moored there, and the
/// order for the merchant's next visit. Every change goes out as a command; the
/// window is refreshed while it is open.
/// </summary>
public sealed class TradePanel
{
    private static readonly (string Label, int Step)[] TargetSteps = [("−100", -100), ("−10", -10), ("+10", 10), ("+100", 100)];

    private static readonly OfferKind[] OrderKinds = [OfferKind.Goods, OfferKind.Seeds, OfferKind.Saplings, OfferKind.Animals];

    private const int MaxTarget = 9999;
    private const int MaxAmount = 9999;
    private const int Width = 840;
    private const int ColumnWidth = 390;
    private const int ListHeight = 260;
    private const int StockListHeight = 340;

    private readonly Simulation _simulation;

    /// <summary>Resources the post trades (trade value above zero), in resource order.</summary>
    private readonly int[] _goods;
    private readonly Label[] _stockAt;
    private readonly Label[] _stockTarget;
    private readonly Label[] _stockVillage;
    private readonly int[] _shownAt;
    private readonly int[] _shownTarget;
    private readonly int[] _shownVillage;

    private readonly Control[] _giveRow;
    private readonly Label[] _giveDetail;
    private readonly SpinBox[] _give;

    private readonly Control[] _offerRow;
    private readonly Label[] _offerName;
    private readonly Label[] _offerDetail;
    private readonly SpinBox[] _take;

    private readonly TabContainer _tabs;
    private readonly Label _title;
    private readonly Label _noMerchant;
    private readonly Control _barter;
    private readonly Label _merchant;
    private readonly Label _totals;
    private readonly Label _hint;
    private readonly Button _trade;
    private readonly Button _dismiss;

    private readonly Label _order;
    private readonly OptionButton _kind;
    private readonly OptionButton _item;
    private readonly SpinBox _amount;
    private readonly Label _price;
    private readonly Button _place;
    private readonly Button _cancel;
    private int[] _orderItems = [];
    private OfferKind _orderKind = OfferKind.Goods;

    private EntityId _post = EntityId.None;

    public TradePanel(Simulation simulation)
    {
        _simulation = simulation;
        GameData data = simulation.Data;
        var goods = new List<int>();
        foreach (ResourceDef resource in data.Resources)
        {
            if (resource.TradeValue > 0)
            {
                goods.Add(resource.Index);
            }
        }

        _goods = goods.ToArray();
        int count = _goods.Length;
        _stockAt = new Label[count];
        _stockTarget = new Label[count];
        _stockVillage = new Label[count];
        _shownAt = new int[count];
        _shownTarget = new int[count];
        _shownVillage = new int[count];
        _giveRow = new Control[count];
        _giveDetail = new Label[count];
        _give = new SpinBox[count];
        for (int i = 0; i < count; i++)
        {
            _shownAt[i] = -1;
            _shownTarget[i] = -1;
            _shownVillage[i] = -1;
        }

        // Stock: what the post holds, the target, what the village holds, and the steps to change the target.
        var stock = Ui.VBox(6);
        for (int i = 0; i < count; i++)
        {
            int resource = _goods[i];
            _stockAt[i] = Cell(80, string.Empty, HorizontalAlignment.Right);
            _stockTarget[i] = Cell(80, string.Empty, HorizontalAlignment.Right);
            _stockVillage[i] = Cell(100, string.Empty, HorizontalAlignment.Right);
            var row = new Control[4 + TargetSteps.Length];
            row[0] = Cell(170, Lang.Name(data.Resources[resource]));
            row[1] = _stockAt[i];
            row[2] = _stockTarget[i];
            row[3] = _stockVillage[i];
            for (int s = 0; s < TargetSteps.Length; s++)
            {
                int step = TargetSteps[s].Step;
                Button button = Ui.Button(TargetSteps[s].Label, () => ChangeTarget(resource, step), 58);
                button.FocusMode = Control.FocusModeEnum.None;
                row[4 + s] = button;
            }

            stock.AddChild(Ui.HBox(6, row));
        }

        Control stockHeader = Ui.HBox(
            8,
            Cell(170, Texts.TradeColGood, HorizontalAlignment.Left, GameTheme.TextDim),
            Cell(80, Texts.TradeColPost, HorizontalAlignment.Right, GameTheme.TextDim),
            Cell(80, Texts.TradeColTarget, HorizontalAlignment.Right, GameTheme.TextDim),
            Cell(100, Texts.TradeColVillage, HorizontalAlignment.Right, GameTheme.TextDim));
        VBoxContainer stockPage = Ui.VBox(8, Note(Texts.TradeStockNote), stockHeader, ListOf(stock, Width - 40, StockListHeight));
        stockPage.Name = Texts.TradeTabStock;

        // Barter: the merchant's lines on the left, the goods the merchant takes on the right.
        _merchant = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        var offers = Ui.VBox(6);
        _offerRow = new Control[TradeSystem.MaxOffers];
        _offerName = new Label[TradeSystem.MaxOffers];
        _offerDetail = new Label[TradeSystem.MaxOffers];
        _take = new SpinBox[TradeSystem.MaxOffers];
        for (int l = 0; l < TradeSystem.MaxOffers; l++)
        {
            _offerName[l] = Cell(130, string.Empty);
            _offerDetail[l] = Detail(160);
            _take[l] = Spin(0);
            _offerRow[l] = Ui.HBox(8, _offerName[l], _offerDetail[l], _take[l]);
            _offerRow[l].Visible = false;
            offers.AddChild(_offerRow[l]);
        }

        var accepts = Ui.VBox(6);
        for (int i = 0; i < count; i++)
        {
            _giveDetail[i] = Detail(160);
            _give[i] = Spin(0);
            _giveRow[i] = Ui.HBox(8, Cell(130, Lang.Name(data.Resources[_goods[i]])), _giveDetail[i], _give[i]);
            _giveRow[i].Visible = false;
            accepts.AddChild(_giveRow[i]);
        }

        Control columns = Ui.HBox(
            24,
            Ui.VBox(6, Ui.Label(Texts.TradeOffers, GameTheme.FontSize, GameTheme.Accent), ListOf(offers, ColumnWidth, ListHeight)),
            new VSeparator(),
            Ui.VBox(6, Ui.Label(Texts.TradeAccepts, GameTheme.FontSize, GameTheme.Accent), ListOf(accepts, ColumnWidth, ListHeight)));
        _totals = Ui.Label(string.Empty, GameTheme.FontSize);
        _hint = Ui.Label(string.Empty, GameTheme.FontSize);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _trade = Ui.Button(Texts.TradeTrade, ExecuteTrade, 160);
        _dismiss = Ui.Button(Texts.TradeDismiss, DismissMerchant, 240);
        _trade.FocusMode = Control.FocusModeEnum.None;
        _dismiss.FocusMode = Control.FocusModeEnum.None;
        _barter = Ui.VBox(10, _merchant, columns, _totals, _hint, Ui.HBox(12, _trade, _dismiss));
        _noMerchant = Note(Texts.TradeNoMerchant);
        VBoxContainer barterPage = Ui.VBox(10, _noMerchant, _barter);
        barterPage.Name = Texts.TradeTabBarter;

        // Order: a kind, an item and an amount, for the next visit of a merchant.
        _order = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        var kindNames = new string[OrderKinds.Length];
        for (int k = 0; k < OrderKinds.Length; k++)
        {
            kindNames[k] = Texts.TradeKind(OrderKinds[k]);
        }

        _kind = Ui.Options(kindNames);
        _kind.ItemSelected += index => SelectKind(OrderKinds[(int)index], -1);
        _item = Ui.Options([]);
        _amount = Spin(MaxAmount);
        _amount.Value = 1;
        _price = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        _place = Ui.Button(Texts.TradePlace, PlaceOrder, 160);
        _cancel = Ui.Button(Texts.TradeCancelOrder, CancelOrder, 200);
        _place.FocusMode = Control.FocusModeEnum.None;
        _cancel.FocusMode = Control.FocusModeEnum.None;
        VBoxContainer orderPage = Ui.VBox(
            12,
            _order,
            Ui.HBox(16, Ui.Field(Texts.TradeOrderKind, _kind), Ui.Field(Texts.TradeOrderItem, _item), Ui.Field(Texts.TradeOrderAmount, _amount)),
            _price,
            Note(Texts.TradeOrderNote),
            Ui.HBox(12, _place, _cancel));
        orderPage.Name = Texts.TradeTabOrder;

        _title = Ui.Title(string.Empty);
        _tabs = new TabContainer { CustomMinimumSize = new Vector2(Width, 440) };
        _tabs.AddChild(stockPage);
        _tabs.AddChild(barterPage);
        _tabs.AddChild(orderPage);
        Button close = Ui.Button(Texts.TradeClose, Hide, 120);
        close.FocusMode = Control.FocusModeEnum.None;
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Root = Ui.Window(Ui.VBox(12, _title, _tabs, close));
        Root.Visible = false;
        SelectKind(OfferKind.Goods, -1);
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    /// <summary>The tab shown: 0 stock, 1 barter, 2 order.</summary>
    public int Tab
    {
        get => _tabs.CurrentTab;
        set => _tabs.CurrentTab = value;
    }

    /// <summary>The amount of one offered line to take (for the interface tour).</summary>
    public SpinBox TakeSpin(int line) => _take[line];

    /// <summary>The amount of one good to give (for the interface tour).</summary>
    public SpinBox GiveSpin(int resource) => _give[Array.IndexOf(_goods, resource)];

    /// <summary>The name of something a merchant trades: a good, the seeds of a crop, the saplings of a tree, an animal.</summary>
    public static string ItemName(Simulation simulation, OfferKind kind, int index)
    {
        GameData data = simulation.Data;
        return kind switch
        {
            OfferKind.Goods => Lang.Name(data.Resources[index]),
            OfferKind.Seeds => Texts.TradeSeeds(Lang.Name(data.Resources[data.Config.Farming.Crops[index].ResourceIndex])),
            OfferKind.Saplings => Texts.TradeSaplings(Lang.Name(data.Resources[data.Config.Orchard.Trees[index].ResourceIndex])),
            OfferKind.Animals => Texts.Animals(data.Config.Livestock.Animals[index].Id),
            _ => string.Empty,
        };
    }

    public void Show(EntityId post)
    {
        if (!_simulation.Buildings.Slots.IsAlive(post))
        {
            return;
        }

        _post = post;
        _title.Text = Lang.Name(_simulation.Buildings.DefOf(post.Slot));
        (OfferKind kind, int index, int amount) = _simulation.Trade.OrderAt(post.Slot);
        if (amount > 0)
        {
            SelectKind(kind, index);
        }

        Root.Visible = true;
        Refresh();
    }

    public void Hide()
    {
        Root.Visible = false;
        _post = EntityId.None;
    }

    /// <summary>Re-reads the post and its merchant; cheap enough for a few times a second while open.</summary>
    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        if (!Alive)
        {
            Hide();
            return;
        }

        BuildingStore buildings = _simulation.Buildings;
        TradeSystem trade = _simulation.Trade;
        int post = _post.Slot;
        RefreshStock(buildings, trade, post);
        RefreshBarter(buildings, trade, post);
        RefreshOrder(trade, post);
    }

    private bool Alive => _simulation.Buildings.Slots.IsAlive(_post);

    private void RefreshStock(BuildingStore buildings, TradeSystem trade, int post)
    {
        for (int i = 0; i < _goods.Length; i++)
        {
            int resource = _goods[i];
            int at = buildings.AmountOf(post, resource);
            int target = trade.TargetOf(post, resource);
            int village = buildings.TotalStock(resource);
            if (_shownAt[i] != at)
            {
                _shownAt[i] = at;
                _stockAt[i].Text = Number(at);
            }

            if (_shownTarget[i] != target)
            {
                _shownTarget[i] = target;
                _stockTarget[i].Text = Number(target);
            }

            if (_shownVillage[i] != village)
            {
                _shownVillage[i] = village;
                _stockVillage[i].Text = Number(village);
            }
        }
    }

    private void RefreshBarter(BuildingStore buildings, TradeSystem trade, int post)
    {
        GameData data = _simulation.Data;
        int merchant = trade.MerchantAt(post);
        _noMerchant.Visible = merchant < 0;
        _barter.Visible = merchant >= 0;
        for (int l = 0; l < TradeSystem.MaxOffers; l++)
        {
            OfferKind kind = trade.OfferKindOf(post, l);
            _offerRow[l].Visible = kind != OfferKind.None;
            if (kind == OfferKind.None)
            {
                _take[l].Value = 0;
                continue;
            }

            int index = trade.OfferIndex(post, l);
            int amount = trade.OfferAmount(post, l);
            bool ordered = trade.OfferIsOrder(post, l);
            string detail = Texts.TradeOfferDetail(amount, trade.UnitValue(kind, index, ordered));
            _offerName[l].Text = ItemName(_simulation, kind, index);
            _offerDetail[l].Text = ordered ? detail + " · " + Texts.TradeOrdered : detail;
            _take[l].MaxValue = amount;
        }

        for (int i = 0; i < _goods.Length; i++)
        {
            int resource = _goods[i];
            bool accepted = trade.Buys(post, resource);
            _giveRow[i].Visible = accepted;
            if (!accepted)
            {
                _give[i].Value = 0;
                continue;
            }

            int at = buildings.AmountOf(post, resource);
            _give[i].MaxValue = at;
            _giveDetail[i].Text = Texts.TradeGiveDetail(at, data.Resources[resource].TradeValue);
        }

        if (merchant < 0)
        {
            return;
        }

        int leaves = (int)Math.Max(0, trade.LeavesAt(post) - _simulation.Clock.Tick);
        _merchant.Text = Texts.TradeMerchant(Lang.Name(data.Config.Trade.Merchants[merchant]), Texts.Days(leaves, data.Config.Time.TicksPerDay));

        Barter barter = ReadBarter(post);
        _totals.Text = Texts.TradeTotals(barter.Given, barter.Taken);
        Color color = GameTheme.TextDim;
        bool canTrade = false;
        if (barter.TakeLines.Length == 0)
        {
            _hint.Text = Texts.TradeChooseTake;
        }
        else if (barter.GiveResources.Length == 0)
        {
            _hint.Text = Texts.TradeChooseGive;
        }
        else
        {
            TradeCommands.Refusal? refusal = TradeCommands.Check(_simulation, _post.Slot, _post.Generation, barter.GiveResources, barter.GiveAmounts, barter.TakeLines, barter.TakeAmounts);
            canTrade = refusal is null;
            _hint.Text = refusal is { } reason ? Texts.TradeRefusal(reason) : Texts.TradeReady;
            color = canTrade ? GameTheme.Good : GameTheme.Danger;
        }

        _hint.AddThemeColorOverride("font_color", color);
        _trade.Disabled = !canTrade;
    }

    private void RefreshOrder(TradeSystem trade, int post)
    {
        (OfferKind kind, int index, int amount) = trade.OrderAt(post);
        _order.Text = amount > 0 ? Texts.TradeOrderCurrent(amount, ItemName(_simulation, kind, index)) : Texts.TradeOrderNone;
        _cancel.Disabled = amount == 0;
        bool chosen = _item.ItemCount > 0 && _item.Selected >= 0;
        int wanted = (int)_amount.Value;
        _place.Disabled = !chosen || wanted < 1;
        if (chosen)
        {
            int unit = trade.UnitValue(_orderKind, _orderItems[_item.Selected], ordered: true);
            _price.Text = Texts.TradeOrderPrice(unit, _simulation.Data.Config.Trade.OrderMarkupPercent, unit * wanted);
        }
        else
        {
            _price.Text = string.Empty;
        }
    }

    /// <summary>The barter as the player has set it: what the post gives and what it takes, and their value.</summary>
    private Barter ReadBarter(int post)
    {
        TradeSystem trade = _simulation.Trade;
        GameData data = _simulation.Data;
        int gives = 0;
        for (int i = 0; i < _goods.Length; i++)
        {
            gives += _give[i].Value >= 1 ? 1 : 0;
        }

        int takes = 0;
        for (int l = 0; l < TradeSystem.MaxOffers; l++)
        {
            takes += _take[l].Value >= 1 && trade.OfferKindOf(post, l) != OfferKind.None ? 1 : 0;
        }

        var giveResources = new int[gives];
        var giveAmounts = new int[gives];
        long given = 0;
        int g = 0;
        for (int i = 0; i < _goods.Length && g < gives; i++)
        {
            int amount = (int)_give[i].Value;
            if (amount < 1)
            {
                continue;
            }

            int resource = _goods[i];
            giveResources[g] = resource;
            giveAmounts[g++] = amount;
            given += (long)amount * data.Resources[resource].TradeValue;
        }

        var takeLines = new int[takes];
        var takeAmounts = new int[takes];
        long taken = 0;
        int t = 0;
        for (int l = 0; l < TradeSystem.MaxOffers && t < takes; l++)
        {
            OfferKind kind = trade.OfferKindOf(post, l);
            int amount = (int)_take[l].Value;
            if (amount < 1 || kind == OfferKind.None)
            {
                continue;
            }

            takeLines[t] = l;
            takeAmounts[t++] = amount;
            taken += (long)amount * trade.UnitValue(kind, trade.OfferIndex(post, l), trade.OfferIsOrder(post, l));
        }

        return new Barter(giveResources, giveAmounts, takeLines, takeAmounts, given, taken);
    }

    private void ChangeTarget(int resource, int step)
    {
        if (Alive)
        {
            int target = Math.Clamp(_simulation.Trade.TargetOf(_post.Slot, resource) + step, 0, MaxTarget);
            _simulation.Commands.Enqueue(new SetTradeTargetCommand(_post.Slot, _post.Generation, resource, target));
        }
    }

    private void ExecuteTrade()
    {
        if (!Alive)
        {
            return;
        }

        Barter barter = ReadBarter(_post.Slot);
        if (barter.GiveResources.Length == 0 || barter.TakeLines.Length == 0)
        {
            return;
        }

        _simulation.Commands.Enqueue(new TradeCommand(_post.Slot, _post.Generation, barter.GiveResources, barter.GiveAmounts, barter.TakeLines, barter.TakeAmounts));
        foreach (SpinBox spin in _give)
        {
            spin.Value = 0;
        }

        foreach (SpinBox spin in _take)
        {
            spin.Value = 0;
        }
    }

    private void DismissMerchant()
    {
        if (Alive)
        {
            _simulation.Commands.Enqueue(new DismissMerchantCommand(_post.Slot, _post.Generation));
        }
    }

    /// <summary>Switches the order to another kind and fills its list of items.</summary>
    private void SelectKind(OfferKind kind, int index)
    {
        GameData data = _simulation.Data;
        _orderKind = kind;
        _kind.Selected = Array.IndexOf(OrderKinds, kind);
        int count = kind switch
        {
            OfferKind.Goods => _goods.Length,
            OfferKind.Seeds => data.Config.Farming.Crops.Length,
            OfferKind.Saplings => data.Config.Orchard.Trees.Length,
            _ => data.Config.Livestock.Animals.Length,
        };
        _orderItems = new int[count];
        _item.Clear();
        for (int i = 0; i < count; i++)
        {
            _orderItems[i] = kind == OfferKind.Goods ? _goods[i] : i;
            _item.AddItem(ItemName(_simulation, kind, _orderItems[i]));
        }

        if (count > 0)
        {
            _item.Selected = Math.Max(0, Array.IndexOf(_orderItems, index));
        }

        // Seeds and saplings come one at a time.
        bool single = kind is OfferKind.Seeds or OfferKind.Saplings;
        _amount.MaxValue = single ? 1 : MaxAmount;
        if (single || _amount.Value < 1)
        {
            _amount.Value = 1;
        }
    }

    private void PlaceOrder()
    {
        if (Alive && _item.ItemCount > 0 && _item.Selected >= 0)
        {
            _simulation.Commands.Enqueue(new PlaceOrderCommand(_post.Slot, _post.Generation, _orderKind, _orderItems[_item.Selected], (int)_amount.Value));
        }
    }

    /// <summary>An order of amount 0 takes the order waiting back.</summary>
    private void CancelOrder()
    {
        if (!Alive)
        {
            return;
        }

        (OfferKind kind, int index, int amount) = _simulation.Trade.OrderAt(_post.Slot);
        if (amount > 0)
        {
            _simulation.Commands.Enqueue(new PlaceOrderCommand(_post.Slot, _post.Generation, kind, index, 0));
        }
    }

    private static string Number(int value) => value.ToString(Lang.Culture);

    private static Label Cell(int width, string text, HorizontalAlignment align = HorizontalAlignment.Left, Color? color = null)
    {
        Label label = Ui.Label(text, GameTheme.SmallFontSize + 1, color, align);
        label.CustomMinimumSize = new Vector2(width, 0);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private static Label Detail(int width)
    {
        Label label = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        label.CustomMinimumSize = new Vector2(width, 0);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private static Label Note(string text)
    {
        Label label = Ui.Label(text, GameTheme.SmallFontSize, GameTheme.TextDim);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>An amount box: whole numbers from 0 up to the given maximum.</summary>
    private static SpinBox Spin(int max) => new()
    {
        MinValue = 0,
        MaxValue = max,
        Step = 1,
        Rounded = true,
        CustomMinimumSize = new Vector2(90, GameTheme.ControlHeight),
    };

    private static ScrollContainer ListOf(Control content, int width, int height)
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(width, height), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(content);
        return scroll;
    }

    /// <summary>What the player has set in the barter, and what it is worth on each side.</summary>
    private readonly record struct Barter(int[] GiveResources, int[] GiveAmounts, int[] TakeLines, int[] TakeAmounts, long Given, long Taken);
}
