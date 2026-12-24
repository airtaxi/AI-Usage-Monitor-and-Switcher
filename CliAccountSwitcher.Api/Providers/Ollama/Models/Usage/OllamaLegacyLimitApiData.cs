using System.Text.Json.Serialization;

namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

public sealed class OllamaLegacyLimitApiData
{
    [JsonPropertyName("remaining_percent")]
    public decimal? RemainingPercent { get; set; }

    [JsonPropertyName("resets_at")]
    public DateTimeOffset? ResetsAt { get; set; }
}
