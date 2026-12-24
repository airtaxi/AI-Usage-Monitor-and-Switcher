using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CliAccountSwitcher.Api.Providers.Ollama;
using CliAccountSwitcher.Api.Providers.Ollama.Models;
using CliAccountSwitcher.Api.Providers.Ollama.Models.Usage;
using Xunit;

namespace CliAccountSwitcher.Api.Tests.Providers.Ollama;

public sealed class OllamaUsageClientTests
{
    [Fact]
    public async Task GetUsageAsyncParsesIncludedCredits()
    {
        var handler = new StubHttpMessageHandler(CreateJsonResponse("""
            {
              "included": {
                "balance_usd": 72.5,
                "allowance_usd": 100,
                "period": { "from": "2098-12-15T09:30:00Z", "until": "2099-01-15T09:30:00Z" }
              },
              "purchased": { "balance_usd": 25 }
            }
            """));

        var snapshot = await GetUsageAsync(handler);

        Assert.Equal(28, snapshot.MonthlyUsage.UsedPercentage);
        Assert.Equal(72, snapshot.MonthlyUsage.RemainingPercentage);
        Assert.Equal(new DateTimeOffset(2099, 1, 15, 9, 30, 0, TimeSpan.Zero), snapshot.MonthlyUsage.ResetAt);
        Assert.Equal(27.5m, snapshot.MonthlyUsedAmountUsd);
        Assert.Equal(100m, snapshot.MonthlyLimitAmountUsd);
        Assert.Equal(25m, snapshot.RemainingCreditAmountUsd);
        Assert.Equal(-1, snapshot.SessionUsage.RemainingPercentage);
        Assert.Equal(-1, snapshot.WeeklyUsage.RemainingPercentage);
        Assert.Equal("https://ollama.com/api/balance", handler.RequestUri);
        Assert.Equal("Bearer test-key", handler.Authorization);
    }

    [Fact]
    public async Task GetUsageAsyncParsesLegacyPlanLimits()
    {
        var handler = new StubHttpMessageHandler(CreateJsonResponse("""
            {
              "included": {
                "session": { "remaining_percent": 75, "resets_at": "2099-01-01T07:00:00Z" },
                "weekly": { "remaining_percent": 40, "resets_at": "2099-01-05T00:00:00Z" }
              },
              "purchased": { "balance_usd": 25 }
            }
            """));

        var snapshot = await GetUsageAsync(handler);

        Assert.Equal(25, snapshot.SessionUsage.UsedPercentage);
        Assert.Equal(75, snapshot.SessionUsage.RemainingPercentage);
        Assert.Equal(new DateTimeOffset(2099, 1, 1, 7, 0, 0, TimeSpan.Zero), snapshot.SessionUsage.ResetAt);
        Assert.Equal(60, snapshot.WeeklyUsage.UsedPercentage);
        Assert.Equal(40, snapshot.WeeklyUsage.RemainingPercentage);
        Assert.Equal(new DateTimeOffset(2099, 1, 5, 0, 0, 0, TimeSpan.Zero), snapshot.WeeklyUsage.ResetAt);
        Assert.Equal(-1, snapshot.MonthlyUsage.RemainingPercentage);
        Assert.Null(snapshot.MonthlyLimitAmountUsd);
        Assert.Equal(25m, snapshot.RemainingCreditAmountUsd);
    }

    [Fact]
    public async Task GetUsageAsyncReportsNoRemainingUsageWhenAllowanceIsZero()
    {
        var handler = new StubHttpMessageHandler(CreateJsonResponse("""{ "included": { "balance_usd": 0, "allowance_usd": 0 }, "purchased": { "balance_usd": 5 } }"""));

        var snapshot = await GetUsageAsync(handler);

        Assert.Equal(0, snapshot.MonthlyUsage.RemainingPercentage);
        Assert.Equal(5m, snapshot.RemainingCreditAmountUsd);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetUsageAsyncThrowsAuthenticationExceptionWhenKeyIsRejected(HttpStatusCode statusCode) => await Assert.ThrowsAsync<OllamaAuthExpiredException>(() => GetUsageAsync(new StubHttpMessageHandler(new HttpResponseMessage(statusCode))));

    [Fact]
    public async Task GetUsageAsyncReportsRetryDelayWhenRateLimited()
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(42));

        var exception = await Assert.ThrowsAsync<OllamaRateLimitException>(() => GetUsageAsync(new StubHttpMessageHandler(response)));

        Assert.Equal(TimeSpan.FromSeconds(42), exception.RetryDelay);
    }

    [Fact]
    public async Task GetUsageAsyncThrowsWhenUsageIsMissing() => await Assert.ThrowsAsync<InvalidDataException>(() => GetUsageAsync(new StubHttpMessageHandler(CreateJsonResponse("""{ "included": {}, "purchased": { "balance_usd": 0 } }"""))));

    private static async Task<OllamaUsageSnapshot> GetUsageAsync(StubHttpMessageHandler handler)
    {
        using var httpClient = new HttpClient(handler);
        return await new OllamaUsageClient(httpClient).GetUsageAsync("test-key");
    }

    private static HttpResponseMessage CreateJsonResponse(string responseText) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(responseText, Encoding.UTF8, "application/json")
    };

    private sealed class StubHttpMessageHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public string RequestUri { get; private set; } = "";

        public string Authorization { get; private set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri?.ToString() ?? "";
            Authorization = request.Headers.Authorization?.ToString() ?? "";
            return Task.FromResult(response);
        }
    }
}
