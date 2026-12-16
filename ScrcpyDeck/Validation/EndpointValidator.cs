namespace ScrcpyDeck.Validation;

/// <summary>
/// Pure, UI-independent validation utilities for numeric fields, IPv4(:Port) endpoints,
/// ADB target serials, and scrcpy --mouse-bind patterns.
/// </summary>
public static class EndpointValidator
{
    public static bool IsAsciiDigitsOnly(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsValidPartialIpPort(string? candidate)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return true;
        }

        int colonCount = 0;
        int colonIndex = -1;

        for (int i = 0; i < candidate.Length; i++)
        {
            char c = candidate[i];
            bool isAsciiDigit = c >= '0' && c <= '9';
            if (!isAsciiDigit && c != '.' && c != ':')
            {
                return false;
            }

            if (c == ':')
            {
                colonCount++;
                colonIndex = i;
                if (colonCount > 1)
                {
                    return false;
                }
            }
        }

        string ipPart = colonIndex >= 0 ? candidate[..colonIndex] : candidate;
        string? portPart = colonIndex >= 0 ? candidate[(colonIndex + 1)..] : null;

        if (!IsValidPartialIpv4(ipPart, requireExactFourOctets: portPart is not null))
        {
            return false;
        }

        if (portPart is not null)
        {
            if (portPart.Length > 5)
            {
                return false;
            }

            if (portPart.Length > 0)
            {
                if (portPart[0] == '0')
                {
                    return false;
                }

                if (!int.TryParse(portPart, out int port) || port < 1 || port > 65535)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public static bool IsCompleteIpv4Port(string? value, bool requirePort = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (!IsValidPartialIpPort(trimmed))
        {
            return false;
        }

        int colonIdx = trimmed.IndexOf(':');
        if (colonIdx < 0)
        {
            return !requirePort && IsValidPartialIpv4(trimmed, requireExactFourOctets: true);
        }

        string ipPart = trimmed[..colonIdx];
        string portPart = trimmed[(colonIdx + 1)..];
        return IsValidPartialIpv4(ipPart, requireExactFourOctets: true) && portPart.Length > 0;
    }

    public static bool IsValidMouseBind(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string[] parts = value.Trim().Split(':');
        if (parts.Length is < 1 or > 2)
        {
            return false;
        }

        foreach (string part in parts)
        {
            if (part.Length != 4)
            {
                return false;
            }

            foreach (char ch in part)
            {
                if (ch is not ('+' or '-' or 'b' or 'h' or 's' or 'n'))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public static bool IsValidIpv4(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        return !trimmed.Contains(':') && IsValidPartialIpv4(trimmed, requireExactFourOctets: true);
    }

    public static bool IsValidPort(int port) => port is >= 1 and <= 65535;

    public static bool IsValidPortRange(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string[] parts = value.Trim().Split(':');
        if (parts.Length is < 1 or > 2)
        {
            return false;
        }

        foreach (string part in parts)
        {
            if (part.Length is < 1 or > 5 || part[0] == '0' || !IsAsciiDigitsOnly(part))
            {
                return false;
            }

            if (!int.TryParse(part, out int port) || !IsValidPort(port))
            {
                return false;
            }
        }

        return true;
    }

    public static bool HasNoControlChars(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        foreach (char ch in value)
        {
            if (char.IsControl(ch))
            {
                return false;
            }
        }

        return true;
    }

    public static string StripControlChars(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (HasNoControlChars(value))
        {
            return value.Trim();
        }

        var chars = new char[value.Length];
        int len = 0;
        foreach (char ch in value)
        {
            if (!char.IsControl(ch))
            {
                chars[len++] = ch;
            }
        }

        return new string(chars, 0, len).Trim();
    }

    /// <summary>
    /// Mirrors scrcpy/app/src/server.c validate_string() by rejecting control characters
    /// and shell metacharacters that cannot safely cross Android's adb shell boundary.
    /// </summary>
    public static bool IsSafeScrcpyServerParam(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        const string forbidden = " ;'\"*$?&`#\\|<>[]{}()!~";
        foreach (char ch in value)
        {
            if (char.IsControl(ch) || forbidden.Contains(ch))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsSafeAdbSerialOrTarget(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        if (trimmed[0] == '-')
        {
            return false;
        }

        foreach (char ch in trimmed)
        {
            if (char.IsControl(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidPartialIpv4(string ipPart, bool requireExactFourOctets)
    {
        if (string.IsNullOrEmpty(ipPart) || ipPart[0] == '.')
        {
            return false;
        }

        if (requireExactFourOctets && ipPart[^1] == '.')
        {
            return false;
        }

        string[] segments = ipPart.Split('.');
        if (requireExactFourOctets ? segments.Length != 4 : segments.Length > 4)
        {
            return false;
        }

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (segment.Length == 0)
            {
                bool isLastEmptySegment = i == segments.Length - 1;
                if (!isLastEmptySegment)
                {
                    return false;
                }

                continue;
            }

            if (segment.Length > 3)
            {
                return false;
            }

            if (!int.TryParse(segment, out int octet) || octet < 0 || octet > 255)
            {
                return false;
            }
        }

        return true;
    }
}
