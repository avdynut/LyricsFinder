using Lyrixound.Configuration;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public class GaMeasurementClient
{
    public const string MeasurementId = "G-23L4SNENEV";
    public const int MaxParameterLength = 100;
    private const int MaxAttempts = 3;
    private const int MaxQueuedEvents = 50;

    private static readonly string ApiSecret = GaSecrets.ApiSecret ?? "";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly string AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
    private readonly Settings _settings;
    private readonly ConcurrentQueue<PendingEvent> _queue = new();
    private int _queued;
    private int _flushing;

    public GaMeasurementClient(Settings settings)
    {
        _settings = settings;
#if !DEBUG
        if (string.IsNullOrWhiteSpace(ApiSecret))
        {
            _logger.Error("LYRIXOUND_GA_API_SECRET is missing; analytics events will not be sent.");
        }
#endif
    }

    public void Track(string eventName, IReadOnlyDictionary<string, object> extra = null)
    {
#if DEBUG
        return;
#else
        if (!_settings.AnalyticsEnabled || string.IsNullOrWhiteSpace(ApiSecret))
            return;

        var parameters = new Dictionary<string, object>
        {
            ["app_version"] = AppVersion
        };
        if (extra != null)
        {
            foreach (var pair in extra)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null)
                    continue;
                parameters[pair.Key] = pair.Value is string text ? Truncate(text) : pair.Value;
            }
        }

        if (Interlocked.Increment(ref _queued) > MaxQueuedEvents)
        {
            Interlocked.Decrement(ref _queued);
            _logger.Debug("GA queue is full; dropping {Event}", eventName);
            return;
        }

        _queue.Enqueue(new PendingEvent(eventName, parameters));
        _ = FlushAsync();
#endif
    }

    public static string Truncate(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= MaxParameterLength)
            return value;
        return value.Substring(0, MaxParameterLength);
    }

    private async Task FlushAsync()
    {
        if (Interlocked.Exchange(ref _flushing, 1) == 1)
            return;

        try
        {
            while (_queue.TryDequeue(out var pending))
            {
                Interlocked.Decrement(ref _queued);
                await SendWithRetryAsync(pending).ConfigureAwait(false);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _flushing, 0);
            if (!_queue.IsEmpty)
                _ = FlushAsync();
        }
    }

    private async Task SendWithRetryAsync(PendingEvent pending)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (await TrySendAsync(pending).ConfigureAwait(false))
                return;

            if (attempt < MaxAttempts)
                await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt)).ConfigureAwait(false);
        }

        _logger.Debug("GA event {Event} was dropped after retries", pending.Name);
    }

    private async Task<bool> TrySendAsync(PendingEvent pending)
    {
        try
        {
            var clientId = EnsureClientId();
            var body = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["client_id"] = clientId,
                ["events"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["name"] = pending.Name,
                        ["params"] = pending.Parameters
                    }
                }
            });

            var url = $"https://www.google-analytics.com/mp/collect?measurement_id={MeasurementId}&api_secret={ApiSecret}";
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(url, content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return true;

            _logger.Debug("GA event {Event} was not accepted: {Status}", pending.Name, (int)response.StatusCode);
            return (int)response.StatusCode < 500 && (int)response.StatusCode != 429;
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "GA event {Event} was not sent", pending.Name);
            return false;
        }
    }

    private string EnsureClientId()
    {
        if (!string.IsNullOrWhiteSpace(_settings.AnalyticsClientId))
            return _settings.AnalyticsClientId;

        _settings.AnalyticsClientId = Guid.NewGuid().ToString();
        _settings.Save();
        return _settings.AnalyticsClientId;
    }

    private sealed record PendingEvent(string Name, Dictionary<string, object> Parameters);
}
