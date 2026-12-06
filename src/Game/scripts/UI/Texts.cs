using Banished2.Sim.Climate;
using Banished2.Sim.World;

namespace Banished2.Game.UI;

/// <summary>Display texts in Portuguese. One place, so a translation later is easy.</summary>
public static class Texts
{
    public const string ProfessionsTitle = "Profissões (J)";
    public const string EventLogTitle = "Acontecimentos (L)";
    public const string NoFirewood = "Há casas sem lenha e está frio!";
    public const string NoFood = "Acabou a comida nos armazéns!";
    public const string Homeless = "Há famílias sem casa.";

    private static readonly string[] MonthNames =
    [
        "Início da primavera", "Primavera", "Fim da primavera",
        "Início do verão", "Verão", "Fim do verão",
        "Início do outono", "Outono", "Fim do outono",
        "Início do inverno", "Inverno", "Fim do inverno",
    ];

    private static readonly string[] VillageNames =
    [
        "Vale Escuro", "Pedra Alta", "Ribeira Funda", "Souto Velho", "Carvalhal", "Fonte Fria",
        "Monte Sereno", "Lameiras", "Vau do Rio", "Pinhal Novo", "Penedo", "Castanheira",
    ];

    public static string Month(int month) => MonthNames[Math.Clamp(month, 0, 11)];

    /// <summary>Short date for the event log: "Ano 2, Inverno".</summary>
    public static string Date(int year, int month) => $"Ano {year}, {Month(month).ToLowerInvariant()}";

    public static string MoreOf(Sim.Villagers.Profession profession) => $"Mais: {Profession(profession).ToLowerInvariant()}";

    public static string FewerOf(Sim.Villagers.Profession profession) => $"Menos: {Profession(profession).ToLowerInvariant()}";

    public static string Death(string name, Sim.Villagers.DeathCause cause) => cause switch
    {
        Sim.Villagers.DeathCause.Starvation => $"{name} morreu de fome.",
        Sim.Villagers.DeathCause.Cold => $"{name} morreu de frio.",
        Sim.Villagers.DeathCause.OldAge => $"{name} morreu de velhice.",
        _ => $"{name} morreu.",
    };

    public static string Completed(string building) => $"{building}: obra concluída.";

    public static string Born(string name, Sim.Villagers.Sex sex) => sex == Sim.Villagers.Sex.Female ? $"Nasceu uma menina: {name}." : $"Nasceu um menino: {name}.";

    public static string Stage(Sim.Villagers.LifeStage stage, Sim.Villagers.Sex sex) => (stage, sex) switch
    {
        (Sim.Villagers.LifeStage.Child, Sim.Villagers.Sex.Female) => "menina",
        (Sim.Villagers.LifeStage.Child, _) => "menino",
        (Sim.Villagers.LifeStage.Elder, Sim.Villagers.Sex.Female) => "idosa",
        (Sim.Villagers.LifeStage.Elder, _) => "idoso",
        (_, Sim.Villagers.Sex.Female) => "mulher",
        _ => "homem",
    };

    /// <summary>A 0-to-max value as a rounded percentage.</summary>
    /// <summary>A duration in game days ("meio dia", "1 dia", "3 dias").</summary>
    public static string Days(int ticks, int ticksPerDay)
    {
        float days = (float)ticks / ticksPerDay;
        return days < 0.75f ? "meio dia" : days < 1.5f ? "1 dia" : $"{MathF.Round(days):F0} dias";
    }

    public static string Percent(int value, int max) => $"{(max <= 0 ? 0 : value * 100 / max)}%";

    public static string Winter(WinterSeverity winter) => winter switch
    {
        WinterSeverity.Harsh => "rigoroso",
        WinterSeverity.Mild => "suave",
        _ => "normal",
    };

    public static string Summer(SummerKind summer) => summer switch
    {
        SummerKind.Dry => "seco",
        SummerKind.Wet => "chuvoso",
        _ => "normal",
    };

    public static string Terrain(TerrainType terrain) => terrain switch
    {
        TerrainType.Grass => "Relva",
        TerrainType.Shore => "Margem",
        TerrainType.Water => "Água",
        TerrainType.Mountain => "Montanha",
        _ => "?",
    };

    public static string Feature(FeatureKind kind) => kind switch
    {
        FeatureKind.Conifer => "Pinheiro",
        FeatureKind.Broadleaf => "Carvalho",
        FeatureKind.BerryBush => "Arbusto de bagas",
        FeatureKind.Stone => "Pedras",
        FeatureKind.IronOre => "Minério de ferro",
        _ => "Nada",
    };

    public static string TreeStage(TreeStage stage) => stage switch
    {
        Sim.World.TreeStage.Sapling => "rebento",
        Sim.World.TreeStage.Young => "jovem",
        Sim.World.TreeStage.Mature => "adulta",
        _ => "velha",
    };

    public static string Activity(Sim.Villagers.Activity activity) => activity switch
    {
        Sim.Villagers.Activity.WalkingToWork => "A caminho do trabalho",
        Sim.Villagers.Activity.Working => "A trabalhar",
        Sim.Villagers.Activity.Carrying => "A levar para o armazém",
        Sim.Villagers.Activity.WaitingForPath => "A decidir o caminho",
        Sim.Villagers.Activity.FetchingMaterials => "A buscar materiais para uma obra",
        Sim.Villagers.Activity.DeliveringMaterials => "A levar materiais para uma obra",
        Sim.Villagers.Activity.Building => "A construir",
        Sim.Villagers.Activity.GoingToEat => "A ir comer",
        Sim.Villagers.Activity.Eating => "A comer",
        Sim.Villagers.Activity.WarmingUp => "A aquecer-se em casa",
        Sim.Villagers.Activity.StockingHome => "A abastecer a casa",
        Sim.Villagers.Activity.FetchingTool => "A buscar uma ferramenta",
        Sim.Villagers.Activity.Hunting => "A caçar",
        Sim.Villagers.Activity.Sowing => "A semear",
        Sim.Villagers.Activity.Reaping => "A colher",
        _ => "Sem trabalho",
    };

    public static string Profession(Sim.Villagers.Profession profession) => profession switch
    {
        Sim.Villagers.Profession.Builder => "Construtor",
        Sim.Villagers.Profession.Gatherer => "Recolector",
        Sim.Villagers.Profession.Hunter => "Caçador",
        Sim.Villagers.Profession.WoodCutter => "Lenhador",
        Sim.Villagers.Profession.Blacksmith => "Ferreiro",
        Sim.Villagers.Profession.Forester => "Florestador",
        Sim.Villagers.Profession.Farmer => "Agricultor",
        _ => "Trabalhador",
    };

    public static string Style(TerrainStyle style) => style == TerrainStyle.Mountains ? "Montanhas" : "Vales";

    public static string RandomVillageName(Random random) => VillageNames[random.Next(VillageNames.Length)];
}
