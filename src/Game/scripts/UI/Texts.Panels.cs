namespace Banished2.Game.UI;

/// <summary>Texts of the building panel and of the title, new game and load screens.</summary>
public static partial class Texts
{
    // --- Shared ------------------------------------------------------------------------

    public const string Back = "Voltar";
    public const string Confirm = "Confirmar?";

    // --- Title, new game and load screens -------------------------------------------------

    public const string Tagline = "Uma aldeia, um inverno de cada vez";
    public const string MenuContinue = "Continuar";
    public const string MenuNewGame = "Novo jogo";
    public const string MenuExit = "Sair";
    public const string NewGameName = "Nome da aldeia";
    public const string NewGameSeed = "Semente do mapa";
    public const string NewGameRandomSeed = "Aleatória";
    public const string NewGameTerrain = "Terreno";
    public const string NewGameClimate = "Clima";
    public const string NewGameDifficulty = "Dificuldade";
    public const string NewGameStart = "Começar";
    public const string NewGameBadSeed = "A semente tem de ser um número inteiro positivo.";
    public const string LoadButton = "Carregar";
    public const string DeleteButton = "Apagar";
    public const string NoSaves = "Ainda não há jogos gravados.";

    public static string DamagedSave(string name, string when) => $"{name}  —  ficheiro danificado  ({when})";

    public static string Autosave(string village) => $"{village} (automático)";

    public static string SaveLine(string label, int year, int month, string climate, string difficulty, string when) =>
        $"{label}  —  Ano {year}, {Month(month).ToLowerInvariant()}  ·  {climate}  ·  {difficulty}  ·  {when}";

    // --- Diet (task 8.6) ------------------------------------------------------------------

    public static string Happiness(int happiness, int target, bool content, bool grieving, bool joyful, bool eyesore)
    {
        string trend = target > happiness ? " ↑" : target < happiness ? " ↓" : string.Empty;
        string mood = content ? "contente" : "infeliz: trabalha mais devagar e para mais vezes";
        string why = (grieving ? " · de luto" : string.Empty) + (joyful ? " · feliz com a família" : string.Empty)
            + (eyesore ? " · pedreira ou mina à porta" : string.Empty);
        return $"Felicidade {happiness}{trend} ({mood}){why}";
    }

    public static string Diet(int groups, int capPercent) =>
        $"Dieta: {groups} de 4 grupos (cereais, vegetais, fruta, proteína) · saúde máxima {capPercent}%";

    public static string FoodGroupsLine(int grain, int vegetable, int fruit, int protein) =>
        $"Cereais {grain} · vegetais {vegetable} · fruta {fruit} · proteína {protein}";

    // --- Building panel ------------------------------------------------------------------

    public const string PanelPause = "Pausar";
    public const string PanelResume = "Retomar";
    public const string PanelDemolish = "Demolir";
    public const string PanelCancelSite = "Cancelar obra";
    public const string PanelFallow = "Pousio";
    public const string PanelSowAgain = "Voltar a semear";
    public const string PanelFallowTip = "Deixar o campo descansar no próximo ano (recupera a fertilidade)";
    public const string PanelFewerWorkers = "Menos trabalhadores";
    public const string PanelMoreWorkers = "Mais trabalhadores";
    public const string PanelInactive = " (função na próxima fase)";
    public const string PanelClearing = "A limpar o terreno";
    public const string PanelPaused = " · em pausa";
    public const string PanelNoBuilders = " · não há construtores!";
    public const string PanelEmptyStorage = "Vazio";
    public const string PanelFinished = "Concluído";
    public const string NoneInStorage = " (não há em armazém)";

    public static string PanelBuilding(float progress) => $"Em construção · {progress * 100:F0}%";

    public static string PanelLabor(int percent) => $"Trabalho: {percent}%";

    public static string PanelStorageUse(int stored, int capacity) => $"Ocupado: {stored} de {capacity} ({stored * 100 / Math.Max(1, capacity)}%)";

    public static string PanelWorkers(int working, int wanted, int most) => $"Trabalhadores: {working} (quer {wanted} de {most})";

    public static string Delivered(string resource, int delivered, int required) => $"{resource}: {delivered} de {required}";

    // Fields
    public const string CropWaiting = "À espera da sementeira (primavera)";
    public const string CropFallow = "Em pousio este ano";
    public const string CropNothing = "Nada semeado este ano";
    public const string CropLost = "Perdido com a geada";
    public const string CropHarvested = "Colhido";
    public const string FieldFallowNextYear = " · em pousio a partir do próximo ano";

    public const string PanelCropTip = "Mudar a cultura (só as que a aldeia tem sementes; se o campo já foi semeado, muda no próximo ano)";

    public static string PanelCrop(string now, string next, int known, int all) =>
        now == next ? $"Cultura: {now} ({known} de {all} conhecidas)" : $"Cultura: {now} · no próximo ano: {next}";

    public static string PanelTree(string now, string next, int known, int all) =>
        now == next ? $"Árvores: {now} ({known} de {all} conhecidas)" : $"Árvores: {now} · ao replantar: {next}";

    public static string SaplingsFound(string fruit) => $"Os recolectores trouxeram rebentos: já se pode plantar {fruit.ToLowerInvariant()} nos pomares.";

    public static string OrchardTrees(int planted, int trees) => planted < trees ? $"Árvores plantadas: {planted} de {trees}" : $"{trees} árvores";

    public static string OrchardYoung(int years, int left) => $"Árvores com {years} anos: dão fruto daqui a {left} {(left == 1 ? "ano" : "anos")}";

    public static string OrchardBearing(int years, int percent) => $"Árvores com {years} anos: {percent}% da colheita plena";

    public static string FruitGrowing(int percent) => $"Fruta a amadurecer: {percent}%";

    public static string FruitRipe(int picked, int trees) => $"Fruta madura: {picked} de {trees} árvores colhidas";

    /// <summary>Plural name of a kind of livestock.</summary>
    public static string Animals(string id) => id switch
    {
        "cow" => "Vacas",
        "sheep" => "Ovelhas",
        "chicken" => "Galinhas",
        _ => id,
    };

    public static string LivestockFound(string id) => $"Um caçador trouxe animais perdidos: já se podem criar {Animals(id).ToLowerInvariant()} nos pastos.";

    public static string PanelAnimals(string now, string next, int known, int all) =>
        now == next ? $"Animais: {now} ({known} de {all} conhecidos)" : $"Animais: {now} · a mudar para: {next} (o pastor abate os atuais)";

    public static string Herd(int animals, int capacity) => $"Rebanho: {animals} de {capacity}";

    public static string HerdEmpty(string kind) => $"Sem animais: a aldeia não tem {kind.ToLowerInvariant()} (os caçadores podem encontrá-los)";

    public static string ProductsWaiting(int units, string product) => $"Por recolher: {units} de {product.ToLowerInvariant()}";

    public static string Manure(int radius) => $"O estrume aduba os campos num raio de {radius} células";

    public static string Outbreak(string disease) =>
        $"Surto de {disease.ToLowerInvariant()}! Os doentes contagiam quem anda perto; um hospital com médico isola-os e salva vidas.";

    public static string Illness(string disease, int daysLeft, bool inHospital) =>
        $"Doente: {disease.ToLowerInvariant()} ({daysLeft} dias){(inHospital ? " · no hospital" : string.Empty)}";

    public static string HospitalBeds(int patients, int beds) =>
        $"Doentes internados: {patients} de {beds}. Isolados, não contagiam e morrem menos; com ervas no armazém, menos ainda.";

    public const string HospitalNeedsPhysician = "Sem médico: o hospital não recebe doentes.";

    public static string SeedsFound(string crop) => $"Os recolectores encontraram sementes: já se pode semear {crop.ToLowerInvariant()}.";

    public static string CropSowing(int planted, int area) => $"Sementeira: {planted} de {area} células";

    public static string CropGrowing(int percent) => $"A crescer: {percent}%";

    public static string CropRipe(int harvested, int planted) => $"Pronto a colher: {harvested} de {planted} células";

    public static string CropForecast(int health, int expected) => $"Saúde da cultura: {health}% · colheita prevista: {expected}";

    public static string FieldFertility(int percent) => $"Fertilidade média: {percent}%";

    // Houses
    public const string HouseEmpty = "Vazia";
    public const string HouseFireLit = "Lareira acesa";
    public const string HouseFireOut = "Lareira apagada!";

    public static string BoardingHouseNote(int households) =>
        $"Até {households} famílias à espera de casa própria. Mudam-se quando houver uma casa vazia; aqui não nascem crianças.";

    public static string ChapelServes(int seats, int people, int happiness) =>
        people <= seats
            ? $"O clérigo serve a aldeia toda ({people} de {seats} lugares): +{happiness} de felicidade para todos."
            : $"O clérigo só chega a {seats} de {people} pessoas: a felicidade divide-se. Construa outra capela.";

    public static string HerbalistForest(int trees, int reference, int percent) =>
        $"Árvores adultas no círculo: {trees} (cheio com {reference}): cada ida traz {percent}% das ervas.";

    public const string ChapelNeedsCleric = "Sem clérigo: a capela não alegra ninguém.";

    public static string CheersNearby(int happiness, int radius) => $"+{happiness} de felicidade para as casas a até {radius} células.";

    public const string CheersWhenStaffed = "Sem trabalhador: não alegra ninguém.";

    public static string CemeteryPlots(int used, int plots) =>
        used < plots
            ? $"Campas: {used} de {plots}. Enterrar os mortos encurta o luto da família; as lápides desfazem-se em 4 a 6 anos."
            : $"Cheio: {used} de {plots} campas. Sem lugar, o luto das famílias dura o dobro.";

    public static string HouseFuelUse(int percent) => $"Gasta {percent}% da lenha de uma casa de madeira.";

    public static string HouseResidents(int residents, int capacity) => $"Moradores ({residents} de {capacity}):";

    public static string HouseResident(string name, int age, string stage) => $"  {name}, {age} anos · {stage}";

    public static string HouseSupplies(int food, int firewood) => $"Comida: {food} · lenha: {firewood}";

    // Workplaces
    public const string Produces = "Produz: ";
    public const string ProducesFrom = " a partir de ";
    public const string WhoWorksHere = "Quem trabalha aqui:";
    public const string OnSite = "No local:";

    public static string OnSiteWithCapacity(int stored, int capacity) => $"No local ({stored} de {capacity}):";

    public static string WorkPerCycle(string duration) => $" · {duration} de trabalho por ciclo";

    public static string NextHunt(long days) => $"Próxima caça daqui a {days} dias";

    public static string HuntsDeer(int amount, string resource, int days) => $"Caça veados: {amount} de {resource} por animal, no máximo um a cada {days} dias";

    public static string FishesIn(int water, int fishPercent, int waterPercent) =>
        $"Pesca em {water} células de água ({waterPercent}% do ideal) · peixe: {fishPercent}% do máximo";

    public static string Extracts(int amount, string resource, string duration) => $"Extrai {amount} de {resource.ToLowerInvariant()} a cada {duration} de trabalho";

    public static string Deposit(int percent, int left, string resource) => $"Jazigo: {percent}% (ainda cerca de {left} de {resource.ToLowerInvariant()})";

    public const string DepositSpent = "Jazigo esgotado: os trabalhadores já não têm o que tirar";

    public const string NoCoat = "Sem casaco: sente o frio todo";

    public static string Coat(string coats, string left) => $"Veste {coats.ToLowerInvariant().Replace("casacos", "casaco")} ({left} de uso)";

    public static string Makes(string resource) => $"Faz: {resource.ToLowerInvariant()}";

    public static string MineDigs(string resource) => $"A mina tira: {resource.ToLowerInvariant()}";

    public static string ForestsInRadius(int radius) => $"Planta e abate árvores num raio de {radius} células";

    public static string GathersInRadius(int radius) => $"Apanha bagas, cogumelos e raízes num raio de {radius} células";

    public static string Worker(string name, int skill, string activity) => $"  {name} · competência {skill} · {activity.ToLowerInvariant()}";
}
