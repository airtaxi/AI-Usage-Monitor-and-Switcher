using System.Text.Json.Serialization;

namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

/// <summary>
/// Holds the included balance. Credit plans fill the USD amounts and period, and legacy plans fill the session and weekly limits.
/// </summary>
public sealed class OllamaIncludedBalanceApiData
{
    [JsonPropertyName("balance_usd")]
    public decimal? BalanceUsd { get; set; }

    [JsonPropertyName("allowance_usd")]
    public decimal? AllowanceUsd { get; set; }

    public OllamaBalancePeriodApiData? Period { get; set; }

    public OllamaLegacyLimitApiData? Session { get; set; }

    public OllamaLegacyLimitApiData? Weekly { get; set; }
}
