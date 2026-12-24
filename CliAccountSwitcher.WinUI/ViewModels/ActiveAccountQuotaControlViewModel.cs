using CliAccountSwitcher.WinUI.Helpers;
using CliAccountSwitcher.WinUI.Models;
using CliAccountSwitcher.WinUI.Services;
using CliAccountSwitcher.WinUI.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Microsoft.UI.Dispatching;
using System;
using System.ComponentModel;

namespace CliAccountSwitcher.WinUI.ViewModels;

public sealed partial class ActiveAccountQuotaControlViewModel(LocalizationService localizationService, DispatcherQueue dispatcherQueue) : ObservableObject
{
    private DashboardPageViewModel _dashboardViewModel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ManageAccountsButtonColumnSpan))]
    public partial bool ShouldShowRefreshButton { get; set; }

    [ObservableProperty]
    public partial bool ShouldUseMainWindowNavigation { get; set; }

    public DashboardPageViewModel DashboardViewModel
    {
        get => _dashboardViewModel;
        set
        {
            if (ReferenceEquals(_dashboardViewModel, value)) return;
            _dashboardViewModel?.PropertyChanged -= OnDashboardViewModelPropertyChanged;

            SetProperty(ref _dashboardViewModel, value);

            _dashboardViewModel?.PropertyChanged += OnDashboardViewModelPropertyChanged;
            RefreshActiveAccountProperties();
        }
    }

    public int ManageAccountsButtonColumnSpan => ShouldShowRefreshButton ? 1 : 2;

    public bool HasActiveAccount => DashboardViewModel?.HasActiveAccount == true;

    public bool HasNoActiveAccount => DashboardViewModel?.HasNoActiveAccount != false;

    public string ActiveAccountDisplayNameText => DashboardViewModel?.ActiveAccountDisplayNameText ?? "";

    public string ActiveAccountEmailAddressText => DashboardViewModel?.ActiveAccountEmailAddressText ?? "";

    public bool IsActiveAccountEmailAddressVisible => DashboardViewModel?.IsActiveAccountEmailAddressVisible != false;

    public string ActiveAccountPlanText => DashboardViewModel?.ActiveAccountPlanText ?? "";

    public string ActiveAccountPrimaryUsageDisplayText => DashboardViewModel?.ActiveAccountPrimaryUsageDisplayText ?? "";

    public string ActiveAccountPrimaryUsageLabelText => DashboardViewModel?.IsActiveAccountMonthlyUsdUsage == true ? localizationService.GetLocalizedString("DashboardPage_ActiveMonthlyUsdCreditsLabelText") : DashboardViewModel?.IsActiveAccountMonthlyOnlyUsage == true ? localizationService.GetLocalizedString("DashboardPage_ActiveMonthlyUsageLabelTextBlock.Text") : localizationService.GetLocalizedString("DashboardPage_ActivePrimaryUsageLabelTextBlock.Text");

    public bool IsActiveAccountLegacyUsage => DashboardViewModel?.IsActiveAccountMonthlyUsdUsage != true && DashboardViewModel?.IsActiveAccountMonthlyOnlyUsage != true;

    public bool IsActiveAccountMonthlyOnlyUsage => DashboardViewModel?.IsActiveAccountMonthlyOnlyUsage == true;

    public bool IsActiveAccountRemainingCreditVisible => DashboardViewModel?.IsActiveAccountRemainingCreditVisible == true && !IsActiveAccountLegacyUsage;

    public bool IsActiveAccountLegacyRemainingCreditVisible => DashboardViewModel?.IsActiveAccountRemainingCreditVisible == true && IsActiveAccountLegacyUsage;

    public bool IsActiveAccountRemainingCreditDetailVisible => DashboardViewModel?.IsActiveAccountRemainingCreditDetailVisible == true;

    public string ActiveAccountRemainingCreditLabelText => localizationService.GetLocalizedString("DashboardPage_ActiveRemainingCreditLabelText");

    public string ActiveAccountRemainingCreditText => DashboardViewModel?.ActiveAccountRemainingCreditText ?? "";

    public string ActiveAccountRemainingCreditDetailText => DashboardViewModel?.ActiveAccountRemainingCreditDetailText ?? "";

    public string ActiveAccountSecondaryUsageDisplayText => DashboardViewModel?.ActiveAccountSecondaryUsageDisplayText ?? "";

    public int ActiveAccountPrimaryUsageDisplayPercentage => DashboardViewModel?.ActiveAccountPrimaryUsageDisplayPercentage ?? 0;

    public int ActiveAccountSecondaryUsageDisplayPercentage => DashboardViewModel?.ActiveAccountSecondaryUsageDisplayPercentage ?? 0;

    public int ActiveAccountPrimaryUsagePacemakerDisplayPercentage => DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDisplayPercentage ?? 0;

    public int ActiveAccountSecondaryUsagePacemakerDisplayPercentage => DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDisplayPercentage ?? 0;

    public string ActiveAccountPrimaryUsageResetText => DashboardViewModel?.IsActiveAccountMonthlyUsdUsage == true ? DashboardViewModel.ActiveAccountPrimaryUsageDetailText : FormatUsageReset(DashboardViewModel?.ActiveAccountPrimaryUsageResetAt);

    public string ActiveAccountSecondaryUsageResetText => FormatUsageReset(DashboardViewModel?.ActiveAccountSecondaryUsageResetAt);

    public string ActiveAccountLastUsageRefreshText => DashboardViewModel?.ActiveAccountLastUsageRefreshText ?? "";

    public bool IsActiveAccountPrimaryUsageUnderWarningThreshold => DashboardViewModel?.IsActiveAccountPrimaryUsageUnderWarningThreshold == true;

    public bool IsActiveAccountSecondaryUsageUnderWarningThreshold => DashboardViewModel?.IsActiveAccountSecondaryUsageUnderWarningThreshold == true;

    public bool IsActiveAccountPrimaryUsageOverAverageRateLimit => DashboardViewModel?.IsActiveAccountPrimaryUsageOverAverageRateLimit == true;

    public bool IsActiveAccountSecondaryUsageOverAverageRateLimit => DashboardViewModel?.IsActiveAccountSecondaryUsageOverAverageRateLimit == true;

    public bool IsActiveAccountPrimaryUsageAtAverageRateLimit => (IsActiveAccountLegacyUsage || IsActiveAccountMonthlyOnlyUsage) && !IsActiveAccountPrimaryUsageOverAverageRateLimit && (DashboardViewModel?.ActiveAccountPrimaryUsageAverageRateLimitHeadroomPercentage ?? 0) == 0;

    public bool IsActiveAccountSecondaryUsageAtAverageRateLimit => !IsActiveAccountSecondaryUsageOverAverageRateLimit && (DashboardViewModel?.ActiveAccountSecondaryUsageAverageRateLimitHeadroomPercentage ?? 0) == 0;

    public bool HasActiveAccountPrimaryUsageAverageRateLimitHeadroom => (DashboardViewModel?.ActiveAccountPrimaryUsageAverageRateLimitHeadroomPercentage ?? 0) > 0;

    public bool HasActiveAccountSecondaryUsageAverageRateLimitHeadroom => (DashboardViewModel?.ActiveAccountSecondaryUsageAverageRateLimitHeadroomPercentage ?? 0) > 0;

    public bool IsActiveAccountPrimaryUsageBelowPacemaker => (DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDifferencePercentage ?? 0) < 0;

    public bool IsActiveAccountSecondaryUsageBelowPacemaker => (DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDifferencePercentage ?? 0) < 0;

    public int ActiveAccountPrimaryUsageProgressBarZIndex => UsagePacemakerHelper.GetUsageProgressBarZIndex(ActiveAccountPrimaryUsageDisplayPercentage, DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDisplayPercentage ?? 0, DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDifferencePercentage ?? 0, DashboardViewModel?.UsageDisplayMode ?? UsageDisplayMode.Remaining);

    public int ActiveAccountPrimaryUsagePacemakerProgressBarZIndex => UsagePacemakerHelper.GetPacemakerProgressBarZIndex(ActiveAccountPrimaryUsageDisplayPercentage, DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDisplayPercentage ?? 0, DashboardViewModel?.ActiveAccountPrimaryUsagePacemakerDifferencePercentage ?? 0, DashboardViewModel?.UsageDisplayMode ?? UsageDisplayMode.Remaining);

    public int ActiveAccountSecondaryUsageProgressBarZIndex => UsagePacemakerHelper.GetUsageProgressBarZIndex(ActiveAccountSecondaryUsageDisplayPercentage, DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDisplayPercentage ?? 0, DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDifferencePercentage ?? 0, DashboardViewModel?.UsageDisplayMode ?? UsageDisplayMode.Remaining);

    public int ActiveAccountSecondaryUsagePacemakerProgressBarZIndex => UsagePacemakerHelper.GetPacemakerProgressBarZIndex(ActiveAccountSecondaryUsageDisplayPercentage, DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDisplayPercentage ?? 0, DashboardViewModel?.ActiveAccountSecondaryUsagePacemakerDifferencePercentage ?? 0, DashboardViewModel?.UsageDisplayMode ?? UsageDisplayMode.Remaining);

    public string ActiveAccountPrimaryUsageAverageRateStatusText => FormatUsageAverageRateStatus(DashboardViewModel?.ActiveAccountPrimaryUsageAverageRateLimitExceededPercentage ?? 0, DashboardViewModel?.ActiveAccountPrimaryUsageAverageRateLimitHeadroomPercentage ?? 0);

    public string ActiveAccountSecondaryUsageAverageRateStatusText => FormatUsageAverageRateStatus(DashboardViewModel?.ActiveAccountSecondaryUsageAverageRateLimitExceededPercentage ?? 0, DashboardViewModel?.ActiveAccountSecondaryUsageAverageRateLimitHeadroomPercentage ?? 0);

    public void RefreshTimeSensitiveProperties()
    {
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageResetText));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageResetText));
    }

    private void OnDashboardViewModelPropertyChanged(object _, PropertyChangedEventArgs __)
    {
        if (dispatcherQueue.HasThreadAccess) RefreshActiveAccountProperties();
        else dispatcherQueue.TryEnqueue(RefreshActiveAccountProperties);
    }

    [RelayCommand]
    private void ManageAccounts()
    {
        if (ShouldUseMainWindowNavigation)
        {
            MainWindow.NavigateToMainPageSection(MainPageNavigationSection.Accounts);
            return;
        }

        WeakReferenceMessenger.Default.Send(new ValueChangedMessage<MainPageNavigationSection>(MainPageNavigationSection.Accounts));
    }

    [RelayCommand]
    private void RefreshActiveAccount() => WeakReferenceMessenger.Default.Send(new ActiveAccountQuotaRefreshRequestedMessage());

    private void RefreshActiveAccountProperties()
    {
        OnPropertyChanged(nameof(HasActiveAccount));
        OnPropertyChanged(nameof(HasNoActiveAccount));
        OnPropertyChanged(nameof(ActiveAccountDisplayNameText));
        OnPropertyChanged(nameof(ActiveAccountEmailAddressText));
        OnPropertyChanged(nameof(IsActiveAccountEmailAddressVisible));
        OnPropertyChanged(nameof(ActiveAccountPlanText));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageDisplayText));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageLabelText));
        OnPropertyChanged(nameof(IsActiveAccountLegacyUsage));
        OnPropertyChanged(nameof(IsActiveAccountMonthlyOnlyUsage));
        OnPropertyChanged(nameof(IsActiveAccountRemainingCreditVisible));
        OnPropertyChanged(nameof(IsActiveAccountLegacyRemainingCreditVisible));
        OnPropertyChanged(nameof(IsActiveAccountRemainingCreditDetailVisible));
        OnPropertyChanged(nameof(ActiveAccountRemainingCreditLabelText));
        OnPropertyChanged(nameof(ActiveAccountRemainingCreditText));
        OnPropertyChanged(nameof(ActiveAccountRemainingCreditDetailText));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageDisplayText));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageDisplayPercentage));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageDisplayPercentage));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageResetText));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageResetText));
        OnPropertyChanged(nameof(ActiveAccountLastUsageRefreshText));
        OnPropertyChanged(nameof(IsActiveAccountPrimaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsActiveAccountSecondaryUsageUnderWarningThreshold));
        OnPropertyChanged(nameof(IsActiveAccountPrimaryUsageOverAverageRateLimit));
        OnPropertyChanged(nameof(IsActiveAccountSecondaryUsageOverAverageRateLimit));
        OnPropertyChanged(nameof(IsActiveAccountPrimaryUsageAtAverageRateLimit));
        OnPropertyChanged(nameof(IsActiveAccountSecondaryUsageAtAverageRateLimit));
        OnPropertyChanged(nameof(HasActiveAccountPrimaryUsageAverageRateLimitHeadroom));
        OnPropertyChanged(nameof(HasActiveAccountSecondaryUsageAverageRateLimitHeadroom));
        OnPropertyChanged(nameof(IsActiveAccountPrimaryUsageBelowPacemaker));
        OnPropertyChanged(nameof(IsActiveAccountSecondaryUsageBelowPacemaker));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageProgressBarZIndex));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsagePacemakerProgressBarZIndex));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageProgressBarZIndex));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsagePacemakerProgressBarZIndex));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsageAverageRateStatusText));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsageAverageRateStatusText));
        OnPropertyChanged(nameof(ActiveAccountPrimaryUsagePacemakerDisplayPercentage));
        OnPropertyChanged(nameof(ActiveAccountSecondaryUsagePacemakerDisplayPercentage));
    }

    private string FormatUsageReset(DateTimeOffset? usageResetTime)
    {
        if (usageResetTime is null) return localizationService.GetLocalizedString("ProviderAccountViewModel_UnknownResetTime");

        var resetAfterSeconds = Math.Max(0, Convert.ToInt64(Math.Ceiling((usageResetTime.Value - DateTimeOffset.UtcNow).TotalSeconds)));
        var resetAfterTimeSpan = TimeSpan.FromSeconds(resetAfterSeconds);
        var wholeDayCount = resetAfterTimeSpan.Days;
        if (wholeDayCount == 1) return localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterWithSingleDayFormat", resetAfterTimeSpan);
        if (wholeDayCount > 1) return localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterWithMultipleDaysFormat", wholeDayCount, resetAfterTimeSpan);
        return localizationService.GetFormattedString("ProviderAccountViewModel_ResetAfterFormat", resetAfterTimeSpan);
    }

    private string FormatUsageAverageRateStatus(int exceededPercentage, int headroomPercentage) => exceededPercentage > 0 ? localizationService.GetFormattedString("UsageAverageRateWarningFormat", exceededPercentage) : headroomPercentage > 0 ? localizationService.GetFormattedString("UsageAverageRateHeadroomFormat", headroomPercentage) : localizationService.GetLocalizedString("UsageAverageRateAtLimitText");
}
