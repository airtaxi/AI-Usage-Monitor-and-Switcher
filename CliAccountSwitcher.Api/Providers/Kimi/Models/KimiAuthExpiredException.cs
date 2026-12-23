namespace CliAccountSwitcher.Api.Providers.Kimi.Models;

public sealed class KimiAuthExpiredException(string message) : Exception(message);
