namespace Emberfold.Sim;

/// <summary>How well the reference bot plays (task 16.1).</summary>
public enum BotSkill
{
    /// <summary>The whole plan: variety of food, trades, firewood foresight, forester, wells, trade, nomads.</summary>
    Expert = 0,

    /// <summary>
    /// The basics, plus what the help and the warnings ask (chosen by the user, task 18.4):
    /// houses for new families, fields and gatherers as the village grows, wood cutters, a
    /// blacksmith, worn-out fields left fallow. No food variety, no cloth, health or trade
    /// buildings, no foresight about firewood or food, and the smith is never stopped.
    /// </summary>
    Average = 1,
}
