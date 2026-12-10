using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>
/// The three difficulty levels as a contract (task 16.1, redone in 18.4). Players of
/// two kinds play thirty villages on each level for twelve years. The expert is the
/// whole reference plan. The average one does the basics and what the help and the
/// warnings ask (a blacksmith, worn-out fields left fallow), with no food planning or
/// variety, no cloth or health buildings and no firewood foresight; the user chose
/// this definition. What the user asked for:
/// <list type="bullet">
/// <item>Easy: a village is easy to keep, even for the average player.</item>
/// <item>Medium: harder; it takes good decisions and management.</item>
/// <item>Hard: harder still (the expert fails now and then, the average player more).</item>
/// </list>
/// The numbers are bands around what 180 villages per case gave (seeds 1-60, 101-160
/// and 201-260), wide enough for the spread between groups of thirty (doc 05, D45);
/// only relations that held in all six such groups are asserted. A collapse is a village that ends with less than
/// half its peak population. Disasters are off (their own option, less frequent on the easier
/// levels since task 18.5); food spoilage is on, as in the new-game screen.
/// </summary>
public class DifficultyBalanceTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;
    private const int Seeds = 30;
    private const int Years = 12;

    private sealed record Cell(double MeanPopulation, double CollapsedPercent);

    [Fact]
    public void TheThreeDifficultiesGetHarderAndTheBetterPlayerDoesBetter()
    {
        string[] levels = ["easy", "medium", "hard"];
        BotSkill[] skills = [BotSkill.Expert, BotSkill.Average];
        var runs = new List<(string Level, BotSkill Skill, ulong Seed)>();
        foreach (string level in levels)
        {
            foreach (BotSkill skill in skills)
            {
                for (ulong seed = 1; seed <= Seeds; seed++)
                {
                    runs.Add((level, skill, seed));
                }
            }
        }

        var results = new (int Final, int Peak)[runs.Count];
        Parallel.For(0, runs.Count, i => results[i] = Play(runs[i].Level, runs[i].Skill, runs[i].Seed));

        var table = new Dictionary<(string, BotSkill), Cell>();
        foreach (string level in levels)
        {
            foreach (BotSkill skill in skills)
            {
                double population = 0;
                int collapsed = 0;
                for (int i = 0; i < runs.Count; i++)
                {
                    if (runs[i].Level == level && runs[i].Skill == skill)
                    {
                        population += results[i].Final;
                        collapsed += results[i].Final * 2 < results[i].Peak ? 1 : 0;
                    }
                }

                var cell = new Cell(population / Seeds, 100.0 * collapsed / Seeds);
                table[(level, skill)] = cell;
                output.WriteLine($"{level,-6} {skill,-8} mean population {cell.MeanPopulation,5:0.0}, collapsed {cell.CollapsedPercent,3:0}%");
            }
        }

        Cell Get(string level, BotSkill skill) => table[(level, skill)];

        // Each level is harder than the one before, for the expert and for the average player.
        foreach (BotSkill skill in skills)
        {
            Assert.True(Get("easy", skill).MeanPopulation > Get("medium", skill).MeanPopulation, $"{skill}: easy bigger than medium");
            Assert.True(Get("medium", skill).MeanPopulation > Get("hard", skill).MeanPopulation + 5, $"{skill}: medium bigger than hard");
            Assert.True(Get("medium", skill).CollapsedPercent < Get("hard", skill).CollapsedPercent, $"{skill}: hard collapses more than medium");
        }

        // Easy against Medium in collapses holds for the expert in every group of thirty; for the average
        // player both are rare enough to cross over (over 180: 2% against 11%), so size tells them apart.
        Assert.True(Get("easy", BotSkill.Expert).CollapsedPercent <= Get("medium", BotSkill.Expert).CollapsedPercent, "Expert: easy collapses no more than medium");

        // The expert does better than the average player. On Medium and Hard that is asserted by
        // the size of the village only: in collapses, groups of thirty go either way (over 180:
        // 8% against 11% on Medium, 32% against 41% on Hard; a bigger village has further to fall).
        foreach (string level in levels)
        {
            Assert.True(Get(level, BotSkill.Expert).MeanPopulation > Get(level, BotSkill.Average).MeanPopulation, $"{level}: expert bigger than average");
        }

        Assert.True(Get("easy", BotSkill.Expert).CollapsedPercent <= Get("easy", BotSkill.Average).CollapsedPercent, "easy: expert collapses no more than average");

        // Easy: kept without trouble, even by the average player (measured 1% and 2%).
        Assert.InRange(Get("easy", BotSkill.Expert).CollapsedPercent, 0, 7);
        Assert.InRange(Get("easy", BotSkill.Average).CollapsedPercent, 0, 12);
        Assert.True(Get("easy", BotSkill.Expert).MeanPopulation >= 100, "easy: the expert's village grows");

        // Medium: it takes decisions (measured 8% and 11%; groups of thirty run from none to 20%).
        Assert.InRange(Get("medium", BotSkill.Expert).CollapsedPercent, 0, 20);
        Assert.InRange(Get("medium", BotSkill.Average).CollapsedPercent, 0, 30);

        // Hard: harder still (measured 32% and 41%).
        Assert.InRange(Get("hard", BotSkill.Expert).CollapsedPercent, 12, 55);
        Assert.InRange(Get("hard", BotSkill.Average).CollapsedPercent, 18, 62);
        Assert.True(Get("hard", BotSkill.Expert).MeanPopulation <= 85, "hard: even the expert's village stays well below medium's");
    }

    /// <summary>Plays one village; returns its population at the end and at its peak.</summary>
    private static (int Final, int Peak) Play(string level, BotSkill skill, ulong seed)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 256, 256), "fair", level, "Teste", false, true));
        var bot = new ReferenceBot(skill);
        int peak = 0;
        for (int i = 0; i <= Years * TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            simulation.Events.Clear();
            if (i % 100 == 0)
            {
                peak = Math.Max(peak, simulation.Villagers.Store.Slots.Count);
            }
        }

        return (simulation.Villagers.Store.Slots.Count, peak);
    }
}
