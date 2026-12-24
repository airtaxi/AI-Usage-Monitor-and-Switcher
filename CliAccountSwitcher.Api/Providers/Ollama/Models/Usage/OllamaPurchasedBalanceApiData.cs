using System.Text.Json.Serialization;

namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

public sealed class OllamaPurchasedBalanceApiData
{
    [JsonPropertyName("balance_usd")]
    public decimal? BalanceUsd { get; set; }
}
