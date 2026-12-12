namespace Emberfold.Sim.Tests.Campaign;

/// <summary>Picks the part of the campaign named in B2_CAMPAIGN (tools/campaign.sh).</summary>
internal static class CampaignRunner
{
    public static void Run(string part, Action<string> log)
    {
        switch (part)
        {
            case "matrix":
                Matrix.Run(log);
                break;
            case "trace":
                Trace.Run(log);
                break;
            case "invariants":
                Invariants.Run(log);
                break;
            case "saves":
                SaveChecks.Run(log);
                break;
            case "limits":
                Limits.Run(log);
                break;
            case "systems":
                Systems.Run(log);
                break;
            case "stuck":
                Stuck.Run(log);
                break;
            case "savewatch":
                SaveWatch.Run(log);
                break;
            case "perf":
                Perf.Run(log);
                break;
            default:
                throw new ArgumentException($"Unknown campaign part '{part}'.");
        }
    }
}
