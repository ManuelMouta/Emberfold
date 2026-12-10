using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.Progress;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The skill tree window (task 21.8). A tab for each root, its paths drawn as a tree of
/// cards joined by lines (gold where owned) in a scrolling area; a header with the tokens;
/// and a details pane for the card chosen (with the ⓘ or a click on the card), from which
/// it is bought. Taking a root closes the other for good, so that asks twice.
/// </summary>
public sealed class SkillTreePanel
{
    private const int CardWidth = 204;
    private const int CardHeight = 92; // three lines of effect: nothing cut in either language
    private const int ColumnWidth = 218;
    private const int RowHeight = 116;
    private const int DetailsWidth = 290;

    private readonly Simulation _simulation;
    private readonly Label _tokens;
    private readonly Label _next;
    private readonly ProgressBar _progress;
    private readonly TabContainer _tabs;
    private readonly PanelContainer[] _cards;
    private readonly SkillIcon[] _icons;
    private readonly Label[] _titles;
    private readonly Label[] _effects;
    private readonly Label[] _costs;
    private readonly Button[] _info;
    private readonly List<ScrollContainer> _scrolls = [];
    private readonly List<SkillTreeCanvas> _canvases = [];

    private readonly SkillIcon _detailIcon;
    private readonly Label _detailTitle;
    private readonly Label _detailLevel;
    private readonly Label _detailText;
    private readonly Label _detailEffect;
    private readonly Label _detailState;
    private readonly Label _detailPairs;
    private readonly Button _buy;
    private readonly Control _detail;
    private readonly Label _detailEmpty;

    private int _selected = -1;
    private int _confirming = -1;
    private int _drawn = int.MinValue;

    public SkillTreePanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        SkillTree tree = simulation.SkillTree;
        _cards = new PanelContainer[tree.Count];
        _icons = new SkillIcon[tree.Count];
        _titles = new Label[tree.Count];
        _effects = new Label[tree.Count];
        _costs = new Label[tree.Count];
        _info = new Button[tree.Count];

        _tabs = new TabContainer();
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex < 0)
            {
                _tabs.AddChild(Page(i));
            }
        }

        // Tokens: free, spent and earned, and how far the next one is.
        _tokens = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        _next = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        _progress = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(220, 8), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        HBoxContainer header = Ui.HBox(18, _tokens, Ui.HBox(10, _progress, _next));

        // Details of the card chosen.
        _detailIcon = new SkillIcon(72);
        _detailTitle = Ui.Label(string.Empty, GameTheme.FontSize + 2, GameTheme.Accent);
        _detailTitle.AddThemeFontOverride("font", GameTheme.HeadingFont);
        _detailLevel = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        _detailText = Wrapped(GameTheme.SmallFontSize + 1, GameTheme.Text);
        _detailEffect = Wrapped(GameTheme.SmallFontSize, GameTheme.Good);
        _detailState = Wrapped(GameTheme.SmallFontSize, GameTheme.TextDim);
        _detailPairs = Wrapped(GameTheme.SmallFontSize, GameTheme.Good);
        _buy = Ui.Button(string.Empty, Buy, 0);
        _buy.FocusMode = Control.FocusModeEnum.None;
        _detail = Ui.VBox(8, Centre(_detailIcon), _detailTitle, _detailLevel, new HSeparator(), _detailText, _detailEffect, _detailPairs, _detailState, Ui.Spacer(4, expand: true), _buy);
        _detailEmpty = Wrapped(GameTheme.SmallFontSize, GameTheme.TextDim);
        _detailEmpty.Text = Texts.SkillsPick;
        PanelContainer details = Ui.Panel(Ui.VBox(0, _detail, _detailEmpty), DetailsStyle());
        details.CustomMinimumSize = new Vector2(DetailsWidth, 0);

        Label note = Wrapped(GameTheme.SmallFontSize, GameTheme.TextDim);
        note.Text = Texts.SkillsNote(tree.PeoplePerToken);
        Button closeButton = Ui.Button(Texts.SkillsClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        HBoxContainer body = Ui.HBox(14, _tabs, details);
        Root = Ui.Window(Ui.VBox(10, Ui.Title(Texts.SkillsTitle), note, header, body, closeButton));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    /// <summary>The ⓘ of a card (for the interface tour).</summary>
    public Button InfoButton(int node) => _info[node];

    /// <summary>The buy button of the details pane (for the interface tour).</summary>
    public Button BuyButton => _buy;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        _confirming = -1;
        _drawn = int.MinValue;
        if (Root.Visible)
        {
            ShowChosenBranch();
        }

        Refresh();
    }

    public void Hide()
    {
        Root.Visible = false;
        _confirming = -1;
    }

    /// <summary>One root's tree, in a scrolling area.</summary>
    private ScrollContainer Page(int root)
    {
        SkillTree tree = _simulation.SkillTree;
        var nodes = new List<int>();
        Collect(root, nodes);

        // Leaves take a column each, left to right; a parent sits over the middle of its children.
        var x = new Dictionary<int, float>();
        int leaves = 0;
        Place(root, x, ref leaves);
        int levels = 0;
        foreach (int node in nodes)
        {
            levels = Math.Max(levels, tree.Node(node).Level);
        }

        var canvas = new SkillTreeCanvas(c => DrawLinks(c, nodes))
        {
            CustomMinimumSize = new Vector2(leaves * ColumnWidth, (levels * RowHeight) - (RowHeight - CardHeight) + 8),
        };
        foreach (int node in nodes)
        {
            PanelContainer card = Card(node);
            card.Position = new Vector2(x[node], (tree.Node(node).Level - 1) * RowHeight);
            canvas.AddChild(card);
        }

        var scroll = new ScrollContainer { Name = Lang.Title(tree.Node(root)), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(canvas);
        _scrolls.Add(scroll);
        _canvases.Add(canvas);
        return scroll;
    }

    private void Collect(int node, List<int> into)
    {
        into.Add(node);
        SkillTree tree = _simulation.SkillTree;
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex == node)
            {
                Collect(i, into);
            }
        }
    }

    private float Place(int node, Dictionary<int, float> x, ref int leaves)
    {
        SkillTree tree = _simulation.SkillTree;
        float sum = 0f;
        int children = 0;
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex == node)
            {
                sum += Place(i, x, ref leaves);
                children++;
            }
        }

        float left = children == 0 ? (leaves++ * ColumnWidth) + ((ColumnWidth - CardWidth) / 2f) : sum / children;
        x[node] = left;
        return left;
    }

    private PanelContainer Card(int node)
    {
        SkillNodeDef def = _simulation.SkillTree.Content(node); // this game's skill at this place
        _icons[node] = new SkillIcon(40);
        _titles[node] = Ui.Label(Lang.Skill(def), GameTheme.SmallFontSize);
        _titles[node].TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _titles[node].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _titles[node].CustomMinimumSize = new Vector2(CardWidth - 104, 0);
        _effects[node] = Ui.Label(Lang.Name(def), GameTheme.SmallFontSize - 2, GameTheme.TextDim);
        _effects[node].AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _effects[node].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _effects[node].CustomMinimumSize = new Vector2(CardWidth - 104, 0);
        _effects[node].MaxLinesVisible = 3;
        _costs[node] = Ui.Label(string.Empty, GameTheme.SmallFontSize - 2, GameTheme.Accent);
        _info[node] = Ui.Button("i", () => Select(node), 22);
        _info[node].CustomMinimumSize = new Vector2(22, 22);
        _info[node].FocusMode = Control.FocusModeEnum.None;
        _info[node].TooltipText = Texts.SkillsInfo;
        _info[node].AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 2);
        foreach (string state in (ReadOnlySpan<string>)["normal", "hover", "pressed"])
        {
            var round = new StyleBoxFlat { BgColor = state == "hover" ? GameTheme.Accent with { A = 0.35f } : new Color(0f, 0f, 0f, 0.25f), BorderColor = GameTheme.Border };
            round.SetCornerRadiusAll(11);
            round.SetBorderWidthAll(1);
            _info[node].AddThemeStyleboxOverride(state, round);
        }

        // Title and ⓘ on top; what it does below, with the price at the right.
        _costs[node].SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
        HBoxContainer top = Ui.HBox(4, _titles[node], _info[node]);
        HBoxContainer bottom = Ui.HBox(4, _effects[node], _costs[node]);
        VBoxContainer text = Ui.VBox(1, top, bottom);
        text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        HBoxContainer row = Ui.HBox(10, Centre(_icons[node]), text);
        var card = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, CardHeight), Size = new Vector2(CardWidth, CardHeight), MouseFilter = Control.MouseFilterEnum.Stop };
        card.AddChild(row);
        card.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                Select(node);
            }
        };
        _cards[node] = card;
        return card;
    }

    private void Select(int node)
    {
        _selected = node;
        _confirming = -1;
        _drawn = int.MinValue;
        Refresh();
    }

    private void Buy()
    {
        if (_selected < 0)
        {
            return;
        }

        SkillTree tree = _simulation.SkillTree;
        if (tree.CanBuy(_selected) != SkillBuyResult.Ok)
        {
            return;
        }

        // A root closes the other branch for good: it takes a second press.
        if (tree.Node(_selected).ParentIndex < 0 && _confirming != _selected)
        {
            _confirming = _selected;
            _drawn = int.MinValue;
            Refresh();
            return;
        }

        _confirming = -1;
        _simulation.Commands.Enqueue(new BuySkillCommand(_selected));
        _drawn = int.MinValue;
    }

    /// <summary>Opens on the branch taken, if any.</summary>
    private void ShowChosenBranch()
    {
        SkillTree tree = _simulation.SkillTree;
        int tab = 0;
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex < 0)
            {
                if (tree.IsOwned(i))
                {
                    _tabs.CurrentTab = tab;
                }

                tab++;
            }
        }
    }

    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        SkillTree tree = _simulation.SkillTree;
        int people = _simulation.Villagers.Store.Slots.Count;
        int next = tree.PeopleForNextToken;
        int previous = next - tree.PeoplePerToken;
        int pairs = 0;
        for (int c = 0; c < tree.ComboCount; c++)
        {
            pairs += tree.ComboActive(c) ? 1 : 0;
        }

        _tokens.Text = Texts.SkillsTokens(tree.TokensFree, tree.TokensSpent, tree.TokensEarned) + " · " + Texts.SkillsPairsActive(pairs);
        _next.Text = Texts.SkillsNext(next, people);
        _progress.MaxValue = tree.PeoplePerToken;
        _progress.Value = Math.Clamp(Math.Max(people, previous) - previous, 0, tree.PeoplePerToken);

        // The scrolling area is as tall as the tree, or the room left on the screen.
        float room = Root.GetViewportRect().Size.Y - 330f;
        for (int i = 0; i < _scrolls.Count; i++)
        {
            float wanted = _canvases[i].CustomMinimumSize.Y;
            _scrolls[i].CustomMinimumSize = new Vector2(_canvases[i].CustomMinimumSize.X + 16f, Math.Clamp(wanted, 220f, Math.Max(220f, room)));
        }

        // Redrawn only when what is owned, the tokens or the choice change.
        int signature = (tree.TokensFree * 131) + (_selected * 7) + (_confirming * 3);
        for (int i = 0; i < tree.Count; i++)
        {
            signature = (signature * 31) + (tree.IsOwned(i) ? 1 : 0);
        }

        if (signature == _drawn)
        {
            return;
        }

        _drawn = signature;
        for (int i = 0; i < tree.Count; i++)
        {
            DrawCard(i, tree.CanBuy(i));
        }

        foreach (SkillTreeCanvas canvas in _canvases)
        {
            canvas.QueueRedraw();
        }

        RefreshDetails();
        Root.ResetSize();
    }

    private void DrawCard(int node, SkillBuyResult state)
    {
        SkillNodeDef def = _simulation.SkillTree.Content(node);
        bool owned = state == SkillBuyResult.Owned;
        bool open = state == SkillBuyResult.Ok;
        bool closed = state == SkillBuyResult.OtherBranch;
        Color background = owned ? new Color(0.30f, 0.23f, 0.12f, 0.98f) : open ? GameTheme.BackgroundLight : new Color(0.10f, 0.09f, 0.075f, 0.95f);
        bool partner = PairsWithSelected(node);
        Color border = node == _selected ? GameTheme.Accent : partner ? GameTheme.Good : owned ? GameTheme.Accent with { A = 0.8f } : open ? GameTheme.Text with { A = 0.55f } : GameTheme.Border with { A = 0.4f };
        var style = new StyleBoxFlat { BgColor = background, BorderColor = border, ContentMarginLeft = 10, ContentMarginRight = 8, ContentMarginTop = 7, ContentMarginBottom = 7 };
        style.SetCornerRadiusAll(10);
        style.SetBorderWidthAll(node == _selected || partner ? 3 : owned || open ? 2 : 1);
        if (open)
        {
            style.ShadowColor = GameTheme.Accent with { A = 0.25f };
            style.ShadowSize = 6;
        }

        _cards[node].AddThemeStyleboxOverride("panel", style);
        _cards[node].Modulate = closed ? new Color(1f, 1f, 1f, 0.45f) : Colors.White;
        Color ink = owned ? new Color(0.16f, 0.11f, 0.05f) : open ? GameTheme.Text : GameTheme.TextDim;
        Color badge = owned ? GameTheme.Accent : open ? new Color(0.22f, 0.19f, 0.14f) : new Color(0.14f, 0.13f, 0.11f);
        _icons[node].Set(def.Icon, ink, badge, owned ? GameTheme.Accent : GameTheme.Border with { A = open ? 0.9f : 0.5f });
        _titles[node].AddThemeColorOverride("font_color", owned ? GameTheme.Accent : open ? GameTheme.Text : GameTheme.TextDim);
        _costs[node].Text = owned ? "✓" : Texts.SkillsCostShort(_simulation.SkillTree.Node(node).Cost);
        _costs[node].AddThemeColorOverride("font_color", owned ? GameTheme.Good : open ? GameTheme.Accent : GameTheme.TextDim);
    }

    private void RefreshDetails()
    {
        _detail.Visible = _selected >= 0;
        _detailEmpty.Visible = _selected < 0;
        if (_selected < 0)
        {
            return;
        }

        SkillTree tree = _simulation.SkillTree;
        SkillNodeDef place = tree.Node(_selected);
        SkillNodeDef def = tree.Content(_selected);
        SkillBuyResult state = tree.CanBuy(_selected);
        int root = tree.RootOf(_selected);

        bool owned = state == SkillBuyResult.Owned;
        _detailIcon.Set(def.Icon, owned ? new Color(0.16f, 0.11f, 0.05f) : GameTheme.Text, owned ? GameTheme.Accent : new Color(0.22f, 0.19f, 0.14f), GameTheme.Accent);
        _detailTitle.Text = Lang.Skill(def);
        _detailLevel.Text = Texts.SkillsLevel(place.Level, Lang.Title(tree.Node(root)));
        _detailText.Text = Lang.Description(def);
        _detailEffect.Text = Texts.SkillsEffect(Lang.Name(def));
        _detailState.Text = owned ? Texts.SkillsOwned : state == SkillBuyResult.Ok ? Texts.SkillsAvailable(place.Cost, tree.TokensFree) : Texts.SkillsReason(state);
        _detailState.AddThemeColorOverride("font_color", owned ? GameTheme.Good : state == SkillBuyResult.Ok ? GameTheme.Text : GameTheme.Danger);
        _detailPairs.Text = PairsOf(_selected);
        _detailPairs.Visible = _detailPairs.Text.Length > 0;
        _buy.Visible = !owned;
        _buy.Disabled = state != SkillBuyResult.Ok;
        _buy.Text = _confirming == _selected ? Texts.SkillsConfirm : Texts.SkillsBuy(place.Cost);
    }

    private bool PairsWithSelected(int node)
    {
        SkillTree tree = _simulation.SkillTree;
        if (_selected < 0)
        {
            return false;
        }

        for (int c = 0; c < tree.ComboCount; c++)
        {
            SkillComboDef combo = tree.Combo(c);
            int first = tree.PlaceOf(combo.FirstIndex);
            int second = tree.PlaceOf(combo.SecondIndex);
            if ((first == _selected && second == node) || (second == _selected && first == node))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The pairs of the skill at a place: with what, for what, and whether one path holds both.</summary>
    private string PairsOf(int node)
    {
        SkillTree tree = _simulation.SkillTree;
        var text = new System.Text.StringBuilder();
        for (int c = 0; c < tree.ComboCount; c++)
        {
            SkillComboDef combo = tree.Combo(c);
            int first = tree.PlaceOf(combo.FirstIndex);
            int second = tree.PlaceOf(combo.SecondIndex);
            if (first != node && second != node)
            {
                continue;
            }

            int other = first == node ? second : first;
            string where = tree.ComboActive(c) ? Texts.SkillsPairOn : tree.OnOnePath(first, second) ? Texts.SkillsPairSamePath : Texts.SkillsPairOtherPath;
            text.Append(text.Length > 0 ? "\n" : string.Empty)
                .Append(Texts.SkillsPair(Lang.Name(combo), Lang.Skill(tree.Content(other)), Lang.Text(combo), where));
        }

        return text.ToString();
    }

    /// <summary>The lines from each card to the ones that grow from it: gold where both are owned.</summary>
    private void DrawLinks(SkillTreeCanvas canvas, List<int> nodes)
    {
        SkillTree tree = _simulation.SkillTree;
        foreach (int node in nodes)
        {
            int parent = tree.Node(node).ParentIndex;
            if (parent < 0)
            {
                continue;
            }

            Vector2 from = _cards[parent].Position + new Vector2(CardWidth / 2f, CardHeight);
            Vector2 to = _cards[node].Position + new Vector2(CardWidth / 2f, 0f);
            bool lit = tree.IsOwned(node);
            Color colour = lit ? GameTheme.Accent : tree.CanBuy(node) == SkillBuyResult.Ok ? GameTheme.Text with { A = 0.5f } : GameTheme.Border with { A = 0.45f };
            float width = lit ? 3f : 2f;
            float middle = from.Y + ((to.Y - from.Y) / 2f);
            canvas.DrawLine(from, new Vector2(from.X, middle), colour, width, true);
            canvas.DrawLine(new Vector2(from.X, middle), new Vector2(to.X, middle), colour, width, true);
            canvas.DrawLine(new Vector2(to.X, middle), to, colour, width, true);
        }
    }

    private static Label Wrapped(int size, Color colour)
    {
        Label label = Ui.Label(string.Empty, size, colour);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(DetailsWidth - 36, 0);
        return label;
    }

    private static CenterContainer Centre(Control content)
    {
        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.AddChild(content);
        return centre;
    }

    private static StyleBoxFlat DetailsStyle()
    {
        StyleBoxFlat style = GameTheme.PanelStyle(new Color(0f, 0f, 0f, 0.22f), 16);
        style.ShadowSize = 0;
        style.BorderColor = GameTheme.Border with { A = 0.35f };
        return style;
    }
}

/// <summary>The area a root's cards sit on; it draws the lines under them.</summary>
public partial class SkillTreeCanvas : Control
{
    private readonly Action<SkillTreeCanvas> _draw = _ => { };

    public SkillTreeCanvas()
    {
    }

    public SkillTreeCanvas(Action<SkillTreeCanvas> draw) => _draw = draw;

    public override void _Draw() => _draw(this);
}
