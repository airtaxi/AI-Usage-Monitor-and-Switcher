using CliAccountSwitcher.Api.Providers.Abstractions;
using CliAccountSwitcher.WinUI.Helpers;
using CliAccountSwitcher.WinUI.Managers;
using CliAccountSwitcher.WinUI.Models;
using CliAccountSwitcher.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Microsoft.UI.Dispatching;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace CliAccountSwitcher.WinUI.ViewModels;

public sealed partial class DashboardPageViewModel : ObservableObject, IDisposable
{
    private readonly AccountServiceManager _accountServiceManager;
    private readonly ApplicationSettings _applicationSettings;
    private readonly LocalizationService _localizationService;
    private readonly DispatcherQueue _dispatcherQueue;
    private bool _disposed;

    public DashboardPageViewModel(AccountServiceManager accountServiceManager, ApplicationSettings applicationSettings, LocalizationService localizationService, DispatcherQueue dispatcherQueue)
    {
        _accountServiceManager = accountServiceManager;
        _applicationSettings = applicationSettings;
        _localizationService = localizationService;
        _dispatcherQueue = dispatcherQueue;
        _applicationSettings.PropertyChanged += OnApplicationSettingsPropertyChanged;
        WeakReferenceMessenger.Default.Register<ValueChangedMessage<ProviderAccountsChangedMessage>>(this, OnProviderAccountsChangedMessageReceived);
        WeakReferenceMessenger.Default.Register<ValueChangedMessage<CliProviderKind>>(this, OnProviderKindChangedMessageReceived);
        ReloadDashboard();
    }

    public ObservableCollection<DashboardLowUsageAccountViewModel> LowUsageAccounts { get; } = [];

    [ObservableProperty]
    public partial UsageDisplayMode UsageDisplayMode { get; set; } = UsageDisplayMode.Remaining;

    [ObservableProperty]
    public partial string AccountCountText { get; set; } = "";

    [ObservableProperty]
    public partial string TotalAccountDescriptionText { get; set; } = "";

    [ObservableProperty]
    public partial string PrimaryAverageUsageDisplayText { get; set; } = "";

    [ObservableProperty]
    public partial int PrimaryAverageUsageDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial string PrimaryLowUsageAccountCountText { get; set; } = "";

    [ObservableProperty]
    public partial string SecondaryAverageUsageDisplayText { get; set; } = "";

    [ObservableProperty]
    public partial int SecondaryAverageUsageDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial string SecondaryLowUsageAccountCountText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsLegacyUsageSummaryVisible { get; set; } = true;

    [ObservableProperty]
    public partial bool IsMonthlyUsageSummaryVisible { get; set; }

    [ObservableProperty]
    public partial string MonthlyAverageUsageDisplayText { get; set; } = "";

    [ObservableProperty]
    public partial int MonthlyAverageUsageDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial string MonthlyLowUsageAccountCountText { get; set; } = "";

    [ObservableProperty]
    public partial string MonthlyLowUsageLabelText { get; set; } = "";

    [ObservableProperty]
    public partial string MonthlyAverageUsageLabelText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasActiveAccount { get; set; }

    [ObservableProperty]
    public partial bool HasNoActiveAccount { get; set; } = true;

    [ObservableProperty]
    public partial string ActiveAccountDisplayNameText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountEmailAddressText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountPlanText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountPrimaryUsageDisplayText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountPrimaryUsageDetailText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsActiveAccountMonthlyUsdUsage { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountMonthlyOnlyUsage { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountRemainingCreditVisible { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountRemainingCreditDetailVisible { get; set; }

    [ObservableProperty]
    public partial string ActiveAccountRemainingCreditText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountRemainingCreditDetailText { get; set; } = "";

    [ObservableProperty]
    public partial string ActiveAccountSecondaryUsageDisplayText { get; set; } = "";

    [ObservableProperty]
    public partial int ActiveAccountPrimaryUsageDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountSecondaryUsageDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial DateTimeOffset? ActiveAccountPrimaryUsageResetAt { get; set; }

    [ObservableProperty]
    public partial DateTimeOffset? ActiveAccountSecondaryUsageResetAt { get; set; }

    [ObservableProperty]
    public partial string ActiveAccountLastUsageRefreshText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsActiveAccountPrimaryUsageUnderWarningThreshold { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountSecondaryUsageUnderWarningThreshold { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountPrimaryUsageOverAverageRateLimit { get; set; }

    [ObservableProperty]
    public partial bool IsActiveAccountSecondaryUsageOverAverageRateLimit { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountPrimaryUsageAverageRateLimitExceededPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountSecondaryUsageAverageRateLimitExceededPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountPrimaryUsageAverageRateLimitHeadroomPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountSecondaryUsageAverageRateLimitHeadroomPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountPrimaryUsagePacemakerDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountSecondaryUsagePacemakerDisplayPercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountPrimaryUsagePacemakerDifferencePercentage { get; set; }

    [ObservableProperty]
    public partial int ActiveAccountSecondaryUsagePacemakerDifferencePercentage { get; set; }

    [ObservableProperty]
    public partial bool HasLowUsageAccounts { get; set; }

    [ObservableProperty]
    public partial bool HasNoLowUsageAccounts { get; set; } = true;

    public bool IsActiveAccountEmailAddressVisible => _applicationSettings.SelectedProviderKind is not (CliProviderKind.Zai or CliProviderKind.OpenCodeGo or CliProviderKind.Ollama or CliProviderKind.Neuralwatt or CliProviderKind.Kimi);

    public string RefreshAllAccountsLoadingMessage => _localizationService.GetLocalizedString("AccountsPage_RefreshAllAccountsLoadingMessage");

    public void ReloadDashboard()
    {
        UsageDisplayMode = _applicationSettings.UsageDisplayMode;
        var providerAccounts = _accountServiceManager.GetAccounts(_applicationSettings.SelectedProviderKind);
        var accountViewModels = providerAccounts.Select(providerAccount => new ProviderAccountViewModel(providerAccount, _applicationSettings, _localizationService)).ToList();

        AccountCountText = _localizationService.GetFormattedString("DashboardPageViewModel_AccountCountFormat", accountViewModels.Count);
        TotalAccountDescriptionText = _localizationService.GetFormattedString("DashboardPageViewModel_TotalAccountDescriptionFormat", GetProviderDisplayName(_applicationSettings.SelectedProviderKind));
        SetAverageUsageProperties(accountViewModels);
        SetLowUsageSummaryProperties(accountViewModels);
        SetActiveAccountProperties(accountViewModels.FirstOrDefault(accountViewModel => accountViewModel.IsActive));
        SetLowUsageAccounts(accountViewModels);
    }

    public Task ReloadDashboardAsync()
    {
        ReloadDashboard();
        return Task.CompletedTask;
    }

    public async Task RefreshAllAccountsAsync()
    {
        await _accountServiceManager.RefreshAllAccountsAsync(_applicationSettings.SelectedProviderKind);
        ReloadDashboard();
    }

    public async Task<BasicDialogData> DeleteExpiredAccountsAsync()
    {
        var deletedAccountCount = await _accountServiceManager.DeleteExpiredAccountsAsync(_applicationSettings.SelectedProviderKind);
        ReloadDashboard();
        var dialogMessage = deletedAccountCount == 0 ? _localizationService.GetLocalizedString("AccountsPage_DeleteExpiredAccountsNoAccountsMessage") : _localizationService.GetFormattedString("AccountsPage_DeleteExpiredAccountsDeletedMessageFormat", deletedAccountCount);
        return new BasicDialogData(_localizationService.GetLocalizedString("AccountsPage_DeleteExpiredAccountsDialogTitle"), dialogMessage);
    }

    public BasicDialogData CreateDeleteExpiredAccountsConfirmationDialogData() => new(_localizationService.GetLocalizedString("AccountsPage_DeleteExpiredAccountsDialogTitle"), _localizationService.GetLocalizedString("AccountsPage_DeleteExpiredAccountsDialogMessage"), _localizationService.GetLocalizedString("AccountsPage_DeleteButtonText"), _localizationService.GetLocalizedString("DialogHelper_CancelButtonText"));

    public async Task RefreshActiveProviderAccountAsync()
    {
        await _accountServiceManager.RefreshActiveAccountAsync(_applicationSettings.SelectedProviderKind);
        ReloadDashboard();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _applicationSettings.PropertyChanged -= OnApplicationSettingsPropertyChanged;
        WeakReferenceMessenger.Default.Unregister<ValueChangedMessage<ProviderAccountsChangedMessage>>(this);
        WeakReferenceMessenger.Default.Unregister<ValueChangedMessage<CliProviderKind>>(this);
    }

    private void OnApplicationSettingsPropertyChanged(object sender, PropertyChangedEventArgs propertyChangedEventArguments)
    {
        if (propertyChangedEventArguments.PropertyName is not nameof(ApplicationSettings.PrimaryUsageWarningThresholdPercentage) and not nameof(ApplicationSettings.SecondaryUsageWarningThresholdPercentage) and not nameof(ApplicationSettings.UsageDisplayMode)) return;
        if (_dispatcherQueue.HasThreadAccess) ReloadDashboard();
        else _dispatcherQueue.TryEnqueue(ReloadDashboard);
    }

    private void OnProviderAccountsChangedMessageReceived(object recipient, ValueChangedMessage<ProviderAccountsChangedMessage> valueChangedMessage)
    {
        if (_applicationSettings.SelectedProviderKind != valueChangedMessage.Value.ProviderKind) return;
        if (_dispatcherQueue.HasThreadAccess) ReloadDashboard();
        else _dispatcherQueue.TryEnqueue(ReloadDashboard);
    }

    private void OnProviderKindChangedMessageReceived(object recipient, ValueChangedMessage<CliProviderKind> valueChangedMessage) => QueueReloadDashboard();

    private void QueueReloadDashboard()
    {
        if (_dispatcherQueue.HasThreadAccess) ReloadDashboard();
        else _dispatcherQueue.TryEnqueue(ReloadDashboard);
    }

    private void SetAverageUsageProperties(IReadOnlyList<ProviderAccountViewModel> accountViewModels)
    {
        var legacyAccountViewModels = accountViewModels.Where(accountViewModel => !accountViewModel.IsMonthlyUsdUsage && !accountViewModel.HasMonthlyOnlyUsage).ToList();
        var monthlyAccountViewModels = accountViewModels.Where(accountViewModel => accountViewModel.HasMonthlyUsdCredits || accountViewModel.HasMonthlyOnlyUsage).ToList();
        IsLegacyUsageSummaryVisible = legacyAccountViewModels.Count > 0 || monthlyAccountViewModels.Count == 0;
        IsMonthlyUsageSummaryVisible = monthlyAccountViewModels.Count > 0;

        var hasMonthlyUsdCredits = monthlyAccountViewModels.Any(accountViewModel => accountViewModel.HasMonthlyUsdCredits);
        MonthlyLowUsageLabelText = _localizationService.GetLocalizedString(hasMonthlyUsdCredits ? "DashboardPage_MonthlyUsdCreditsLowUsageLabelTextBlock.Text" : "DashboardPage_MonthlyLowUsageLabelTextBlock.Text");
        MonthlyAverageUsageLabelText = _localizationService.GetLocalizedString(hasMonthlyUsdCredits ? "DashboardPage_MonthlyUsdCreditsAverageUsageLabelTextBlock.Text" : "DashboardPage_MonthlyAverageUsageLabelTextBlock.Text");

        var primaryAverageUsageRemainingPercentage = CalculateAverageUsageRemainingPercentage(legacyAccountViewModels, accountViewModel => accountViewModel.ProviderUsageSnapshot.FiveHour.RemainingPercentage);
        var secondaryAverageUsageRemainingPercentage = CalculateAverageUsageRemainingPercentage(legacyAccountViewModels, accountViewModel => accountViewModel.ProviderUsageSnapshot.SevenDay.RemainingPercentage);
        var monthlyAverageUsageRemainingPercentage = CalculateAverageUsageRemainingPercentage(monthlyAccountViewModels, accountViewModel => accountViewModel.ProviderUsageSnapshot.Monthly.RemainingPercentage);

        PrimaryAverageUsageDisplayText = FormatUsageDisplayPercentage(primaryAverageUsageRemainingPercentage);
        PrimaryAverageUsageDisplayPercentage = ToDisplayPercentage(primaryAverageUsageRemainingPercentage);
        SecondaryAverageUsageDisplayText = FormatUsageDisplayPercentage(secondaryAverageUsageRemainingPercentage);
        SecondaryAverageUsageDisplayPercentage = ToDisplayPercentage(secondaryAverageUsageRemainingPercentage);
        MonthlyAverageUsageDisplayText = FormatUsageDisplayPercentage(monthlyAverageUsageRemainingPercentage);
        MonthlyAverageUsageDisplayPercentage = ToDisplayPercentage(monthlyAverageUsageRemainingPercentage);
    }

    private void SetLowUsageSummaryProperties(IReadOnlyList<ProviderAccountViewModel> accountViewModels)
    {
        var primaryLowUsageAccountCount = accountViewModels.Count(accountViewModel => !accountViewModel.IsMonthlyUsdUsage && !accountViewModel.HasMonthlyOnlyUsage && accountViewModel.IsPrimaryUsageUnderWarningThreshold);
        var secondaryLowUsageAccountCount = accountViewModels.Count(accountViewModel => !accountViewModel.IsMonthlyUsdUsage && !accountViewModel.HasMonthlyOnlyUsage && accountViewModel.IsSecondaryUsageUnderWarningThreshold);
        var monthlyLowUsageAccountCount = accountViewModels.Count(accountViewModel => (accountViewModel.HasMonthlyUsdCredits || accountViewModel.HasMonthlyOnlyUsage) && accountViewModel.IsMonthlyUsageUnderWarningThreshold);

        PrimaryLowUsageAccountCountText = FormatLowUsageAccountCount(primaryLowUsageAccountCount);
        SecondaryLowUsageAccountCountText = FormatLowUsageAccountCount(secondaryLowUsageAccountCount);
        MonthlyLowUsageAccountCountText = FormatLowUsageAccountCount(monthlyLowUsageAccountCount);
    }

    private void SetActiveAccountProperties(ProviderAccountViewModel activeAccountViewModel)
    {
        HasActiveAccount = activeAccountViewModel is not null;
        HasNoActiveAccount = activeAccountViewModel is null;

        ActiveAccountDisplayNameText = activeAccountViewModel?.DisplayName ?? "";
        ActiveAccountEmailAddressText = activeAccountViewModel?.EmailAddress ?? "";
        ActiveAccountPlanText = activeAccountViewModel?.PlanText ?? "";
        IsActiveAccountMonthlyUsdUsage = activeAccountViewModel?.IsMonthlyUsdUsage == true;
        IsActiveAccountMonthlyOnlyUsage = activeAccountViewModel?.HasMonthlyOnlyUsage == true;
        IsActiveAccountRemainingCreditVisible = activeAccountViewModel?.HasRemainingCredit == true;
        IsActiveAccountRemainingCreditDetailVisible = !string.IsNullOrWhiteSpace(activeAccountViewModel?.RemainingCreditDetailText);
        ActiveAccountRemainingCreditText = activeAccountViewModel?.RemainingCreditText ?? "";
        ActiveAccountRemainingCreditDetailText = activeAccountViewModel?.RemainingCreditDetailText ?? "";
        ActiveAccountPrimaryUsageDetailText = activeAccountViewModel?.PrimaryUsageResetText ?? "";
        ActiveAccountPrimaryUsageDisplayText = activeAccountViewModel?.PrimaryUsageDisplayText ?? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownUsage");
        ActiveAccountSecondaryUsageDisplayText = activeAccountViewModel?.SecondaryUsageDisplayText ?? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownUsage");
        ActiveAccountPrimaryUsageDisplayPercentage = activeAccountViewModel?.PrimaryUsageDisplayPercentage ?? 0;
        ActiveAccountSecondaryUsageDisplayPercentage = activeAccountViewModel?.SecondaryUsageDisplayPercentage ?? 0;
        ActiveAccountPrimaryUsageResetAt = activeAccountViewModel is null ? null : GetUsageResetAt(activeAccountViewModel.PrimaryUsageWindow);
        ActiveAccountSecondaryUsageResetAt = activeAccountViewModel is null ? null : GetUsageResetAt(activeAccountViewModel.ProviderUsageSnapshot.SevenDay);
        ActiveAccountLastUsageRefreshText = activeAccountViewModel?.LastUsageRefreshText ?? "";
        IsActiveAccountPrimaryUsageUnderWarningThreshold = activeAccountViewModel?.IsPrimaryUsageUnderWarningThreshold == true;
        IsActiveAccountSecondaryUsageUnderWarningThreshold = activeAccountViewModel?.IsSecondaryUsageUnderWarningThreshold == true;
        IsActiveAccountPrimaryUsageOverAverageRateLimit = activeAccountViewModel?.IsPrimaryUsageOverAverageRateLimit == true;
        IsActiveAccountSecondaryUsageOverAverageRateLimit = activeAccountViewModel?.IsSecondaryUsageOverAverageRateLimit == true;
        ActiveAccountPrimaryUsageAverageRateLimitExceededPercentage = activeAccountViewModel?.PrimaryUsageAverageRateLimitExceededPercentage ?? 0;
        ActiveAccountSecondaryUsageAverageRateLimitExceededPercentage = activeAccountViewModel?.SecondaryUsageAverageRateLimitExceededPercentage ?? 0;
        ActiveAccountPrimaryUsageAverageRateLimitHeadroomPercentage = activeAccountViewModel?.PrimaryUsageAverageRateLimitHeadroomPercentage ?? 0;
        ActiveAccountSecondaryUsageAverageRateLimitHeadroomPercentage = activeAccountViewModel?.SecondaryUsageAverageRateLimitHeadroomPercentage ?? 0;
        ActiveAccountPrimaryUsagePacemakerDisplayPercentage = activeAccountViewModel?.PrimaryUsagePacemakerDisplayPercentage ?? 0;
        ActiveAccountSecondaryUsagePacemakerDisplayPercentage = activeAccountViewModel?.SecondaryUsagePacemakerDisplayPercentage ?? 0;
        ActiveAccountPrimaryUsagePacemakerDifferencePercentage = activeAccountViewModel?.PrimaryUsagePacemakerDifferencePercentage ?? 0;
        ActiveAccountSecondaryUsagePacemakerDifferencePercentage = activeAccountViewModel?.SecondaryUsagePacemakerDifferencePercentage ?? 0;
    }

    private void SetLowUsageAccounts(IReadOnlyList<ProviderAccountViewModel> accountViewModels)
    {
        var lowUsageAccountViewModels = accountViewModels
            .Where(IsLowUsageAccount)
            .OrderBy(accountViewModel => GetLowestKnownUsageRemainingPercentage(accountViewModel))
            .ThenBy(accountViewModel => accountViewModel.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(accountViewModel => new DashboardLowUsageAccountViewModel(accountViewModel, _localizationService))
            .ToList();

        LowUsageAccounts.Clear();
        foreach (var lowUsageAccountViewModel in lowUsageAccountViewModels) LowUsageAccounts.Add(lowUsageAccountViewModel);

        HasLowUsageAccounts = LowUsageAccounts.Count > 0;
        HasNoLowUsageAccounts = LowUsageAccounts.Count == 0;
    }

    private static bool IsLowUsageAccount(ProviderAccountViewModel accountViewModel) => accountViewModel.IsPrimaryUsageUnderWarningThreshold || accountViewModel.IsSecondaryUsageUnderWarningThreshold || accountViewModel.HasMonthlyUsdCredits && accountViewModel.IsMonthlyUsageUnderWarningThreshold;

    private static int GetLowestKnownUsageRemainingPercentage(ProviderAccountViewModel accountViewModel)
    {
        var primaryUsageRemainingPercentage = accountViewModel.IsPrimaryUsageUnderWarningThreshold ? accountViewModel.PrimaryUsageRemainingPercentage : 101;
        var secondaryUsageRemainingPercentage = accountViewModel.IsSecondaryUsageUnderWarningThreshold ? accountViewModel.SecondaryUsageRemainingPercentage : 101;
        var monthlyUsageRemainingPercentage = accountViewModel.HasMonthlyUsdCredits && accountViewModel.IsMonthlyUsageUnderWarningThreshold ? accountViewModel.MonthlyUsageRemainingPercentage : 101;
        return Math.Min(Math.Min(primaryUsageRemainingPercentage, secondaryUsageRemainingPercentage), monthlyUsageRemainingPercentage);
    }

    private static int CalculateAverageUsageRemainingPercentage(IEnumerable<ProviderAccountViewModel> accountViewModels, Func<ProviderAccountViewModel, int> remainingPercentageSelector)
    {
        var knownRemainingPercentages = accountViewModels.Select(remainingPercentageSelector).Where(remainingPercentage => remainingPercentage >= 0).ToList();
        if (knownRemainingPercentages.Count == 0) return -1;
        return (int)Math.Round(knownRemainingPercentages.Average(), MidpointRounding.AwayFromZero);
    }

    private int ToDisplayPercentage(int usageRemainingPercentage) => usageRemainingPercentage < 0 ? 0 : UsagePacemakerHelper.ToDisplayPercentage(usageRemainingPercentage, _applicationSettings.UsageDisplayMode);

    private string GetProviderDisplayName(CliProviderKind providerKind) => providerKind switch { CliProviderKind.ClaudeCode => _localizationService.GetLocalizedString("Provider_ClaudeCodeDisplayName"), CliProviderKind.Zai => _localizationService.GetLocalizedString("Provider_ZaiDisplayName"), CliProviderKind.OpenCodeGo => _localizationService.GetLocalizedString("Provider_OpenCodeGoDisplayName"), CliProviderKind.Ollama => _localizationService.GetLocalizedString("Provider_OllamaDisplayName"), CliProviderKind.Neuralwatt => _localizationService.GetLocalizedString("Provider_NeuralwattDisplayName"), CliProviderKind.ClaudeDesktop => _localizationService.GetLocalizedString("Provider_ClaudeDesktopDisplayName"), CliProviderKind.Kimi => _localizationService.GetLocalizedString("Provider_KimiDisplayName"), _ => _localizationService.GetLocalizedString("Provider_CodexDisplayName") };

    private static DateTimeOffset? GetUsageResetAt(ProviderUsageWindow providerUsageWindow)
    {
        if (providerUsageWindow.ResetAt is not null) return providerUsageWindow.ResetAt;
        if (providerUsageWindow.ResetAfterSeconds < 0) return null;
        return DateTimeOffset.UtcNow.AddSeconds(providerUsageWindow.ResetAfterSeconds);
    }

    private string FormatUsageDisplayPercentage(int usageRemainingPercentage) => usageRemainingPercentage < 0 ? _localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownUsage") : _localizationService.GetFormattedString(_applicationSettings.UsageDisplayMode == UsageDisplayMode.Used ? "ProviderAccountViewModel_UsageUsedOnlyFormat" : "ProviderAccountViewModel_UsageRemainingOnlyFormat", ToDisplayPercentage(usageRemainingPercentage));

    private string FormatLowUsageAccountCount(int lowUsageAccountCount) => lowUsageAccountCount == 0 ? _localizationService.GetLocalizedString("DashboardPageViewModel_NoLowUsageAccounts") : _localizationService.GetFormattedString("DashboardPageViewModel_LowUsageAccountCountFormat", lowUsageAccountCount);


}

public sealed class DashboardLowUsageAccountViewModel(ProviderAccountViewModel accountViewModel, LocalizationService localizationService)
{
    public string DisplayName { get; } = accountViewModel.DisplayName;

    public string EmailAddress { get; } = accountViewModel.EmailAddress;

    public string StatusText { get; } = accountViewModel.StatusText;

    public string LastUsageRefreshText { get; } = accountViewModel.LastUsageRefreshText;

    public bool IsPrimaryUsageWarningVisible { get; } = accountViewModel.IsPrimaryUsageUnderWarningThreshold;

    public bool IsSecondaryUsageWarningVisible { get; } = accountViewModel.IsSecondaryUsageUnderWarningThreshold;

    public bool IsMonthlyUsageWarningVisible { get; } = accountViewModel.HasMonthlyUsdCredits && !accountViewModel.IsMonthlyUsdUsage && accountViewModel.IsMonthlyUsageUnderWarningThreshold;

    public string PrimaryUsageWarningText { get; } = localizationService.GetFormattedString("DashboardLowUsageAccountViewModel_LowUsageFormat", accountViewModel.PrimaryUsageWindowLabelText, accountViewModel.PrimaryUsageDisplayText);

    public string SecondaryUsageWarningText { get; } = localizationService.GetFormattedString("DashboardLowUsageAccountViewModel_LowUsageFormat", accountViewModel.SecondaryUsageWindowLabelText, accountViewModel.SecondaryUsageDisplayText);

    public string MonthlyUsageWarningText { get; } = localizationService.GetFormattedString("DashboardLowUsageAccountViewModel_LowUsageFormat", accountViewModel.MonthlyUsageWindowLabelText, accountViewModel.MonthlyUsageDisplayText);

    public int PrimaryUsageDisplayPercentage { get; } = accountViewModel.PrimaryUsageDisplayPercentage;

    public int SecondaryUsageDisplayPercentage { get; } = accountViewModel.SecondaryUsageDisplayPercentage;

    public int MonthlyUsageDisplayPercentage { get; } = accountViewModel.MonthlyUsageDisplayPercentage;
}
