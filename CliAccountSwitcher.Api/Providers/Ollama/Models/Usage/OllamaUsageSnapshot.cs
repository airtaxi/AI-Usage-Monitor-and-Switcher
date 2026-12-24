namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

public sealed class OllamaUsageSnapshot
{
    public string RawResponseText { get; set; } = "";

    public OllamaUsageWindow SessionUsage { get; set; } = new();

    public OllamaUsageWindow WeeklyUsage { get; set; } = new();

    public OllamaUsageWindow MonthlyUsage { get; set; } = new();

    public decimal? MonthlyUsedAmountUsd { get; set; }

    public decimal? MonthlyLimitAmountUsd { get; set; }

    public decimal? RemainingCreditAmountUsd { get; set; }
}
