namespace CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;

public sealed class OllamaBalanceApiResponse
{
    public OllamaIncludedBalanceApiData? Included { get; set; }

    public OllamaPurchasedBalanceApiData? Purchased { get; set; }
}
