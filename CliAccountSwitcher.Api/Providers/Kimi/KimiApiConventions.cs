namespace CliAccountSwitcher.Api.Providers.Kimi;

public static class KimiApiConventions
{
    public static Uri GlobalBaseUri { get; } = new("https://api.kimi.ai/coding/v1/");

    public static Uri ChinaBaseUri { get; } = new("https://api.kimi.com/coding/v1/");

    public static string UsageApiPath => "usages";

    public static string PlanApiPath => "me";

    public static string UserAgent => "AI-Usage-Monitor-and-Switcher";
}
