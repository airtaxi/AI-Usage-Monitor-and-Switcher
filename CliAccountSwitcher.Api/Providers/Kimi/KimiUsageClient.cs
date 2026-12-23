using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CliAccountSwitcher.Api.Providers.Kimi.Models;
using CliAccountSwitcher.Api.Providers.Kimi.Models.Usage;

namespace CliAccountSwitcher.Api.Providers.Kimi;

public sealed class KimiUsageClient(HttpClient httpClient)
{
    public Task<KimiUsageSnapshot> GetUsageAsync(string apiKey, CancellationToken cancellationToken = default) => GetUsageAsync(apiKey, false, cancellationToken);

    public async Task<KimiUsageSnapshot> GetUsageAsync(string apiKey, bool preferChinaEndpoint, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("The Kimi API key is required.", nameof(apiKey));

        if (preferChinaEndpoint) return await SendUsageRequestWithPlanAsync(apiKey, KimiApiConventions.ChinaBaseUri, true, cancellationToken);

        try { return await SendUsageRequestWithPlanAsync(apiKey, KimiApiConventions.GlobalBaseUri, false, cancellationToken); }
        catch (KimiAuthExpiredException) { return await SendUsageRequestWithPlanAsync(apiKey, KimiApiConventions.ChinaBaseUri, true, cancellationToken); }
    }

    private async Task<KimiUsageSnapshot> SendUsageRequestAsync(string apiKey, Uri baseUri, bool usedChinaEndpoint, CancellationToken cancellationToken)
    {
        var requestUri = new Uri(baseUri, KimiApiConventions.UsageApiPath);
        using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
        httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("User-Agent", KimiApiConventions.UserAgent);

        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage, cancellationToken);
        if (httpResponseMessage.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new KimiAuthExpiredException("The Kimi API key has been rejected.");

        httpResponseMessage.EnsureSuccessStatusCode();
        var responseText = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);
        return ParseUsageResponse(responseText, usedChinaEndpoint);
    }

    private async Task<KimiUsageSnapshot> SendUsageRequestWithPlanAsync(string apiKey, Uri baseUri, bool usedChinaEndpoint, CancellationToken cancellationToken)
    {
        var snapshot = await SendUsageRequestAsync(apiKey, baseUri, usedChinaEndpoint, cancellationToken);
        if (!string.IsNullOrWhiteSpace(snapshot.PlanLevel)) return snapshot;

        var planLevel = await ReadPlanLevelFromMeAsync(apiKey, baseUri, cancellationToken);
        if (!string.IsNullOrWhiteSpace(planLevel)) snapshot.PlanLevel = planLevel;
        return snapshot;
    }

    private async Task<string> ReadPlanLevelFromMeAsync(string apiKey, Uri baseUri, CancellationToken cancellationToken)
    {
        try
        {
            var requestUri = new Uri(baseUri, KimiApiConventions.PlanApiPath);
            using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
            httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("User-Agent", KimiApiConventions.UserAgent);

            using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage, cancellationToken);
            if (!httpResponseMessage.IsSuccessStatusCode) return "";

            var responseText = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);
            using var jsonDocument = JsonDocument.Parse(responseText);
            if (!TryGetAnyProperty(jsonDocument.RootElement, out var userLevelName, "user_level_name", "userLevelName")) return "";
            return NormalizePlanName(userLevelName.GetString() ?? "");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or JsonException) { return ""; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return ""; }
    }

    private static KimiUsageSnapshot ParseUsageResponse(string responseText, bool usedChinaEndpoint)
    {
        var snapshot = new KimiUsageSnapshot { RawResponseText = responseText, UsedChinaEndpoint = usedChinaEndpoint };

        try
        {
            using var jsonDocument = JsonDocument.Parse(responseText);
            var payload = jsonDocument.RootElement;
            snapshot.PlanLevel = ReadPlanLevel(payload);
            payload = UnwrapPayload(payload);

            if (string.IsNullOrWhiteSpace(snapshot.PlanLevel)) snapshot.PlanLevel = ReadPlanLevel(payload);
            if (TryGetAnyProperty(payload, out var weeklyUsage, "usage")) snapshot.SevenDay = ParseCounterWindow(weeklyUsage);
            if (TryGetAnyProperty(payload, out var limits, "limits") && limits.ValueKind == JsonValueKind.Array)
            {
                foreach (var limit in limits.EnumerateArray())
                {
                    if (!TryGetAnyProperty(limit, out var window, "window") || !IsFiveHourWindow(window)) continue;
                    if (TryGetAnyProperty(limit, out var detail, "detail")) snapshot.FiveHour = ParseCounterWindow(detail);
                    else snapshot.FiveHour = ParseCounterWindow(limit);
                    break;
                }
            }

            if (TryGetAnyProperty(payload, out var usages, "usages") && usages.ValueKind == JsonValueKind.Object)
            {
                if (snapshot.FiveHour.RemainingPercentage < 0 && TryGetAnyProperty(usages, out var fiveHourUsage, "limit_5h", "limit5h")) snapshot.FiveHour = ParseRatioWindow(fiveHourUsage);
                if (snapshot.SevenDay.RemainingPercentage < 0 && TryGetAnyProperty(usages, out var sevenDayUsage, "limit_7d", "limit7d")) snapshot.SevenDay = ParseRatioWindow(sevenDayUsage);
                if (TryGetAnyProperty(usages, out var monthlyCodeUsage, "limit_month_code", "monthCode")) snapshot.Monthly = ParseRatioWindow(monthlyCodeUsage);
                else if (TryGetAnyProperty(usages, out var monthlyTotalUsage, "limit_month_total", "monthTotal")) snapshot.Monthly = ParseRatioWindow(monthlyTotalUsage);
            }
        }
        catch (JsonException exception) { throw new InvalidDataException("The Kimi usage response was not valid JSON.", exception); }

        if (!HasRecognizableUsage(snapshot)) throw new InvalidDataException("The Kimi usage response did not contain recognizable usage data.");
        return snapshot;
    }

    private static JsonElement UnwrapPayload(JsonElement payload)
    {
        if (!TryGetAnyProperty(payload, out var data, "data") || data.ValueKind != JsonValueKind.Object) return payload;
        if (TryGetAnyProperty(data, out var kind, "kind") && string.Equals(kind.GetString(), "error", StringComparison.OrdinalIgnoreCase)) ThrowEnvelopeError(data);
        return TryGetAnyProperty(data, out var quota, "quota") && quota.ValueKind == JsonValueKind.Object ? quota : data;
    }

    private static void ThrowEnvelopeError(JsonElement data)
    {
        var statusCode = TryGetAnyProperty(data, out var status, "status") && status.TryGetInt32(out var parsedStatusCode) ? parsedStatusCode : 0;
        var message = TryGetAnyProperty(data, out var messageElement, "message") ? messageElement.GetString() : "";
        if (statusCode is 401 or 403) throw new KimiAuthExpiredException("The Kimi API key has been rejected.");
        throw new InvalidDataException(string.IsNullOrWhiteSpace(message) ? "Kimi could not retrieve usage for this account." : message);
    }

    private static string ReadPlanLevel(JsonElement payload)
    {
        if (!TryGetAnyProperty(payload, out var user, "user") || !TryGetAnyProperty(user, out var membership, "membership") || !TryGetAnyProperty(membership, out var level, "level")) return "";
        return NormalizePlanName(level.GetString() ?? "");
    }

    private static string NormalizePlanName(string planLevel)
    {
        if (string.IsNullOrWhiteSpace(planLevel)) return "";
        var normalizedPlanLevel = planLevel.Trim();
        if (normalizedPlanLevel.StartsWith("LEVEL_", StringComparison.OrdinalIgnoreCase)) normalizedPlanLevel = normalizedPlanLevel[6..];
        return normalizedPlanLevel.ToUpperInvariant() switch
        {
            "FREE" or "BASIC" or "ADAGIO" => "Adagio",
            "ANDANTE" => "Andante",
            "STANDARD" or "MODERATO" => "Moderato",
            "INTERMEDIATE" or "ALLEGRETTO" => "Allegretto",
            "ADVANCED" or "ALLEGRO" => "Allegro",
            "PREMIUM" or "VIVACE" => "Vivace",
            _ => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(normalizedPlanLevel.Replace('_', ' ').ToLowerInvariant())
        };
    }

    private static bool IsFiveHourWindow(JsonElement window)
    {
        var duration = ReadDecimalProperty(window, "duration");
        var timeUnit = TryGetAnyProperty(window, out var timeUnitElement, "timeUnit") ? timeUnitElement.GetString() ?? "" : "";
        return duration == 300 && timeUnit.Contains("MINUTE", StringComparison.OrdinalIgnoreCase) || duration == 5 && timeUnit.Contains("HOUR", StringComparison.OrdinalIgnoreCase);
    }

    private static KimiUsageWindow ParseCounterWindow(JsonElement usage)
    {
        var limit = ReadDecimalProperty(usage, "limit");
        var used = ReadDecimalProperty(usage, "used");
        var remaining = ReadDecimalProperty(usage, "remaining");
        if (limit is null && used is not null && remaining is not null) limit = used + remaining;
        if (used is null && limit is not null && remaining is not null) used = limit - remaining;
        if (limit is null or <= 0 || used is null) return new KimiUsageWindow();

        var usedPercentage = (int)Math.Round(Math.Max(0, used.Value) / limit.Value * 100, MidpointRounding.AwayFromZero);
        return CreateWindow(usedPercentage, ReadResetAt(usage));
    }

    private static KimiUsageWindow ParseRatioWindow(JsonElement usage)
    {
        var usedRatio = ReadDecimalProperty(usage, "used_ratio", "usedRatio");
        if (usedRatio is null) return new KimiUsageWindow();

        var usedPercentage = (int)Math.Round(Math.Clamp(usedRatio.Value, 0, 1) * 100, MidpointRounding.AwayFromZero);
        return CreateWindow(usedPercentage, ReadResetAt(usage));
    }

    private static KimiUsageWindow CreateWindow(int usedPercentage, DateTimeOffset? resetAt)
    {
        var clampedUsedPercentage = Math.Clamp(usedPercentage, 0, 100);
        return new KimiUsageWindow
        {
            UsedPercentage = clampedUsedPercentage,
            RemainingPercentage = 100 - clampedUsedPercentage,
            ResetAt = resetAt,
            ResetAfterSeconds = resetAt is null ? -1 : Math.Max(0, (long)(resetAt.Value - DateTimeOffset.UtcNow).TotalSeconds)
        };
    }

    private static DateTimeOffset? ReadResetAt(JsonElement usage)
    {
        if (!TryGetAnyProperty(usage, out var resetTime, "reset_time", "resetTime", "reset_at", "resetAt")) return null;
        if (resetTime.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(resetTime.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedResetTime)) return parsedResetTime;
        if (resetTime.ValueKind == JsonValueKind.Number && resetTime.TryGetDouble(out var timestamp))
        {
            var milliseconds = timestamp > 1_000_000_000_000 ? timestamp : timestamp * 1000;
            return DateTimeOffset.FromUnixTimeMilliseconds((long)milliseconds);
        }

        return null;
    }

    private static decimal? ReadDecimalProperty(JsonElement element, params string[] propertyNames)
    {
        if (!TryGetAnyProperty(element, out var value, propertyNames)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var numericValue)) return numericValue;
        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var stringValue)) return stringValue;
        return null;
    }

    private static bool TryGetAnyProperty(JsonElement element, out JsonElement value, params string[] propertyNames)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var propertyName in propertyNames)
            {
                if (element.TryGetProperty(propertyName, out value)) return true;
            }
        }

        value = default;
        return false;
    }

    private static bool HasRecognizableUsage(KimiUsageSnapshot snapshot) => snapshot.FiveHour.RemainingPercentage >= 0 || snapshot.SevenDay.RemainingPercentage >= 0 || snapshot.Monthly.RemainingPercentage >= 0;
}
