namespace CliAccountSwitcher.Api.Providers.Ollama.Models;

public sealed class OllamaRateLimitException(TimeSpan retryDelay) : Exception("The Ollama balance API rate limit has been reached.")
{
    public TimeSpan RetryDelay { get; } = retryDelay;
}
