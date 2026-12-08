using Banished2.Sim;
using Banished2.Sim.Data;
using Banished2.Sim.Progress;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The skill tree window (task 21.8): one tab per root, its paths side by side. Owned
/// nodes are lit, those within reach can be bought, the others are greyed with the
/// reason in the tooltip. Taking a root closes the other for good, so it asks twice.
/// </summary>
public sealed class SkillTreePanel
{
    private const int NodeWidth = 196;
    private const int NodeHeight = 68; // four lines, so the paths side by side stay level

    private readonly Simulation _simulation;
    private readonly Label _tokens;
    private readonly Button[] _buttons;
    private readonly TabContainer _tabs;
    private int _confirming = -1;

    public SkillTreePanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        SkillTree tree = simulation.SkillTree;
        _buttons = new Button[tree.Count];
        _tabs = new TabContainer { CustomMinimumSize = new Vector2((NodeWidth * 4) + 60, 0) };
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex < 0)
            {
                Control page = Branch(i);
                page.Name = Lang.Title(tree.Node(i));
                _tabs.AddChild(page);
            }
        }

        _tokens = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        Label note = Ui.Label(Texts.SkillsNote(tree.PeoplePerToken), GameTheme.SmallFontSize, GameTheme.TextDim);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(NodeWidth * 4, 0);
        Button closeButton = Ui.Button(Texts.SkillsClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Root = Ui.Window(Ui.VBox(8, Ui.Title(Texts.SkillsTitle), note, _tokens, _tabs, closeButton));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    /// <summary>The button of a node (for the interface tour).</summary>
    public Button NodeButton(int node) => _buttons[node];

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        _confirming = -1;
        Refresh();
    }

    public void Hide()
    {
        Root.Visible = false;
        _confirming = -1;
    }

    /// <summary>A node and everything that grows from it: one below the other, forks side by side.</summary>
    private Control Branch(int node)
    {
        VBoxContainer column = Ui.VBox(4, NodeFor(node));
        column.Alignment = BoxContainer.AlignmentMode.Begin;
        var children = new List<int>();
        SkillTree tree = _simulation.SkillTree;
        for (int i = 0; i < tree.Count; i++)
        {
            if (tree.Node(i).ParentIndex == node)
            {
                children.Add(i);
            }
        }

        if (children.Count == 1)
        {
            column.AddChild(Branch(children[0]));
        }
        else if (children.Count > 1)
        {
            HBoxContainer row = Ui.HBox(8);
            row.Alignment = BoxContainer.AlignmentMode.Center;
            foreach (int child in children)
            {
                row.AddChild(Branch(child));
            }

            column.AddChild(row);
        }

        return column;
    }

    private Button NodeFor(int node)
    {
        Button button = Ui.Button(string.Empty, () => Press(node), NodeWidth);
        button.CustomMinimumSize = new Vector2(NodeWidth, NodeHeight);
        button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        button.FocusMode = Control.FocusModeEnum.None;
        button.ToggleMode = true;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        button.AddThemeColorOverride("font_disabled_color", GameTheme.TextDim with { A = 0.85f }); // still to be read
        _buttons[node] = button;
        return button;
    }

    private void Press(int node)
    {
        SkillTree tree = _simulation.SkillTree;
        if (tree.CanBuy(node) != SkillBuyResult.Ok)
        {
            Refresh();
            return;
        }

        if (tree.Node(node).ParentIndex < 0 && _confirming != node)
        {
            _confirming = node;
            Refresh();
            return;
        }

        _confirming = -1;
        _simulation.Commands.Enqueue(new BuySkillCommand(node));
        Refresh();
    }

    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        SkillTree tree = _simulation.SkillTree;
        _tokens.Text = Texts.SkillsTokens(tree.TokensFree, tree.PeopleForNextToken, _simulation.Villagers.Store.Slots.Count);
        for (int i = 0; i < _buttons.Length; i++)
        {
            SkillNodeDef def = tree.Node(i);
            SkillBuyResult state = tree.CanBuy(i);
            bool owned = state == SkillBuyResult.Owned;
            string title = def.Title.Length > 0 ? Lang.Title(def) + "\n" : string.Empty;
            string foot = owned ? "✓" : i == _confirming ? Texts.SkillsConfirm : Texts.SkillsCost(def.Cost);
            _buttons[i].Text = title + Lang.Name(def) + "\n" + foot;
            _buttons[i].SetPressedNoSignal(owned);

            // Owned nodes stay lit (not disabled); what cannot be bought is greyed.
            _buttons[i].Disabled = !owned && state != SkillBuyResult.Ok;
            _buttons[i].TooltipText = owned || state == SkillBuyResult.Ok ? string.Empty : Texts.SkillsReason(state);
        }
    }
}
