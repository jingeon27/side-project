using System.Net;

namespace EarthB.Online;

// The key is a fragment for copying only. It is never part of the HTTP request target or a log.
public static class Invitation
{
    public static bool TryParse(string input, out Uri endpoint, out string key)
    {
        key = string.Empty;
        endpoint = null!;
        if (string.IsNullOrWhiteSpace(input) || input.Length > 2048) return false;
        var text = input.Trim();
        var marker = text.IndexOf('#');
        if (marker <= 0 || !Uri.TryCreate(text[..marker], UriKind.Absolute, out var address) ||
            address.UserInfo.Length != 0 || address.Query.Length != 0 ||
            address.AbsolutePath is not ("/" or "/earth" or "/earth/") ||
            address.Scheme != "wss" && !(address.Scheme == "ws" && IsLocal(address))) return false;
        var token = text[(marker + 1)..];
        if (token.Length is < 16 or > 256 || token.Any(c => c is < '!' or > '~')) return false;
        endpoint = new Uri(address, Wire.Path);
        key = token;
        return true;
    }

    private static bool IsLocal(Uri address)
    {
        if (address.IsLoopback) return true;
        if (!IPAddress.TryParse(address.Host, out var ip)) return false;
        return ip.GetAddressBytes() switch
        {
            [10, _, _, _] or [192, 168, _, _] or [172, >= 16 and <= 31, _, _] => true,
            _ => false
        };
    }
}
