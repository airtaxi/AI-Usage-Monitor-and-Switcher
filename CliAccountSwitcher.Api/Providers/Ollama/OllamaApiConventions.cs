namespace CliAccountSwitcher.Api.Providers.Ollama;

public static class OllamaApiConventions
{
    public static Uri ApiBaseUri { get; } = new("https://ollama.com");

    public static string BalanceApiPath => "/api/balance";

    public static string UserAgent => "AI-Usage-Monitor-and-Switcher";
}
