using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CliAccountSwitcher.Api.Providers.Ollama.Models;
using CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;
using CliAccountSwitcher.Api.Providers.Serialization;

namespace CliAccountSwitcher.Api.Providers.Ollama;

public sealed class OllamaUsageClient(HttpClient httpClient)
{
    private static readonly TimeSpan s_defaultRetryDelay = TimeSpan.FromMinutes(1);

    public async Task<OllamaUsageSnapshot> GetUsageAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("The Ollama API key is required.", nameof(apiKey));

        var requestUri = new Uri(OllamaApiConventions.ApiBaseUri, OllamaApiConventions.BalanceApiPath);
        using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
        httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("User-Agent", OllamaApiConventions.UserAgent);

        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage, cancellationToken);
        if (httpResponseMessage.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new OllamaAuthExpiredException("The Ollama API key has been rejected.");
        if (httpResponseMessage.StatusCode == HttpStatusCode.TooManyRequests) throw new OllamaRateLimitException(GetRetryDelay(httpResponseMessage.Headers.RetryAfter));

        httpResponseMessage.EnsureSuccessStatusCode();
        var responseText = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);
        return ParseBalanceResponse(responseText);
    }

    private static TimeSpan GetRetryDelay(RetryConditionHeaderValue? retryAfter)
    {
        var retryDelay = retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow ?? s_defaultRetryDelay;
        return retryDelay > TimeSpan.Zero ? retryDelay : s_defaultRetryDelay;
    }

    private static OllamaUsageSnapshot ParseBalanceResponse(string responseText)
    {
        var response = JsonSerializer.Deserialize(responseText, ProviderJsonSerializerContext.Default.OllamaBalanceApiResponse);
        var included = response?.Included;
        var snapshot = new OllamaUsageSnapshot
        {
            RawResponseText = responseText,
            SessionUsage = ParseLegacyLimit(included?.Session),
            WeeklyUsage = ParseLegacyLimit(included?.Weekly),
            RemainingCreditAmountUsd = response?.Purchased?.BalanceUsd
        };
        ParseIncludedCredits(included, snapshot);

        if (snapshot.SessionUsage.RemainingPercentage < 0 && snapshot.WeeklyUsage.RemainingPercentage < 0 && snapshot.MonthlyUsage.RemainingPercentage < 0) throw new InvalidDataException("The Ollama balance response did not contain recognizable usage data.");

        return snapshot;
    }

    private static void ParseIncludedCredits(OllamaIncludedBalanceApiData? included, OllamaUsageSnapshot snapshot)
    {
        if (included?.BalanceUsd is not { } balanceAmount || included.AllowanceUsd is not { } allowanceAmount) return;

        var remainingPercentage = allowanceAmount > 0 ? balanceAmount / allowanceAmount * 100 : 0;
        snapshot.MonthlyUsage = CreateUsageWindow(remainingPercentage, included.Period?.Until);
        snapshot.MonthlyUsedAmountUsd = Math.Max(0, allowanceAmount - balanceAmount);
        snapshot.MonthlyLimitAmountUsd = allowanceAmount;
    }

    private static OllamaUsageWindow ParseLegacyLimit(OllamaLegacyLimitApiData? legacyLimit) => legacyLimit?.RemainingPercent is { } remainingPercent ? CreateUsageWindow(remainingPercent, legacyLimit.ResetsAt) : new OllamaUsageWindow();

    private static OllamaUsageWindow CreateUsageWindow(decimal remainingPercentage, DateTimeOffset? resetAt)
    {
        var usedPercentage = (int)Math.Round(100 - Math.Clamp(remainingPercentage, 0, 100), MidpointRounding.AwayFromZero);
        return new OllamaUsageWindow
        {
            UsedPercentage = usedPercentage,
            RemainingPercentage = 100 - usedPercentage,
            ResetAt = resetAt,
            ResetAfterSeconds = resetAt is null ? -1 : Math.Max(0, (long)(resetAt.Value - DateTimeOffset.UtcNow).TotalSeconds)
        };
    }
}
