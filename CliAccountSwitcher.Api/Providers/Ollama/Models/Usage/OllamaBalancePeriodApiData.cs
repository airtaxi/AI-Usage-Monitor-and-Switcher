namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

public sealed class OllamaBalancePeriodApiData
{
    public DateTimeOffset? From { get; set; }

    public DateTimeOffset? Until { get; set; }
}
