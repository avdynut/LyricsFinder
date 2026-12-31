using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace LyricsProviders;

internal static class ProviderLog
{
    public static void WriteFailure(Logger logger, string provider, Exception ex)
    {
        if (IsExpectedMiss(ex))
        {
            logger.Warn(ex, "{Provider} lyrics lookup missed", provider);
            return;
        }

        logger.Error(ex, "Error fetching lyrics from {Provider}", provider);
    }

    public static bool IsExpectedMiss(Exception ex) => ex switch
    {
        LyricsNotFoundException => true,
        OperationCanceledException => true,
        TimeoutException => true,
        HttpRequestException http when http.StatusCode is HttpStatusCode.NotFound
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.Unauthorized
            or HttpStatusCode.Forbidden => true,
        HttpRequestException => true,
        _ => false
    };
}
