using CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace CliAccountSwitcher.WinUI.Models;

public sealed class OllamaAccount
{
    public string ApiKey { get; set; } = "";

    public bool IsActive { get; set; }

    public string CustomAlias { get; set; } = "";

    public OllamaUsageSnapshot LastOllamaUsageSnapshot { get; set; } = new();

    public bool IsTokenExpired { get; set; }

    public DateTimeOffset? LastUsageRefreshTime { get; set; }

    [JsonIgnore]
    public string AccountIdentifier => ComputeAccountIdentifier(ApiKey);

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(CustomAlias) ? "Ollama" : CustomAlias;

    public void MarkAsExpired() => IsTokenExpired = true;

    public void MarkAsValid() => IsTokenExpired = false;

    public static string ComputeAccountIdentifier(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return "";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
        return Convert.ToHexStringLower(hashBytes)[..32];
    }
}
