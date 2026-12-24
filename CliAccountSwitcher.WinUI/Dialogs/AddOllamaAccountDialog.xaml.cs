using CliAccountSwitcher.Api.Providers.Ollama.Models;
using CliAccountSwitcher.WinUI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CliAccountSwitcher.WinUI.Dialogs;

public sealed partial class AddOllamaAccountDialog : ContentDialog
{
    private readonly ApplicationThemeService _applicationThemeService = App.Services.GetRequiredService<ApplicationThemeService>();
    private readonly LocalizationService _localizationService = App.Services.GetRequiredService<LocalizationService>();
    private readonly OllamaAccountService _ollamaAccountService = App.Services.GetRequiredService<OllamaAccountService>();
    private bool _isAddingAccount;

    public AddOllamaAccountDialog()
    {
        InitializeComponent();
        _applicationThemeService.ApplyThemeToElement(this);
        _applicationThemeService.ThemeChanged += OnApplicationThemeServiceThemeChanged;
    }

    private async void OnAddAccountButtonClicked(object sender, RoutedEventArgs e)
    {
        ErrorInfoBar.IsOpen = false;
        var apiKey = ApiKeyPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            ShowError(_localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar.Title"), _localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar.Message"));
            return;
        }

        ValidationProgressRing.IsActive = true;
        ValidationProgressRing.Visibility = Visibility.Visible;
        IsEnabled = false;

        try
        {
            await _ollamaAccountService.AddApiKeyAsync(apiKey, AliasTextBox.Text);
            _isAddingAccount = true;
            Hide();
        }
        catch (OllamaAuthExpiredException) { ShowError(_localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar_InvalidApiKeyTitle"), _localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar_InvalidApiKeyMessage")); }
        catch { ShowError(_localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar.Title"), _localizationService.GetLocalizedString("AddOllamaAccountDialog_ErrorInfoBar.Message")); }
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

    private void OnAddOllamaAccountDialogClosing(ContentDialog sender, ContentDialogClosingEventArgs e) => _applicationThemeService.ThemeChanged -= OnApplicationThemeServiceThemeChanged;
}
