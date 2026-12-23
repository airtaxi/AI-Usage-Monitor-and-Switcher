using System.Collections.Generic;

namespace CliAccountSwitcher.WinUI.Models;

public sealed class KimiAccountStoreDocument
{
    public int Version { get; set; } = 1;

    public List<KimiAccount> Accounts { get; set; } = [];

    public string ActiveAccountIdentifier { get; set; } = "";
}
