using Banished2.Sim.Climate;
using Banished2.Sim.World;

namespace Banished2.Game.UI;

/// <summary>Display texts in Portuguese. One place, so a translation later is easy.</summary>
public static partial class Texts
{
    public const string ProfessionsTitle = "Profissões (J)";
    public const string EventLogTitle = "Acontecimentos (L)";
    public const string NoFirewood = "Há casas sem lenha e está frio!";
    public const string NoFood = "Acabou a comida nos armazéns!";
    public const string Homeless = "Há famílias sem casa.";

    // --- Help (task 7.5) -------------------------------------------------------------

    public const string HelpTitle = "Ajuda";
    public const string HelpControlsTitle = "Controlos";
    public const string HelpStepsTitle = "Primeiros passos";
    public const string HelpClose = "Fechar (F1)";
    public const string HudHint = "F1 ajuda e primeiros passos · Esc menu";

    public const string StepStorage = "Fazer uma pilha de armazenamento (P) ou um celeiro, perto da carroça.";
    public const string StepGather = "Marcar árvores e pedras para recolha (R, arrastar): os toros e a pedra pagam as obras.";
    public const string StepHouses = "Construir casas (H) até não haver famílias sem casa antes do outono.";
    public const string StepFood = "Ter uma fonte de comida: cabana de recolector, de caçador ou um campo.";
    public const string StepFirewood = "Construir um cortador de lenha: sem lenha, as casas arrefecem e há mortes de frio.";
    public const string StepForester = "Construir um silvicultor para a floresta não acabar.";
    public const string StepTools = "Construir um ferreiro antes de as ferramentas se gastarem.";

    public const string HelpTips =
        "Dicas: o inverno é o teste. Guarda comida e lenha para vários meses e não deixes a pilha encher. "
        + "Cada profissão tira gente aos trabalhadores livres, que são quem constrói e transporta. "
        + "Clica num aldeão ou num edifício para ver o estado; J mostra as profissões e L os acontecimentos.";

    /// <summary>Every rebindable action with its name, in the order the help and the options list them.</summary>
    public static readonly (string Action, string Label)[] ActionLabels =
    [
        (InputActions.CameraForward, "Câmara para a frente"),
        (InputActions.CameraBack, "Câmara para trás"),
        (InputActions.CameraLeft, "Câmara para a esquerda"),
        (InputActions.CameraRight, "Câmara para a direita"),
        (InputActions.CameraRotateLeft, "Rodar para a esquerda"),
        (InputActions.CameraRotateRight, "Rodar para a direita"),
        (InputActions.CameraZoomIn, "Aproximar"),
        (InputActions.CameraZoomOut, "Afastar"),
        (InputActions.FollowSelected, "Seguir o aldeão selecionado"),
        (InputActions.Pause, "Pausa"),
        (InputActions.Speed1, "Velocidade 1×"),
        (InputActions.Speed2, "Velocidade 2×"),
        (InputActions.Speed3, "Velocidade 5×"),
        (InputActions.Speed4, "Velocidade 10×"),
        (InputActions.ToolGather, "Marcar para recolha"),
        (InputActions.ToolCancelGather, "Cancelar recolha"),
        (InputActions.ToolStockpile, "Pilha de armazenamento"),
        (InputActions.ToolHouse, "Casa"),
        (InputActions.ToolRoad, "Estrada"),
        (InputActions.Rotate, "Rodar o edifício"),
        (InputActions.CycleOverlay, "Sobreposições do terreno"),
        (InputActions.ToggleGrid, "Grelha"),
        (InputActions.ToggleProfessions, "Profissões"),
        (InputActions.ToggleEventLog, "Acontecimentos"),
        (InputActions.ToggleStatistics, "Estatísticas"),
        (InputActions.ToggleHelp, "Ajuda"),
        (InputActions.QuickSave, "Gravação rápida"),
        (InputActions.QuickLoad, "Carregar a gravação rápida"),
        (InputActions.ToggleDebug, "Painel de depuração"),
        (InputActions.Menu, "Menu e cancelar"),
    ];

    public static readonly string[] MouseHelp =
    [
        "Botão esquerdo: selecionar, colocar, arrastar áreas",
        "Botão direito (arrastar): mover a câmara",
        "Roda do rato: aproximar e afastar",
    ];

    /// <summary>Portuguese names of the keys that have English ones.</summary>
    public static string KeyName(string key) => key switch
    {
        "Up" => "Seta acima",
        "Down" => "Seta abaixo",
        "Left" => "Seta esquerda",
        "Right" => "Seta direita",
        "Space" => "Espaço",
        "Escape" => "Esc",
        "Equal" => "=",
        "Minus" => "-",
        "Kp Add" => "+ (numérico)",
        "Kp Subtract" => "- (numérico)",
        "Enter" => "Enter",
        "Backspace" => "Retrocesso",
        "Tab" => "Tab",
        _ => key,
    };

    // --- Statistics (task 7.1) ----------------------------------------------------------

    public const string StatisticsTitle = "Estatísticas";
    public const string StatisticsClose = "Fechar (K)";
    public const string StatisticsNote = "Um ponto por mês: tudo o que há na aldeia (armazéns, casas e locais de trabalho).";

    public static string StatTitle(Sim.Statistics.StatSeries series) => series switch
    {
        Sim.Statistics.StatSeries.Population => "População",
        Sim.Statistics.StatSeries.Food => "Comida",
        Sim.Statistics.StatSeries.Firewood => "Lenha",
        Sim.Statistics.StatSeries.Happiness => "Felicidade média",
        Sim.Statistics.StatSeries.Health => "Saúde média (%)",
        _ => "Ferramentas",
    };

    public static string StatValue(int now, int max) => $"agora {now} · máximo {max}";

    /// <summary>Axis labels: 950, 1,2 mil, 15 mil.</summary>
    public static string Compact(int value) => value switch
    {
        < 1000 => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        < 10000 => $"{value / 1000f:0.#} mil".Replace('.', ','),
        _ => $"{value / 1000} mil",
    };

    public static string YearMark(int year) => $"ano {year}";

    // --- Options (task 7.4) -------------------------------------------------------------

    public const string OptionsTitle = "Opções";
    public const string OptionsDone = "Concluído";
    public const string OptionsGraphicsTab = "Gráficos";
    public const string OptionsSoundTab = "Som";
    public const string OptionsKeysTab = "Teclas";
    public const string OptionsQuality = "Qualidade gráfica";
    public const string OptionsFullscreen = "Ecrã inteiro";
    public const string OptionsVSync = "Sincronização vertical (evita cortes na imagem)";
    public const string QualityNote = "Baixa: sem sombras de contacto, menos sombras e o 3D a 75% da resolução. Média: sem sombras de contacto. Alta: tudo.";
    public const string PressAKey = "Prima uma tecla… (Esc cancela)";
    public const string ResetKeys = "Repor as teclas originais";
    public const string KeysNote = "Clica numa tecla para a mudar. Uma tecla já usada noutra ação passa para esta.";

    public static readonly string[] QualityNames = ["Baixa", "Média", "Alta"];

    public static string BusName(Audio.AudioBus bus) => bus switch
    {
        Audio.AudioBus.Master => "Volume geral",
        Audio.AudioBus.Ambience => "Ambiente (vento, aves)",
        Audio.AudioBus.Effects => "Trabalho na aldeia",
        _ => "Interface",
    };

    // --- Pause menu --------------------------------------------------------------------

    public const string MenuResume = "Continuar";
    public const string MenuSave = "Gravar jogo";
    public const string MenuLoad = "Carregar jogo";
    public const string MenuOptions = "Opções";
    public const string MenuMainMenu = "Menu principal";
    public const string MenuQuit = "Sair do jogo";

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
        Sim.Villagers.DeathCause.Accident => $"{name} morreu num acidente de trabalho.",
        Sim.Villagers.DeathCause.Disease => $"{name} morreu de doença.",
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
        TerrainType.Pit => "Buraco (antiga pedreira ou mina)",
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
        Sim.Villagers.Activity.Fishing => "A pescar",
        Sim.Villagers.Activity.Herding => "A tratar dos animais",
        Sim.Villagers.Activity.Digging => "A escavar",
        Sim.Villagers.Activity.Resting => "Parado, sem vontade",
        Sim.Villagers.Activity.Drinking => "Vai beber uma cerveja",
        Sim.Villagers.Activity.GatheringHerbs => "A apanhar ervas",
        Sim.Villagers.Activity.TakingHerbs => "Vai buscar ervas para se tratar",
        Sim.Villagers.Activity.Ill => "Doente: vai descansar para casa",
        Sim.Villagers.Activity.InHospital => "Internado no hospital",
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
        Sim.Villagers.Profession.Fisher => "Pescador",
        Sim.Villagers.Profession.Herder => "Pastor",
        Sim.Villagers.Profession.Miner => "Mineiro",
        Sim.Villagers.Profession.Stonecutter => "Canteiro",
        Sim.Villagers.Profession.Tailor => "Alfaiate",
        Sim.Villagers.Profession.Cleric => "Clérigo",
        Sim.Villagers.Profession.Brewer => "Cervejeiro",
        Sim.Villagers.Profession.Herbalist => "Ervanário",
        Sim.Villagers.Profession.Physician => "Médico",
        _ => "Trabalhador",
    };

    public static string Style(TerrainStyle style) => style == TerrainStyle.Mountains ? "Montanhas" : "Vales";

    public static string RandomVillageName(Random random) => VillageNames[random.Next(VillageNames.Length)];
}
