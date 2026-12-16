using ScrcpyDeck.UI;

namespace ScrcpyDeck.Models;

public enum MdnsServiceKind
{
    Connect = 0,
    Pairing = 1,
    Other = 2
}

public sealed class MdnsServiceInfo
{
    public string InstanceName { get; init; } = string.Empty;
    public string ServiceType { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public MdnsServiceKind Kind { get; init; }

    public string KindBadge => Kind switch
    {
        MdnsServiceKind.Pairing => "PAIRING",
        MdnsServiceKind.Connect => "CONNECT",
        _ => "MDNS"
    };

    public string ActionHint => Kind switch
    {
        MdnsServiceKind.Pairing => LocalizationManager.Tr("Use for Pairing", "Gunakan untuk Pairing"),
        MdnsServiceKind.Connect => LocalizationManager.Tr("Use for Connect", "Gunakan untuk Connect"),
        _ => LocalizationManager.Tr("Use Endpoint", "Pilih Endpoint")
    };
}
