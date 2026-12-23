namespace CliAccountSwitcher.Api.Providers.Kimi.Models.Usage;

public sealed class KimiUsageSnapshot
{
    public string PlanLevel { get; set; } = "";

    public string RawResponseText { get; set; } = "";

    public bool UsedChinaEndpoint { get; set; }

    public KimiUsageWindow FiveHour { get; set; } = new();

    public KimiUsageWindow SevenDay { get; set; } = new();

    public KimiUsageWindow Monthly { get; set; } = new();
}
