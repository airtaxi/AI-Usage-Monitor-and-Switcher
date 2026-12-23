using CliAccountSwitcher.Api.Providers.Kimi.Models;
using CliAccountSwitcher.WinUI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CliAccountSwitcher.WinUI.Dialogs;

public sealed partial class AddKimiAccountDialog : ContentDialog
{
    private readonly ApplicationThemeService _applicationThemeService = App.Services.GetRequiredService<ApplicationThemeService>();
    private readonly LocalizationService _localizationService = App.Services.GetRequiredService<LocalizationService>();
    private readonly KimiAccountService _kimiAccountService = App.Services.GetRequiredService<KimiAccountService>();
    private bool _isAddingAccount;

    public AddKimiAccountDialog()
    {
        InitializeComponent();
        _applicationThemeService.ApplyThemeToElement(this);
        _applicationThemeService.ThemeChanged += OnApplicationThemeServiceThemeChanged;
    }

    private async void OnAddAccountButtonClicked(object sender, RoutedEventArgs routedEventArguments)
    {
        ErrorInfoBar.IsOpen = false;
        var apiKey = ApiKeyPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            ShowError(_localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar.Title"), _localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar.Message"));
            return;
        }

        ValidationProgressRing.IsActive = true;
        ValidationProgressRing.Visibility = Visibility.Visible;
        IsEnabled = false;

        try
        {
            await _kimiAccountService.AddApiKeyAsync(apiKey, AliasTextBox.Text, ServiceRegionComboBox.SelectedIndex == 1);
            _isAddingAccount = true;
            Hide();
        }
        catch (KimiAuthExpiredException) { ShowError(_localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar_InvalidApiKeyTitle"), _localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar_InvalidApiKeyMessage")); }
        catch { ShowError(_localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar.Title"), _localizationService.GetLocalizedString("AddKimiAccountDialog_ErrorInfoBar.Message")); }
        finally
        {
            if (!_isAddingAccount) IsEnabled = true;
            ValidationProgressRing.IsActive = false;
            ValidationProgressRing.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowError(string title, string message)
    {
        ErrorInfoBar.Title = title;
        ErrorInfoBar.Message = message;
        ErrorInfoBar.IsOpen = true;
    }

    private void OnApplicationThemeServiceThemeChanged(ElementTheme theme) => _applicationThemeService.ApplyThemeToElement(this);

    private void OnAddKimiAccountDialogClosing(ContentDialog sender, ContentDialogClosingEventArgs contentDialogClosingEventArguments) => _applicationThemeService.ThemeChanged -= OnApplicationThemeServiceThemeChanged;
}
