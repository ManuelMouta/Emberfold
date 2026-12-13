using System.Text;
using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The panel of the selected person (task 22.3): who they are and what they are doing,
/// the figures that matter most as bars, and the rest as text under them.
/// </summary>
public sealed class VillagerPanel
{
    private const float NameWidth = 128f;

    private readonly Simulation _simulation;
    private readonly Label _name;
    private readonly Label _doing;
    private readonly Label _details;
    private readonly StatBar _fullness = new(Texts.BarFullness, NameWidth);
    private readonly StatBar _warmth = new(Texts.BarWarmth, NameWidth);
    private readonly StatBar _health = new(Texts.BarHealth, NameWidth);
    private readonly StatBar _happiness = new(Texts.BarHappiness, NameWidth);
    private readonly StatBar _skill = new(Texts.BarSkill, NameWidth);
    private readonly StatBar _tool = new(Texts.BarTool, NameWidth);
    private readonly StatBar _coat = new(Texts.BarCoat, NameWidth);

    public VillagerPanel(Simulation simulation)
    {
        _simulation = simulation;
        _name = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        _doing = Note(GameTheme.Text);
        _details = Note(GameTheme.TextDim);
        var line = new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore };
        Root = Ui.PassivePanel(Ui.VBox(
            6,
            _name,
            _doing,
            Ui.VBox(2, _fullness.Root, _warmth.Root, _health.Root, _happiness.Root),
            line,
            Ui.VBox(2, _skill.Root, _tool.Root, _coat.Root),
            _details));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    /// <summary>The bars of the needs, for the interface tour: fullness, warmth, health and happiness.</summary>
    public IReadOnlyList<StatBar> NeedBars => [_fullness, _warmth, _health, _happiness];

    public void Hide() => Root.Visible = false;

    public void Show(int slot)
    {
        Simulation sim = _simulation;
        VillagerSystem villagers = sim.Villagers;
        VillagerStore store = villagers.Store;
        NeedsConfig needs = sim.Data.Config.Needs;
        bool female = store.Sex[slot] == Sex.Female;
        int age = villagers.AgeOf(slot);
        bool working = villagers.IsWorkingAdult(slot);

        _name.Text = Texts.VillagerHeader(villagers.NameOf(slot), age, Texts.Stage(villagers.StageOf(slot), store.Sex[slot]));
        string occupation = working ? Texts.Profession(store.Profession[slot])
            : villagers.IsPupil(slot) ? Texts.Pupil(female)
            : age < sim.Data.Config.Population.AdultAge ? Texts.NotWorkingYet : Texts.Retired(female);
        string carrying = store.CarryAmount[slot] > 0
            ? " · " + Texts.Carrying(store.CarryAmount[slot], Lang.Name(sim.Data.Resources[store.CarryResource[slot]]))
            : string.Empty;
        // A grown labourer with nothing to do is free, not out of work (task 24.4).
        Activity activity = villagers.ActivityOf(slot);
        string doing = activity == Activity.Idle && working && store.Profession[slot] == Profession.Laborer ? Texts.Free : Texts.Activity(activity);
        _doing.Text = occupation + "\n" + doing + carrying;

        // The colours change where the villager itself starts to do something about it.
        _fullness.Set(Percent(store.Fullness[slot], needs.MaxFullness), Percent(needs.HungryAt, needs.MaxFullness), Percent(needs.StarvingAt, needs.MaxFullness));
        _warmth.Set(Percent(store.Warmth[slot], needs.MaxWarmth), Percent(needs.ColdAt, needs.MaxWarmth), Percent(needs.FreezingAt, needs.MaxWarmth));
        _health.Set(Percent(store.Health[slot], needs.MaxHealth), GoodHealth, FairHealth);
        int happiness = store.Happiness[slot];
        _happiness.Set(happiness, sim.Data.Config.Happiness.ContentFrom, FairHappiness, Texts.Trend(happiness, villagers.TargetHappiness(slot, sim.Clock.Tick)));

        _skill.Root.Visible = working;
        if (working)
        {
            _skill.Set(villagers.SkillOf(slot, store.Profession[slot]), GoodSkill, 0);
        }

        // What a full tool or coat lasts is longer with the skills of task 21.8.
        int toolLife = FullLife(store.ToolWear[slot], sim.Data.Config.Villagers.ToolDurabilityTicks, SkillEffect.ToolLife);
        _tool.Root.Visible = working;
        _tool.Set(Percent(store.ToolWear[slot], toolLife), GoodWear, FairWear, store.ToolWear[slot] > 0 ? null : Texts.BarNone);
        ResourceDef? coat = store.Coat[slot] < 0 ? null : sim.Data.Resources[store.Coat[slot]];
        _coat.Rename(coat is null ? Texts.BarCoat : Texts.CoatName(coat.Id));
        _coat.Set(
            coat is null ? 0 : Percent(store.CoatWear[slot], FullLife(store.CoatWear[slot], coat.CoatDurabilityTicks, SkillEffect.CoatLife)),
            GoodWear,
            FairWear,
            coat is null ? Texts.BarNone : null);

        _details.Text = Details(slot, female, working);
        Root.Visible = true;
    }

    // Where the bars without a rule of their own turn green and red.
    private const int GoodHealth = 70;
    private const int FairHealth = 40;
    private const int FairHappiness = 25;
    private const int GoodSkill = 50;
    private const int GoodWear = 30;
    private const int FairWear = 10;

    private string Details(int slot, bool female, bool working)
    {
        Simulation sim = _simulation;
        VillagerSystem villagers = sim.Villagers;
        VillagerStore store = villagers.Store;
        var text = new StringBuilder();
        if (villagers.DiseaseOf(slot) is int illness && illness >= 0)
        {
            text.Append(Texts.Illness(
                Lang.Name(sim.Data.Config.Disease.Diseases[illness]),
                (int)Math.Max(0, (store.SickUntil[slot] - sim.Clock.Tick) / sim.Data.Config.Time.TicksPerDay),
                villagers.InHospital(slot))).Append('\n');
        }

        string mood = Texts.Mood(
            villagers.IsContent(slot),
            store.GriefUntil[slot] > sim.Clock.Tick,
            store.JoyUntil[slot] > sim.Clock.Tick,
            villagers.EyesoreNearHome(slot));
        text.Append(mood).Append('\n');
        AppendUnmet(text, slot);
        int spouse = villagers.SpouseOf(slot);
        text.Append(spouse >= 0 ? Texts.Married(female, villagers.NameOf(spouse)) : Texts.Single(female));
        text.Append(villagers.IsExpecting(slot) ? " · " + Texts.Expecting : string.Empty);
        text.Append(" · ").Append(Texts.HomeState(villagers.HomeOf(slot) >= 0)).Append('\n');
        text.Append(Texts.Diet(villagers.DietGroupsOf(slot), villagers.HealthCapOf(slot) * 100 / sim.Data.Config.Needs.MaxHealth)).Append('\n');
        text.Append(Texts.Schooling(villagers.SchoolingOf(slot), villagers.IsPupil(slot)));
        text.Append(working ? " · " + Texts.Productivity(villagers.ProductivityPercent(slot)) : string.Empty).Append('\n');
        text.Append(BestSkills(slot)).Append('\n').Append(Texts.FollowHint);
        return text.ToString();
    }

    /// <summary>The demands in force that this villager lacks, as a line; nothing when none.</summary>
    private void AppendUnmet(StringBuilder text, int slot)
    {
        VillagerSystem villagers = _simulation.Villagers;
        if (!villagers.HasDemands(slot))
        {
            return;
        }

        var lacking = new StringBuilder();
        for (int d = 0; d < villagers.DemandCount; d++)
        {
            if (villagers.DemandActive(d) && !villagers.DemandMet(slot, d))
            {
                lacking.Append(lacking.Length > 0 ? ", " : string.Empty).Append(Lang.Name(villagers.Demand(d)).ToLowerInvariant());
            }
        }

        if (lacking.Length > 0)
        {
            text.Append(Texts.VillagerUnmet(lacking.ToString())).Append('\n');
        }
    }

    /// <summary>The villager's three best skills, as "Lenhador 72 · Agricultor 60 · ...".</summary>
    private string BestSkills(int slot)
    {
        VillagerSystem villagers = _simulation.Villagers;
        var skills = new List<(int Skill, Profession Profession)>();
        for (int p = 0; p < VillagerStore.ProfessionKinds; p++)
        {
            var profession = (Profession)p;
            if (profession != Profession.Forester || villagers.SkillOf(slot, profession) > 0)
            {
                skills.Add((villagers.SkillOf(slot, profession), profession));
            }
        }

        skills.Sort((a, b) => b.Skill != a.Skill ? b.Skill.CompareTo(a.Skill) : a.Profession.CompareTo(b.Profession));
        return Texts.BestAt(string.Join(" · ", skills.Take(3).Select(s => $"{Texts.Profession(s.Profession)} {s.Skill}")));
    }

    /// <summary>What a full coat or tool lasts: the longer life of task 21.8 for one that has it.</summary>
    private int FullLife(int left, int plain, SkillEffect effect) =>
        left > plain ? plain * (100 + _simulation.SkillTree.Of(effect)) / 100 : plain;

    private static int Percent(int value, int max) => max <= 0 ? 0 : (int)Math.Clamp(value * 100L / max, 0, 100);

    private static Label Note(Color colour)
    {
        Label label = Ui.Label(string.Empty, GameTheme.SmallFontSize, colour);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(BuildingPanel.Width, 0);
        return label;
    }
}
