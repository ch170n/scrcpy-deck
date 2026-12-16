namespace ScrcpyDeck.Models;

public sealed class AdbDeviceInfo
{
    public string Serial { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string Product { get; init; } = string.Empty;
    public string TransportId { get; init; } = string.Empty;

    public bool IsOnline => string.Equals(State, "device", StringComparison.OrdinalIgnoreCase);
    public bool IsWireless => Serial.Contains(':') || Serial.Contains("._tcp", StringComparison.OrdinalIgnoreCase);

    public string DisplayName
    {
        get
        {
            var tag = IsWireless ? "Wi-Fi" : "USB";
            var name = string.IsNullOrWhiteSpace(Model) ? Serial : $"{Model} ({Serial})";
            return IsOnline ? $"[{tag}] {name}" : $"[{tag}] {name} — {State}";
        }
    }

    public override string ToString() => DisplayName;
}
