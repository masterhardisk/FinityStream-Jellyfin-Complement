#nullable enable

using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.FinityStream;

internal static class PushDeviceToken
{
    public static bool IsValid(string? token, string? provider, string? target = "token")
    {
        if (token is null || token.Length < 22 || token.Length > 2048)
        {
            return false;
        }
        return provider switch
        {
            "apns" => target == "token" && token.Length >= 32 && token.Length <= 200 && Regex.IsMatch(token, @"\A(?:[0-9a-fA-F]{2})+\z"),
            "fcm" when target == "fid" => Regex.IsMatch(token, @"\A[A-Za-z0-9_-]{22}\z"),
            "fcm" when target == "token" => token.Length >= 32 && token.All(character => character is >= '!' and <= '~'),
            _ => false,
        };
    }
}
