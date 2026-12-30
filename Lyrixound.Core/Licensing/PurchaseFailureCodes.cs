using System;

namespace Lyrixound.Core.Licensing;

public static class PurchaseFailureCodes
{
    public const string NetworkError = "network_error";
    public const string ServerError = "server_error";
    public const string LicenseMismatch = "license_mismatch";
    public const string StoreUnavailable = "store_unavailable";
    public const string Unknown = "unknown";

    public static string FromException(Exception exception)
    {
        if (exception == null)
            return Unknown;

        if (exception is OperationCanceledException or TimeoutException)
            return NetworkError;

        var text = exception.GetType().Name + " " + exception.Message;
        if (ContainsAny(text, "network", "timeout", "timed out", "unreachable", "offline", "connection"))
            return NetworkError;

        if (ContainsAny(text, "server", "503", "502", "500", "unavailable"))
            return ServerError;

        return Unknown;
    }

    public static string Sanitize(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Unknown;

        return reason switch
        {
            NetworkError or ServerError or LicenseMismatch or StoreUnavailable or Unknown => reason,
            "cancelled" => Unknown,
            _ => Unknown
        };
    }

    private static bool ContainsAny(string text, params string[] needles)
    {
        foreach (var needle in needles)
        {
            if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
