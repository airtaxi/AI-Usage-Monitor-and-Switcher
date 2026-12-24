using CliAccountSwitcher.Api.Providers.Abstractions;
using CliAccountSwitcher.Api.Providers.Kimi;
using CliAccountSwitcher.Api.Providers.Kimi.Models;
using CliAccountSwitcher.Api.Providers.Kimi.Models.Usage;
using CliAccountSwitcher.WinUI.Helpers;
using CliAccountSwitcher.WinUI.Models;
using System.Text.Json;

namespace CliAccountSwitcher.WinUI.Services;

public sealed class KimiAccountService : AccountServiceBase<KimiAccount>
{
    private readonly SemaphoreSlim _saveSemaphore = new(1, 1);
    private readonly HttpClient _httpClient;
    private readonly KimiUsageClient _kimiUsageClient;
    private string _activeAccountIdentifier = "";
    private bool _disposed;

    public KimiAccountService(ApplicationSettingsService applicationSettingsService, ApplicationNotificationService applicationNotificationService)
        : base(applicationSettingsService, applicationNotificationService)
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _kimiUsageClient = new KimiUsageClient(_httpClient);
    }

    public override CliProviderKind ProviderKind => CliProviderKind.Kimi;

    public override string BackupFileNamePrefix => "kimi-accounts";

    public override bool IsRenameSupported => true;

    public async Task<KimiAccount> AddApiKeyAsync(string apiKey, string customAlias, bool preferChinaEndpoint, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("The Kimi API key is required.", nameof(apiKey));

        var kimiUsageSnapshot = await _kimiUsageClient.GetUsageAsync(apiKey, preferChinaEndpoint, cancellationToken);
        var kimiAccount = new KimiAccount
        {
            ApiKey = apiKey.Trim(),
            PreferChinaEndpoint = preferChinaEndpoint || kimiUsageSnapshot.UsedChinaEndpoint,
            CustomAlias = customAlias.Trim(),
            LastKimiUsageSnapshot = kimiUsageSnapshot,
            LastUsageRefreshTime = DateTimeOffset.UtcNow
        };
        kimiAccount.MarkAsValid();

        UpsertAccountState(kimiAccount);
        if (string.IsNullOrWhiteSpace(_activeAccountIdentifier)) _activeAccountIdentifier = kimiAccount.AccountIdentifier;
        await SynchronizeActiveStatusesAsync(cancellationToken);
        await SaveAccountStatesAsync(cancellationToken);
        NotifyAccountsChanged();
        return kimiAccount;
    }

    public override async Task RenameAccountAsync(string accountIdentifier, string customAlias, CancellationToken cancellationToken = default)
    {
        var kimiAccount = FindAccountState(accountIdentifier) ?? throw new InvalidOperationException("The account does not exist.");
        kimiAccount.CustomAlias = customAlias.Trim();
        await SaveAccountStatesAsync(cancellationToken);
        NotifyAccountsChanged();
    }

    public override async Task ExportBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(backupFilePath) ?? Constants.BackupsDirectory);
        if (File.Exists(backupFilePath)) File.Delete(backupFilePath);
        var kimiAccountStoreDocument = CreateStoreDocumentSnapshot();
        await using var fileStream = File.Create(backupFilePath);
        await JsonSerializer.SerializeAsync(fileStream, kimiAccountStoreDocument, CodexAccountJsonSerializerContext.Default.KimiAccountStoreDocument, cancellationToken);
    }

    public override async Task<ProviderAccountBackupImportResult> ImportBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        var hasExistingAccounts = GetAccountStatesSnapshot().Count > 0;
        var providerAccountBackupImportResult = new ProviderAccountBackupImportResult();
        var importedAccountIdentifiers = new HashSet<string>(StringComparer.Ordinal);
        var importedAccounts = new List<KimiAccount>();

        KimiAccountStoreDocument storeDocument;
        try
        {
            using var fileStream = File.OpenRead(backupFilePath);
            storeDocument = await JsonSerializer.DeserializeAsync(fileStream, CodexAccountJsonSerializerContext.Default.KimiAccountStoreDocument, cancellationToken) ?? new KimiAccountStoreDocument();
        }
        catch { return new ProviderAccountBackupImportResult { FailureCount = 1 }; }

        foreach (var candidateAccount in storeDocument.Accounts)
        {
            var accountIdentifier = candidateAccount.AccountIdentifier;
            if (string.IsNullOrWhiteSpace(accountIdentifier) || ContainsAccountState(accountIdentifier) || importedAccountIdentifiers.Contains(accountIdentifier))
            {
                providerAccountBackupImportResult.DuplicateCount++;
                continue;
            }

            UpsertAccountState(candidateAccount);
            importedAccountIdentifiers.Add(accountIdentifier);
            importedAccounts.Add(candidateAccount);
            providerAccountBackupImportResult.SuccessCount++;
        }

        if (providerAccountBackupImportResult.SuccessCount > 0)
        {
            if (!hasExistingAccounts)
            {
                var autoActivateTarget = PickAutoActivateTarget(importedAccounts);
                if (autoActivateTarget is not null) await ActivateAccountCoreAsync(autoActivateTarget, cancellationToken);
            }
            await SynchronizeActiveStatusesAsync(cancellationToken);
            await SaveAccountStatesAsync(cancellationToken);
            NotifyAccountsChanged();
        }

        return providerAccountBackupImportResult;
    }

    public override void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _saveSemaphore.Dispose();
        _httpClient.Dispose();
        base.Dispose();
    }

    protected override ProviderAccount CreateProviderAccount(KimiAccount kimiAccount) => new()
    {
        ProviderKind = CliProviderKind.Kimi,
        AccountIdentifier = kimiAccount.AccountIdentifier,
        ProviderAccountIdentifier = kimiAccount.AccountIdentifier,
        AccountDetailText = BuildApiKeyPreview(kimiAccount.ApiKey),
        CustomAlias = kimiAccount.CustomAlias,
        DisplayName = kimiAccount.DisplayName,
        EmailAddress = "",
        PlanType = kimiAccount.PlanType,
        IsActive = kimiAccount.IsActive,
        IsTokenExpired = kimiAccount.IsTokenExpired,
        LastProviderUsageSnapshot = CreateProviderUsageSnapshot(kimiAccount.LastKimiUsageSnapshot),
        LastUsageRefreshTime = kimiAccount.LastUsageRefreshTime
    };

    protected override string GetAccountIdentifier(KimiAccount kimiAccount) => kimiAccount.AccountIdentifier;

    protected override string GetDisplayName(KimiAccount kimiAccount) => kimiAccount.DisplayName;

    protected override bool GetIsActive(KimiAccount kimiAccount) => kimiAccount.IsActive;

    protected override void SetIsActive(KimiAccount kimiAccount, bool isActive) => kimiAccount.IsActive = isActive;

    protected override bool GetIsTokenExpired(KimiAccount kimiAccount) => kimiAccount.IsTokenExpired;

    protected override void MarkAccountAsExpired(KimiAccount kimiAccount) => kimiAccount.MarkAsExpired();

    protected override ProviderUsageSnapshot GetProviderUsageSnapshot(KimiAccount kimiAccount) => CreateProviderUsageSnapshot(kimiAccount.LastKimiUsageSnapshot);

    protected override DateTimeOffset? GetLastUsageRefreshTime(KimiAccount kimiAccount) => kimiAccount.LastUsageRefreshTime;

    protected override Task<IReadOnlyList<KimiAccount>> LoadAccountStatesCoreAsync(CancellationToken cancellationToken)
    {
        var storeDocument = LoadStoreDocument();
        _activeAccountIdentifier = storeDocument.ActiveAccountIdentifier ?? "";
        return Task.FromResult<IReadOnlyList<KimiAccount>>(storeDocument.Accounts);
    }

    protected override async Task SaveAccountStatesAsync(CancellationToken cancellationToken)
    {
        await _saveSemaphore.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(Constants.UserDataDirectory);
            var kimiAccountStoreDocument = CreateStoreDocumentSnapshot();
            await using var fileStream = File.Create(Constants.KimiAccountsFilePath);
            await JsonSerializer.SerializeAsync(fileStream, kimiAccountStoreDocument, CodexAccountJsonSerializerContext.Default.KimiAccountStoreDocument, cancellationToken);
        }
        finally { _saveSemaphore.Release(); }
    }

    protected override Task<string> ReadActiveAccountIdentifierAsync(CancellationToken cancellationToken) => Task.FromResult(_activeAccountIdentifier);

    protected override Task<ProviderActivationFollowUp> ActivateAccountCoreAsync(KimiAccount kimiAccount, CancellationToken cancellationToken)
    {
        _activeAccountIdentifier = GetAccountIdentifier(kimiAccount);
        return Task.FromResult(ProviderActivationFollowUp.None);
    }

    protected override async Task<ProviderUsageSnapshot> RefreshAccountUsageCoreAsync(KimiAccount kimiAccount, CancellationToken cancellationToken)
    {
        var kimiUsageSnapshot = await _kimiUsageClient.GetUsageAsync(kimiAccount.ApiKey, kimiAccount.PreferChinaEndpoint, cancellationToken);
        if (kimiUsageSnapshot.UsedChinaEndpoint && !kimiAccount.PreferChinaEndpoint) kimiAccount.PreferChinaEndpoint = true;
        if (string.IsNullOrWhiteSpace(kimiUsageSnapshot.PlanLevel)) kimiUsageSnapshot.PlanLevel = kimiAccount.PlanType;
        kimiAccount.LastKimiUsageSnapshot = kimiUsageSnapshot;
        kimiAccount.LastUsageRefreshTime = DateTimeOffset.UtcNow;
        kimiAccount.MarkAsValid();
        return CreateProviderUsageSnapshot(kimiUsageSnapshot);
    }

    protected override bool IsAccountExpiredException(Exception exception) => exception is KimiAuthExpiredException;

    private KimiAccountStoreDocument LoadStoreDocument()
    {
        try
        {
            if (!File.Exists(Constants.KimiAccountsFilePath)) return new KimiAccountStoreDocument();
            using var fileStream = File.OpenRead(Constants.KimiAccountsFilePath);
            return JsonSerializer.Deserialize(fileStream, CodexAccountJsonSerializerContext.Default.KimiAccountStoreDocument) ?? new KimiAccountStoreDocument();
        }
        catch { return new KimiAccountStoreDocument(); }
    }

    private KimiAccountStoreDocument CreateStoreDocumentSnapshot() => new()
    {
        Accounts = [.. GetAccountStatesSnapshot()],
        ActiveAccountIdentifier = _activeAccountIdentifier ?? ""
    };

    private static ProviderUsageSnapshot CreateProviderUsageSnapshot(KimiUsageSnapshot kimiUsageSnapshot)
    {
        var snapshot = kimiUsageSnapshot ?? new KimiUsageSnapshot();
        return new ProviderUsageSnapshot
        {
            ProviderKind = CliProviderKind.Kimi,
            PlanType = snapshot.PlanLevel,
            FiveHour = CreateProviderUsageWindow(snapshot.FiveHour),
            SevenDay = CreateProviderUsageWindow(snapshot.SevenDay),
            Monthly = CreateProviderUsageWindow(snapshot.Monthly)
        };
    }

    private static ProviderUsageWindow CreateProviderUsageWindow(KimiUsageWindow kimiUsageWindow)
    {
        var window = kimiUsageWindow ?? new KimiUsageWindow();
        return new ProviderUsageWindow
        {
            UsedPercentage = window.UsedPercentage,
            RemainingPercentage = window.RemainingPercentage,
            ResetAfterSeconds = window.ResetAfterSeconds,
            ResetAt = window.ResetAt
        };
    }

    private static string BuildApiKeyPreview(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return "";
        return apiKey.Length <= 18 ? apiKey : $"{apiKey[..8]}...{apiKey[^6..]}";
    }
}
