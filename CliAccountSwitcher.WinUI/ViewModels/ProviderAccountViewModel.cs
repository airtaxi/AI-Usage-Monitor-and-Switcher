using CliAccountSwitcher.Api.Providers.Abstractions;
using CliAccountSwitcher.WinUI.Helpers;
using CliAccountSwitcher.WinUI.Models;
using CliAccountSwitcher.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Globalization;

namespace CliAccountSwitcher.WinUI.ViewModels;

public sealed partial class ProviderAccountViewModel(ProviderAccount providerAccount, ApplicationSettings applicationSettings, LocalizationService localizationService) : ObservableObject
{
    private static readonly TimeSpan s_primaryUsageWindowDuration = TimeSpan.FromHours(5);
    private static readonly TimeSpan s_primaryUsageAverageUnitDuration = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_secondaryUsageWindowDuration = TimeSpan.FromDays(7);
    private static readonly TimeSpan s_secondaryUsageAverageUnitDuration = TimeSpan.FromDays(1);
    private static readonly TimeSpan s_monthlyUsageWindowDuration = TimeSpan.FromDays(30);
    private static readonly TimeSpan s_monthlyUsageAverageUnitDuration = TimeSpan.FromDays(1);
    private const string ApiKeyPlanText = "API";

    private readonly ApplicationSettings _applicationSettings = applicationSettings;
    private readonly LocalizationService _localizationService = localizationService;
    private DateTimeOffset? _primaryUsageResetTime = GetUsageResetTime(GetPrimaryUsageWindow(providerAccount), providerAccount.LastUsageRefreshTime);
    private DateTimeOffset? _secondaryUsageResetTime = GetUsageResetTime(GetProviderUsageSnapshot(providerAccount).SevenDay, providerAccount.LastUsageRefreshTime);
    private DateTimeOffset? _monthlyUsageResetTime = GetUsageResetTime(GetProviderUsageSnapshot(providerAccount).Monthly, providerAccount.LastUsageRefreshTime);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public ProviderAccount ProviderAccount { get; private set; } = providerAccount;

    public CliProviderKind ProviderKind => ProviderAccount.ProviderKind;

    public ProviderUsageSnapshot ProviderUsageSnapshot => GetProviderUsageSnapshot(ProviderAccount);

    public bool HasMonthlyUsdCredits => ProviderUsageSnapshot.Monthly.RemainingPercentage >= 0 && ProviderAccount.MonthlyUsedAmountUsd.HasValue && ProviderAccount.MonthlyLimitAmountUsd.HasValue;

    public bool IsMonthlyUsdUsage => HasMonthlyUsdCredits && ProviderUsageSnapshot.FiveHour.RemainingPercentage < 0 && ProviderUsageSnapshot.SevenDay.RemainingPercentage < 0;

    public bool HasMonthlyOnlyUsage => !IsMonthlyUsdUsage && ProviderUsageSnapshot.Monthly.RemainingPercentage >= 0 && ProviderUsageSnapshot.FiveHour.RemainingPercentage < 0 && ProviderUsageSnapshot.SevenDay.RemainingPercentage < 0;

    public bool HasRemainingCredit => (IsMonthlyUsdUsage || HasMonthlyOnlyUsage || ProviderKind == CliProviderKind.Ollama) && ProviderAccount.RemainingCreditAmountUsd is not null;

    public string RemainingCreditText => ProviderAccount.RemainingCreditAmountUsd is { } remainingCreditAmountUsd ? FormatUsdAmount(remainingCreditAmountUsd) : "";

    public string RemainingCreditDetailText => ProviderAccount.TotalCreditAmountUsd is { } totalCreditAmountUsd ? _localizationService.GetFormattedString("ProviderAccountViewModel_RemainingCreditTotalFormat", FormatUsdAmount(totalCreditAmountUsd)) : "";

    public bool IsLegacyUsageVisible => !IsMonthlyUsdUsage && !HasMonthlyOnlyUsage;

    public ProviderUsageWindow PrimaryUsageWindow => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? ProviderUsageSnapshot.Monthly : ProviderUsageSnapshot.FiveHour;

    public string AccountIdentifier => ProviderAccount.AccountIdentifier;

    public string CustomAlias => ProviderAccount.CustomAlias;

    public string DisplayName => ProviderAccount.DisplayName;

    public string EmailAddress => ProviderAccount.EmailAddress;

    public bool IsEmailAddressVisible => ProviderKind is not (CliProviderKind.Zai or CliProviderKind.OpenCodeGo or CliProviderKind.Ollama or CliProviderKind.Neuralwatt or CliProviderKind.Kimi);

    public bool IsMonthlyUsageVisible => ProviderKind == CliProviderKind.OpenCodeGo || (ProviderKind == CliProviderKind.Zai || ProviderKind == CliProviderKind.Kimi) && ProviderUsageSnapshot.Monthly.RemainingPercentage >= 0 || HasMonthlyUsdCredits || HasMonthlyOnlyUsage;

    public string PlanType => ProviderAccount.PlanType;

    public string PlanFilterKey => !string.IsNullOrWhiteSpace(PlanType) && !string.Equals(PlanType, "Unknown", StringComparison.OrdinalIgnoreCase) ? PlanType.Trim().ToLowerInvariant() : "";

    public string PlanText => ProviderKind == CliProviderKind.Codex ? FormatCodexPlanText(PlanType) : ProviderKind == CliProviderKind.Zai ? FormatZaiPlanText(PlanType) : ProviderKind is CliProviderKind.OpenCodeGo or CliProviderKind.Ollama ? ApiKeyPlanText : FormatClaudeCodePlanText(PlanType);

    public bool IsActive => ProviderAccount.IsActive;

    public bool IsTokenExpired => ProviderAccount.IsTokenExpired;

    public string StatusText => IsTokenExpired ? _localizationService.GetLocalizedString("ProviderAccountViewModel_TokenExpiredStatus") : IsActive ? _localizationService.GetLocalizedString("ProviderAccountViewModel_ActiveStatus") : _localizationService.GetLocalizedString("ProviderAccountViewModel_WaitingStatus");

    public string AccessTokenPreview => ProviderKind == CliProviderKind.Codex && string.IsNullOrWhiteSpace(ProviderAccount.AccountDetailText) ? _localizationService.GetLocalizedString("ProviderAccountViewModel_NoAccessToken") : ProviderAccount.AccountDetailText;

    public string PrimaryUsageText => FormatUsageWindow(PrimaryUsageWindow, _primaryUsageResetTime);

    public string SecondaryUsageText => FormatUsageWindow(ProviderUsageSnapshot.SevenDay, _secondaryUsageResetTime);

    public string PrimaryUsageWindowLabelText => _localizationService.GetLocalizedString(IsMonthlyUsdUsage ? "ProviderAccountViewModel_MonthlyUsdCreditsWindowLabel" : HasMonthlyOnlyUsage ? "ProviderAccountViewModel_MonthlyUsageWindowLabel" : "ProviderAccountViewModel_PrimaryUsageWindowLabel");

    public string SecondaryUsageWindowLabelText => _localizationService.GetLocalizedString("ProviderAccountViewModel_SecondaryUsageWindowLabel");

    public string PrimaryUsageDisplayText => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsageDisplayText : FormatUsageDisplay(PrimaryUsageWindow);

    public string SecondaryUsageDisplayText => FormatUsageDisplay(ProviderUsageSnapshot.SevenDay);

    public string PrimaryUsageResetText => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsageResetText : FormatUsageReset(_primaryUsageResetTime);

    public string SecondaryUsageResetText => FormatUsageReset(_secondaryUsageResetTime);

    public int PrimaryUsageRemainingPercentage => ClampUsageRemainingPercentage(PrimaryUsageWindow);

    public int SecondaryUsageRemainingPercentage => ClampUsageRemainingPercentage(ProviderUsageSnapshot.SevenDay);

    public int PrimaryUsageDisplayPercentage => GetUsageDisplayPercentage(PrimaryUsageWindow);

    public int SecondaryUsageDisplayPercentage => GetUsageDisplayPercentage(ProviderUsageSnapshot.SevenDay);

    public bool IsPrimaryUsageUnderWarningThreshold => IsUsageUnderWarningThreshold(PrimaryUsageWindow, IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? _applicationSettings.SecondaryUsageWarningThresholdPercentage : _applicationSettings.PrimaryUsageWarningThresholdPercentage);

    public bool IsSecondaryUsageUnderWarningThreshold => IsUsageUnderWarningThreshold(ProviderUsageSnapshot.SevenDay, _applicationSettings.SecondaryUsageWarningThresholdPercentage);

    public bool IsPrimaryUsageOverAverageRateLimit => PrimaryUsageAverageRateLimitExceededPercentage > 0;

    public bool IsSecondaryUsageOverAverageRateLimit => SecondaryUsageAverageRateLimitExceededPercentage > 0;

    public int PrimaryUsagePacemakerDisplayPercentage => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsagePacemakerDisplayPercentage : GetUsagePacemakerDisplayPercentage(PrimaryUsageWindow, s_primaryUsageWindowDuration);

    public int SecondaryUsagePacemakerDisplayPercentage => GetUsagePacemakerDisplayPercentage(ProviderUsageSnapshot.SevenDay, s_secondaryUsageWindowDuration);

    public int PrimaryUsagePacemakerDifferencePercentage => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsagePacemakerDifferencePercentage : GetUsagePacemakerDifferencePercentage(PrimaryUsageWindow, s_primaryUsageWindowDuration);

    public int SecondaryUsagePacemakerDifferencePercentage => GetUsagePacemakerDifferencePercentage(ProviderUsageSnapshot.SevenDay, s_secondaryUsageWindowDuration);

    public bool IsPrimaryUsageBelowPacemaker => PrimaryUsagePacemakerDifferencePercentage < 0;

    public bool IsSecondaryUsageBelowPacemaker => SecondaryUsagePacemakerDifferencePercentage < 0;

    public int PrimaryUsageProgressBarZIndex => UsagePacemakerHelper.GetUsageProgressBarZIndex(PrimaryUsageDisplayPercentage, PrimaryUsagePacemakerDisplayPercentage, PrimaryUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int PrimaryUsagePacemakerProgressBarZIndex => UsagePacemakerHelper.GetPacemakerProgressBarZIndex(PrimaryUsageDisplayPercentage, PrimaryUsagePacemakerDisplayPercentage, PrimaryUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int SecondaryUsageProgressBarZIndex => UsagePacemakerHelper.GetUsageProgressBarZIndex(SecondaryUsageDisplayPercentage, SecondaryUsagePacemakerDisplayPercentage, SecondaryUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int SecondaryUsagePacemakerProgressBarZIndex => UsagePacemakerHelper.GetPacemakerProgressBarZIndex(SecondaryUsageDisplayPercentage, SecondaryUsagePacemakerDisplayPercentage, SecondaryUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int PrimaryUsageAverageRateLimitExceededPercentage => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsageAverageRateLimitExceededPercentage : CalculateUsageAverageRateLimitExceededPercentage(PrimaryUsageWindow, s_primaryUsageWindowDuration, s_primaryUsageAverageUnitDuration);

    public int SecondaryUsageAverageRateLimitExceededPercentage => CalculateUsageAverageRateLimitExceededPercentage(ProviderUsageSnapshot.SevenDay, s_secondaryUsageWindowDuration, s_secondaryUsageAverageUnitDuration);

    public int PrimaryUsageAverageRateLimitHeadroomPercentage => IsMonthlyUsdUsage || HasMonthlyOnlyUsage ? MonthlyUsageAverageRateLimitHeadroomPercentage : CalculateUsageAverageRateLimitHeadroomPercentage(PrimaryUsageWindow, s_primaryUsageWindowDuration, s_primaryUsageAverageUnitDuration);

    public int SecondaryUsageAverageRateLimitHeadroomPercentage => CalculateUsageAverageRateLimitHeadroomPercentage(ProviderUsageSnapshot.SevenDay, s_secondaryUsageWindowDuration, s_secondaryUsageAverageUnitDuration);

    public bool IsPrimaryUsageAtAverageRateLimit => PrimaryUsageAverageRateLimitExceededPercentage == 0 && PrimaryUsageAverageRateLimitHeadroomPercentage == 0;

    public bool IsSecondaryUsageAtAverageRateLimit => SecondaryUsageAverageRateLimitExceededPercentage == 0 && SecondaryUsageAverageRateLimitHeadroomPercentage == 0;

    public bool HasPrimaryUsageAverageRateLimitHeadroom => PrimaryUsageAverageRateLimitHeadroomPercentage > 0;

    public bool HasSecondaryUsageAverageRateLimitHeadroom => SecondaryUsageAverageRateLimitHeadroomPercentage > 0;

    public string PrimaryUsageAverageRateStatusText => FormatUsageAverageRateStatus(PrimaryUsageAverageRateLimitExceededPercentage, PrimaryUsageAverageRateLimitHeadroomPercentage);

    public string SecondaryUsageAverageRateStatusText => FormatUsageAverageRateStatus(SecondaryUsageAverageRateLimitExceededPercentage, SecondaryUsageAverageRateLimitHeadroomPercentage);

    public string MonthlyUsageText => FormatUsageWindow(ProviderUsageSnapshot.Monthly, _monthlyUsageResetTime);

    public string MonthlyUsageWindowLabelText => _localizationService.GetLocalizedString(HasMonthlyUsdCredits ? "ProviderAccountViewModel_MonthlyUsdCreditsWindowLabel" : "ProviderAccountViewModel_MonthlyUsageWindowLabel");

    public string MonthlyUsageDisplayText => HasMonthlyUsdCredits && ProviderAccount.MonthlyLimitAmountUsd is { } limitAmount && ProviderAccount.MonthlyUsedAmountUsd is { } usedAmount ? IsUsedDisplayMode ? _localizationService.GetFormattedString("ProviderAccountViewModel_MonthlyUsdCreditsUsedPercentageFormat", FormatUsdAmount(usedAmount), MonthlyUsageDisplayPercentage) : _localizationService.GetFormattedString("ProviderAccountViewModel_MonthlyUsdCreditsRemainingFormat", FormatUsdAmount(Math.Max(0, limitAmount - usedAmount)), ProviderUsageSnapshot.Monthly.RemainingPercentage) : FormatUsageDisplay(ProviderUsageSnapshot.Monthly);

    public string MonthlyUsageResetText => HasMonthlyUsdCredits ? MonthlyUsageAmountText : FormatUsageReset(_monthlyUsageResetTime);

    public string MonthlyUsageAmountText => HasMonthlyUsdCredits && ProviderAccount.MonthlyLimitAmountUsd is { } limitAmount && ProviderAccount.MonthlyUsedAmountUsd is { } usedAmount ? _localizationService.GetFormattedString("ProviderAccountViewModel_MonthlyUsdCreditsUsedFormat", FormatUsdAmount(usedAmount), FormatUsdAmount(limitAmount)) : "";

    public int MonthlyUsageRemainingPercentage => ClampUsageRemainingPercentage(ProviderUsageSnapshot.Monthly);

    public int MonthlyUsageDisplayPercentage => GetUsageDisplayPercentage(ProviderUsageSnapshot.Monthly);

    public bool IsMonthlyUsageUnderWarningThreshold => IsUsageUnderWarningThreshold(ProviderUsageSnapshot.Monthly, _applicationSettings.SecondaryUsageWarningThresholdPercentage);

    public bool IsMonthlyUsageOverAverageRateLimit => MonthlyUsageAverageRateLimitExceededPercentage > 0;

    public int MonthlyUsagePacemakerDisplayPercentage => GetUsagePacemakerDisplayPercentage(ProviderUsageSnapshot.Monthly, s_monthlyUsageWindowDuration);

    public int MonthlyUsagePacemakerDifferencePercentage => GetUsagePacemakerDifferencePercentage(ProviderUsageSnapshot.Monthly, s_monthlyUsageWindowDuration);

    public bool IsMonthlyUsageBelowPacemaker => MonthlyUsagePacemakerDifferencePercentage < 0;

    public int MonthlyUsageProgressBarZIndex => UsagePacemakerHelper.GetUsageProgressBarZIndex(MonthlyUsageDisplayPercentage, MonthlyUsagePacemakerDisplayPercentage, MonthlyUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int MonthlyUsagePacemakerProgressBarZIndex => UsagePacemakerHelper.GetPacemakerProgressBarZIndex(MonthlyUsageDisplayPercentage, MonthlyUsagePacemakerDisplayPercentage, MonthlyUsagePacemakerDifferencePercentage, _applicationSettings.UsageDisplayMode);

    public int MonthlyUsageAverageRateLimitExceededPercentage => CalculateUsageAverageRateLimitExceededPercentage(ProviderUsageSnapshot.Monthly, s_monthlyUsageWindowDuration, s_monthlyUsageAverageUnitDuration);

    public int MonthlyUsageAverageRateLimitHeadroomPercentage => CalculateUsageAverageRateLimitHeadroomPercentage(ProviderUsageSnapshot.Monthly, s_monthlyUsageWindowDuration, s_monthlyUsageAverageUnitDuration);

    public bool IsMonthlyUsageAtAverageRateLimit => MonthlyUsageAverageRateLimitExceededPercentage == 0 && MonthlyUsageAverageRateLimitHeadroomPercentage == 0;

    public bool HasMonthlyUsageAverageRateLimitHeadroom => MonthlyUsageAverageRateLimitHeadroomPercentage > 0;

    public string MonthlyUsageAverageRateStatusText => FormatUsageAverageRateStatus(MonthlyUsageAverageRateLimitExceededPercentage, MonthlyUsageAverageRateLimitHeadroomPercentage);

    public string LastUsageRefreshText => _localizationService.GetFormattedString("ProviderAccountViewModel_LastUsageRefreshFormat", ProviderAccount.LastUsageRefreshTime is null ? _localizationService.GetLocalizedString("ProviderAccountViewModel_NotRefreshed") : ProviderAccount.LastUsageRefreshTime.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture));

    public string SearchText => $"{DisplayName} {EmailAddress} {PlanText} {AccountIdentifier} {ProviderAccount.ProviderAccountIdentifier}";

    public bool CanRename => ProviderKind is CliProviderKind.Codex or CliProviderKind.Zai or CliProviderKind.OpenCodeGo or CliProviderKind.Ollama or CliProviderKind.Neuralwatt or CliProviderKind.ClaudeDesktop or CliProviderKind.Kimi;

    public void Update(ProviderAccount providerAccount)
    {
        ProviderAccount = providerAccount;
        _primaryUsageResetTime = GetUsageResetTime(PrimaryUsageWindow, ProviderAccount.LastUsageRefreshTime);
        _secondaryUsageResetTime = GetUsageResetTime(ProviderUsageSnapshot.SevenDay, ProviderAccount.LastUsageRefreshTime);
        _monthlyUsageResetTime = GetUsageResetTime(ProviderUsageSnapshot.Monthly, ProviderAccount.LastUsageRefreshTime);
        RefreshAccountProperties();
    }

    public void RefreshAccountProperties()
    {
        OnPropertyChanged(nameof(ProviderAccount));
        OnPropertyChanged(nameof(ProviderKind));
        OnPropertyChanged(nameof(ProviderUsageSnapshot));
        OnPropertyChanged(nameof(HasMonthlyUsdCredits));
        OnPropertyChanged(nameof(IsMonthlyUsdUsage));
        OnPropertyChanged(nameof(HasMonthlyOnlyUsage));
        OnPropertyChanged(nameof(HasRemainingCredit));
        OnPropertyChanged(nameof(RemainingCreditText));
        OnPropertyChanged(nameof(RemainingCreditDetailText));
        OnPropertyChanged(nameof(IsLegacyUsageVisible));
        OnPropertyChanged(nameof(PrimaryUsageWindow));
        OnPropertyChanged(nameof(AccountIdentifier));
        OnPropertyChanged(nameof(CustomAlias));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(EmailAddress));
        OnPropertyChanged(nameof(IsEmailAddressVisible));
        OnPropertyChanged(nameof(IsMonthlyUsageVisible));
        OnPropertyChanged(nameof(PlanType));
        OnPropertyChanged(nameof(PlanFilterKey));
        OnPropertyChanged(nameof(PlanText));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsTokenExpired));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(AccessTokenPreview));
        OnPropertyChanged(nameof(PrimaryUsageText));
        OnPropertyChanged(nameof(SecondaryUsageText));
        OnPropertyChanged(nameof(PrimaryUsageWindowLabelText));
        OnPropertyChanged(nameof(SecondaryUsageWindowLabelText));
        OnPropertyChanged(nameof(PrimaryUsageDisplayText));
        OnPropertyChanged(nameof(SecondaryUsageDisplayText));
        OnPropertyChanged(nameof(PrimaryUsageResetText));
        OnPropertyChanged(nameof(SecondaryUsageResetText));
        OnPropertyChanged(nameof(PrimaryUsageRemainingPercentage));
        OnPropertyChanged(nameof(SecondaryUsageRemainingPercentage));
        OnPropertyChanged(nameof(PrimaryUsageDisplayPercentage));
        OnPropertyChanged(nameof(SecondaryUsageDisplayPercentage));
        OnPropertyChanged(nameof(IsPrimaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsSecondaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsPrimaryUsageOverAverageRateLimit));
        OnPropertyChanged(nameof(IsSecondaryUsageOverAverageRateLimit));
        OnPropertyChanged(nameof(PrimaryUsagePacemakerDisplayPercentage));
        OnPropertyChanged(nameof(SecondaryUsagePacemakerDisplayPercentage));
        OnPropertyChanged(nameof(PrimaryUsagePacemakerDifferencePercentage));
        OnPropertyChanged(nameof(SecondaryUsagePacemakerDifferencePercentage));
        OnPropertyChanged(nameof(IsPrimaryUsageBelowPacemaker));
        OnPropertyChanged(nameof(IsSecondaryUsageBelowPacemaker));
        OnPropertyChanged(nameof(PrimaryUsageProgressBarZIndex));
        OnPropertyChanged(nameof(PrimaryUsagePacemakerProgressBarZIndex));
        OnPropertyChanged(nameof(SecondaryUsageProgressBarZIndex));
        OnPropertyChanged(nameof(SecondaryUsagePacemakerProgressBarZIndex));
        OnPropertyChanged(nameof(PrimaryUsageAverageRateLimitExceededPercentage));
        OnPropertyChanged(nameof(SecondaryUsageAverageRateLimitExceededPercentage));
        OnPropertyChanged(nameof(PrimaryUsageAverageRateLimitHeadroomPercentage));
        OnPropertyChanged(nameof(SecondaryUsageAverageRateLimitHeadroomPercentage));
        OnPropertyChanged(nameof(IsPrimaryUsageAtAverageRateLimit));
        OnPropertyChanged(nameof(IsSecondaryUsageAtAverageRateLimit));
        OnPropertyChanged(nameof(HasPrimaryUsageAverageRateLimitHeadroom));
        OnPropertyChanged(nameof(HasSecondaryUsageAverageRateLimitHeadroom));
        OnPropertyChanged(nameof(PrimaryUsageAverageRateStatusText));
        OnPropertyChanged(nameof(SecondaryUsageAverageRateStatusText));
        OnPropertyChanged(nameof(MonthlyUsageText));
        OnPropertyChanged(nameof(MonthlyUsageWindowLabelText));
        OnPropertyChanged(nameof(MonthlyUsageDisplayText));
        OnPropertyChanged(nameof(MonthlyUsageResetText));
        OnPropertyChanged(nameof(MonthlyUsageAmountText));
        OnPropertyChanged(nameof(MonthlyUsageRemainingPercentage));
        OnPropertyChanged(nameof(MonthlyUsageDisplayPercentage));
        OnPropertyChanged(nameof(IsMonthlyUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsMonthlyUsageOverAverageRateLimit));
        OnPropertyChanged(nameof(MonthlyUsageAverageRateLimitExceededPercentage));
        OnPropertyChanged(nameof(MonthlyUsageAverageRateLimitHeadroomPercentage));
        OnPropertyChanged(nameof(IsMonthlyUsageAtAverageRateLimit));
        OnPropertyChanged(nameof(HasMonthlyUsageAverageRateLimitHeadroom));
        OnPropertyChanged(nameof(MonthlyUsageAverageRateStatusText));
        OnPropertyChanged(nameof(MonthlyUsagePacemakerDisplayPercentage));
        OnPropertyChanged(nameof(MonthlyUsagePacemakerDifferencePercentage));
        OnPropertyChanged(nameof(IsMonthlyUsageBelowPacemaker));
        OnPropertyChanged(nameof(MonthlyUsageProgressBarZIndex));
        OnPropertyChanged(nameof(MonthlyUsagePacemakerProgressBarZIndex));
        OnPropertyChanged(nameof(LastUsageRefreshText));
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(CanRename));
    }

    public void RefreshUsageWarningThresholdProperties()
    {
        OnPropertyChanged(nameof(IsPrimaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsSecondaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsMonthlyUsageUnderWarningThreshold));
    }

    public void RefreshUsageResetTextProperties()
    {
        OnPropertyChanged(nameof(PrimaryUsageText));
        OnPropertyChanged(nameof(SecondaryUsageText));
        OnPropertyChanged(nameof(PrimaryUsageResetText));
        OnPropertyChanged(nameof(SecondaryUsageResetText));
        OnPropertyChanged(nameof(MonthlyUsageText));
        OnPropertyChanged(nameof(MonthlyUsageResetText));
    }

    private string FormatClaudeCodePlanText(string planType) => string.IsNullOrWhiteSpace(planType) ? "Unknown" : string.Equals(planType, "Max 5x", StringComparison.OrdinalIgnoreCase) ? _localizationService.GetLocalizedString("AccountsPage_ClaudeCodeMax5xPlanFilterSelectorBarItem/Text") : string.Equals(planType, "Max 20x", StringComparison.OrdinalIgnoreCase) ? _localizationService.GetLocalizedString("AccountsPage_ClaudeCodeMax20xPlanFilterSelectorBarItem/Text") : planType;

    private string FormatZaiPlanText(string planType) => string.IsNullOrWhiteSpace(planType) ? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownPlan") : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(planType.ToLowerInvariant());

    private string FormatCodexPlanText(string planType) => string.IsNullOrWhiteSpace(planType) ? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownPlan") : string.Equals(planType, "prolite", StringComparison.OrdinalIgnoreCase) ? _localizationService.GetLocalizedString("AccountsPage_ProLitePlanFilterSelectorBarItem/Text") : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(planType.ToLowerInvariant());

    private string FormatUsageWindow(ProviderUsageWindow providerUsageWindow, DateTimeOffset? usageResetTime)
    {
        if (providerUsageWindow.RemainingPercentage < 0) return _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownUsage");

        var resetText = FormatUsageReset(usageResetTime);
        return _localizationService.GetFormattedString(IsUsedDisplayMode ? "ProviderAccountViewModel_UsageUsedFormat" : "ProviderAccountViewModel_UsageRemainingFormat", GetUsageDisplayPercentage(providerUsageWindow), resetText);
    }

    private string FormatUsageDisplay(ProviderUsageWindow providerUsageWindow) => providerUsageWindow.RemainingPercentage < 0 ? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownUsage") : _localizationService.GetFormattedString(IsUsedDisplayMode ? "ProviderAccountViewModel_UsageUsedOnlyFormat" : "ProviderAccountViewModel_UsageRemainingOnlyFormat", GetUsageDisplayPercentage(providerUsageWindow));

    private string FormatUsageReset(DateTimeOffset? usageResetTime)
    {
        if (usageResetTime is null) return _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownResetTime");

        var resetAfterSeconds = Math.Max(0, Convert.ToInt64(Math.Ceiling((usageResetTime.Value - DateTimeOffset.UtcNow).TotalSeconds)));
        var resetAfterTimeSpan = TimeSpan.FromSeconds(resetAfterSeconds);
        var wholeDayCount = resetAfterTimeSpan.Days;
        if (wholeDayCount == 1) return _localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterWithSingleDayFormat", resetAfterTimeSpan);
        if (wholeDayCount > 1) return _localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterWithMultipleDaysFormat", wholeDayCount, resetAfterTimeSpan);
        return _localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterFormat", resetAfterTimeSpan);
    }

    private string FormatUsageAverageRateStatus(int exceededPercentage, int headroomPercentage) => exceededPercentage > 0 ? _localizationService.GetFormattedString("UsageAverageRateWarningFormat", exceededPercentage) : headroomPercentage > 0 ? _localizationService.GetFormattedString("UsageAverageRateHeadroomFormat", headroomPercentage) : _localizationService.GetLocalizedString("UsageAverageRateAtLimitText");

    private static DateTimeOffset? GetUsageResetTime(ProviderUsageWindow providerUsageWindow, DateTimeOffset? usageRefreshTime)
    {
        if (providerUsageWindow.ResetAt is not null) return providerUsageWindow.ResetAt;
        if (providerUsageWindow.ResetAfterSeconds < 0) return null;
        return (usageRefreshTime ?? DateTimeOffset.UtcNow).AddSeconds(providerUsageWindow.ResetAfterSeconds);
    }

    private static ProviderUsageSnapshot GetProviderUsageSnapshot(ProviderAccount providerAccount) => providerAccount.LastProviderUsageSnapshot ?? new ProviderUsageSnapshot { ProviderKind = providerAccount.ProviderKind };

    private static ProviderUsageWindow GetPrimaryUsageWindow(ProviderAccount providerAccount)
    {
        var snapshot = GetProviderUsageSnapshot(providerAccount);
        var hasMonthlyOnlyUsage = snapshot.Monthly.RemainingPercentage >= 0 && snapshot.FiveHour.RemainingPercentage < 0 && snapshot.SevenDay.RemainingPercentage < 0;
        return hasMonthlyOnlyUsage ? snapshot.Monthly : snapshot.FiveHour;
    }

    private static string FormatUsdAmount(decimal amount) => FormattableString.Invariant($"${amount:0.00}");

    private bool IsUsedDisplayMode => _applicationSettings.UsageDisplayMode == UsageDisplayMode.Used;

    private int GetUsageDisplayPercentage(ProviderUsageWindow providerUsageWindow) => providerUsageWindow.RemainingPercentage < 0 ? 0 : UsagePacemakerHelper.ToDisplayPercentage(providerUsageWindow.RemainingPercentage, _applicationSettings.UsageDisplayMode);

    private int GetUsagePacemakerDisplayPercentage(ProviderUsageWindow providerUsageWindow, TimeSpan usageWindowDuration) => UsagePacemakerHelper.TryGetUsagePercentages(providerUsageWindow, usageWindowDuration, out _, out var pacemakerPercentage, out _) ? UsagePacemakerHelper.ToDisplayPercentage(pacemakerPercentage, _applicationSettings.UsageDisplayMode) : 0;

    private static int GetUsagePacemakerDifferencePercentage(ProviderUsageWindow providerUsageWindow, TimeSpan usageWindowDuration) => UsagePacemakerHelper.TryGetUsagePercentages(providerUsageWindow, usageWindowDuration, out _, out _, out var pacemakerDifferencePercentage) ? pacemakerDifferencePercentage : 0;

    private static int ClampUsageRemainingPercentage(ProviderUsageWindow providerUsageWindow) => providerUsageWindow.RemainingPercentage < 0 ? 0 : Math.Clamp(providerUsageWindow.RemainingPercentage, 0, 100);

    private static bool IsUsageUnderWarningThreshold(ProviderUsageWindow providerUsageWindow, int usageWarningThresholdPercentage) => providerUsageWindow.RemainingPercentage >= 0 && providerUsageWindow.RemainingPercentage <= NormalizeUsageWarningThresholdPercentage(usageWarningThresholdPercentage);

    private static int CalculateUsageAverageRateLimitExceededPercentage(ProviderUsageWindow providerUsageWindow, TimeSpan usageWindowDuration, TimeSpan averageUnitDuration) => CalculateUsageAverageRateLimitExceededPercentage(providerUsageWindow.UsedPercentage, providerUsageWindow.ResetAfterSeconds, usageWindowDuration, averageUnitDuration);

    private static int CalculateUsageAverageRateLimitExceededPercentage(int usedPercentage, long resetAfterSeconds, TimeSpan usageWindowDuration, TimeSpan averageUnitDuration)
    {
        if (!TryCalculateUsageAverageRateDifferencePercentage(usedPercentage, resetAfterSeconds, usageWindowDuration, averageUnitDuration, out var differencePercentage)) return 0;

        var exceededPercentage = differencePercentage;
        return exceededPercentage <= 0 ? 0 : Convert.ToInt32(Math.Ceiling(exceededPercentage));
    }

    private static int CalculateUsageAverageRateLimitHeadroomPercentage(ProviderUsageWindow providerUsageWindow, TimeSpan usageWindowDuration, TimeSpan averageUnitDuration) => CalculateUsageAverageRateLimitHeadroomPercentage(providerUsageWindow.UsedPercentage, providerUsageWindow.ResetAfterSeconds, usageWindowDuration, averageUnitDuration);

    private static int CalculateUsageAverageRateLimitHeadroomPercentage(int usedPercentage, long resetAfterSeconds, TimeSpan usageWindowDuration, TimeSpan averageUnitDuration)
    {
        if (!TryCalculateUsageAverageRateDifferencePercentage(usedPercentage, resetAfterSeconds, usageWindowDuration, averageUnitDuration, out var differencePercentage)) return 0;

        var headroomPercentage = -differencePercentage;
        return headroomPercentage <= 0 ? 0 : Convert.ToInt32(Math.Ceiling(headroomPercentage));
    }

    private static bool TryCalculateUsageAverageRateDifferencePercentage(int usedPercentage, long resetAfterSeconds, TimeSpan usageWindowDuration, TimeSpan averageUnitDuration, out double differencePercentage)
    {
        differencePercentage = 0;

        if (usedPercentage < 0 || usedPercentage > 100 || resetAfterSeconds < 0) return false;
        if (usageWindowDuration <= TimeSpan.Zero || averageUnitDuration <= TimeSpan.Zero) return false;

        var elapsedDuration = usageWindowDuration - TimeSpan.FromSeconds(resetAfterSeconds);
        if (elapsedDuration < TimeSpan.Zero) elapsedDuration = TimeSpan.Zero;

        var averagePaceUsedPercentage = Math.Clamp((elapsedDuration.TotalSeconds / usageWindowDuration.TotalSeconds) * 100.0, 0.0, 100.0);
        differencePercentage = usedPercentage - averagePaceUsedPercentage;
        return true;
    }

    private static int NormalizeUsageWarningThresholdPercentage(int usageWarningThresholdPercentage) => Math.Clamp(usageWarningThresholdPercentage, 0, 100);


}
