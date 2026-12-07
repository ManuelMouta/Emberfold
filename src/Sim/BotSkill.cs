namespace Banished2.Sim;

/// <summary>How well the reference bot plays (task 16.1).</summary>
public enum BotSkill
{
    /// <summary>The whole plan: variety of food, trades, firewood foresight, forester, wells, trade, nomads.</summary>
    Expert = 0,

    /// <summary>
    /// The basics only: houses for new families, fields and gatherers as the village grows,
    /// wood cutters. No food variety, no cloth, health or trade buildings, no foresight about firewood.
    /// </summary>
    Average = 1,
}
