using System.Net;
using System.Text;
using CliAccountSwitcher.Api.Providers.Kimi;
using CliAccountSwitcher.Api.Providers.Kimi.Models;
using Xunit;

namespace CliAccountSwitcher.Api.Tests.Providers.Kimi;

public sealed class KimiUsageClientTests
{
    [Fact]
    public async Task GetUsageAsyncParsesLegacyQuotaResponse()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""
            {
              "subType": "TYPE_PURCHASE",
              "user": { "membership": { "level": "LEVEL_ADVANCED" } },
              "usage": { "limit": "100", "used": "29", "remaining": "71", "resetTime": "2099-01-08T00:00:00Z" },
              "limits": [{
                "window": { "duration": 300, "timeUnit": "TIME_UNIT_MINUTE" },
                "detail": { "limit": "100", "used": "7", "remaining": "93", "resetTime": "2099-01-01T05:00:00Z" }
              }]
            }
            """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test");

        Assert.Equal("Allegro", snapshot.PlanLevel);
        Assert.Equal(7, snapshot.FiveHour.UsedPercentage);
        Assert.Equal(93, snapshot.FiveHour.RemainingPercentage);
        Assert.Equal(new DateTimeOffset(2099, 1, 1, 5, 0, 0, TimeSpan.Zero), snapshot.FiveHour.ResetAt);
        Assert.Equal(29, snapshot.SevenDay.UsedPercentage);
        Assert.Equal(71, snapshot.SevenDay.RemainingPercentage);
        Assert.False(snapshot.UsedChinaEndpoint);
        Assert.Equal("https://api.kimi.ai/coding/v1/usages", handler.RequestUris.Single());
        Assert.Equal("sk-kimi-test", handler.AuthorizationParameters.Single());
    }

    [Fact]
    public async Task GetUsageAsyncReadsPlanNameFromMeEndpoint()
    {
        var handler = new StubHttpMessageHandler(request => request.RequestUri?.AbsolutePath.EndsWith("/me", StringComparison.Ordinal) == true
            ? CreateJsonResponse("""{ "user_level": 27, "user_level_name": "Allegro" }""")
            : CreateJsonResponse("""
                { "usage": { "limit": "100", "used": "10", "remaining": "90", "resetTime": "2099-01-08T00:00:00Z" } }
                """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test", true);

        Assert.Equal("Allegro", snapshot.PlanLevel);
        Assert.Equal(10, snapshot.SevenDay.UsedPercentage);
        Assert.Equal(new[] { "https://api.kimi.com/coding/v1/usages", "https://api.kimi.com/coding/v1/me" }, handler.RequestUris);
    }

    [Fact]
    public async Task GetUsageAsyncKeepsUsageWhenPlanEndpointFails()
    {
        var handler = new StubHttpMessageHandler(request => request.RequestUri?.AbsolutePath.EndsWith("/me", StringComparison.Ordinal) == true
            ? new HttpResponseMessage(HttpStatusCode.Forbidden)
            : CreateJsonResponse("""
                { "usage": { "limit": "100", "used": "10", "remaining": "90", "resetTime": "2099-01-08T00:00:00Z" } }
                """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test", true);

        Assert.Equal("", snapshot.PlanLevel);
        Assert.Equal(10, snapshot.SevenDay.UsedPercentage);
        Assert.Equal(new[] { "https://api.kimi.com/coding/v1/usages", "https://api.kimi.com/coding/v1/me" }, handler.RequestUris);
    }

    [Fact]
    public async Task GetUsageAsyncKeepsUsageWhenPlanValuesAreNotStrings()
    {
        var handler = new StubHttpMessageHandler(request => request.RequestUri?.AbsolutePath.EndsWith("/me", StringComparison.Ordinal) == true ? CreateJsonResponse("""{ "user_level_name": 27 }""") : CreateJsonResponse("""
                {
                  "user": { "membership": { "level": 27 } },
                  "usage": { "limit": "100", "used": "10", "remaining": "90", "resetTime": "2099-01-08T00:00:00Z" }
                }
                """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test", true);

        Assert.Equal("", snapshot.PlanLevel);
        Assert.Equal(10, snapshot.SevenDay.UsedPercentage);
    }

    [Fact]
    public async Task GetUsageAsyncThrowsAuthenticationExceptionWhenEnvelopeStatusIsString()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""{ "data": { "kind": "error", "status": "401" } }"""));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        await Assert.ThrowsAsync<KimiAuthExpiredException>(() => client.GetUsageAsync("sk-kimi-test", true));
    }

    [Fact]
    public async Task GetUsageAsyncParsesEnvelopeAndMonthlyRatioResponse()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""
            {
              "code": 0,
              "data": {
                "kind": "ok",
                "quota": {
                  "usages": {
                    "limit5h": { "usedRatio": 0.236, "resetAt": "2099-01-01T05:00:00Z" },
                    "limit_7d": { "used_ratio": 0.42, "reset_time": "2099-01-08T00:00:00Z" },
                    "monthCode": { "usedRatio": 0.625, "resetAt": "2099-02-01T00:00:00Z" }
                  }
                }
              }
            }
            """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test");

        Assert.Equal(24, snapshot.FiveHour.UsedPercentage);
        Assert.Equal(76, snapshot.FiveHour.RemainingPercentage);
        Assert.Equal(42, snapshot.SevenDay.UsedPercentage);
        Assert.Equal(58, snapshot.SevenDay.RemainingPercentage);
        Assert.Equal(63, snapshot.Monthly.UsedPercentage);
        Assert.Equal(37, snapshot.Monthly.RemainingPercentage);
    }

    [Fact]
    public async Task GetUsageAsyncPrefersLegacyCountersOverZeroedRatios()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""
            {
              "usage": { "limit": "100", "used": "85", "remaining": "15", "resetTime": "2099-01-08T00:00:00Z" },
              "limits": [{
                "window": { "duration": 300, "timeUnit": "TIME_UNIT_MINUTE" },
                "detail": { "limit": "100", "used": "8", "remaining": "92", "resetTime": "2099-01-01T05:00:00Z" }
              }],
              "usages": {
                "limit_5h": { "used_ratio": 0, "reset_time": "2099-01-01T05:00:00Z" },
                "limit_7d": { "used_ratio": 0, "reset_time": "2099-01-08T00:00:00Z" }
              }
            }
            """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test");

        Assert.Equal(8, snapshot.FiveHour.UsedPercentage);
        Assert.Equal(85, snapshot.SevenDay.UsedPercentage);
    }

    [Fact]
    public async Task GetUsageAsyncFallsBackToChinaEndpointAfterGlobalAuthenticationFailure()
    {
        var handler = new StubHttpMessageHandler(request => request.RequestUri?.Host == "api.kimi.ai"
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : CreateJsonResponse("""
                { "usage": { "limit": "100", "used": "10", "remaining": "90", "resetTime": "2099-01-08T00:00:00Z" } }
                """));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        var snapshot = await client.GetUsageAsync("sk-kimi-test");

        Assert.True(snapshot.UsedChinaEndpoint);
        Assert.Equal(10, snapshot.SevenDay.UsedPercentage);
        Assert.Equal(new[] { "api.kimi.ai", "api.kimi.com", "api.kimi.com" }, handler.RequestHosts);
    }

    [Fact]
    public async Task GetUsageAsyncThrowsAuthenticationExceptionWhenChinaEndpointRejectsKey()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        await Assert.ThrowsAsync<KimiAuthExpiredException>(() => client.GetUsageAsync("sk-kimi-test", true));
    }

    [Fact]
    public async Task GetUsageAsyncRejectsResponseWithoutRecognizableUsage()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("{}"));
        using var httpClient = new HttpClient(handler);
        var client = new KimiUsageClient(httpClient);

        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetUsageAsync("sk-kimi-test"));
    }

    private static HttpResponseMessage CreateJsonResponse(string responseText) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(responseText, Encoding.UTF8, "application/json")
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public List<string> RequestUris { get; } = [];

        public List<string> RequestHosts { get; } = [];

        public List<string> AuthorizationParameters { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri?.ToString() ?? "");
            RequestHosts.Add(request.RequestUri?.Host ?? "");
            AuthorizationParameters.Add(request.Headers.Authorization?.Parameter ?? "");
            return Task.FromResult(responseFactory(request));
        }
    }
}
