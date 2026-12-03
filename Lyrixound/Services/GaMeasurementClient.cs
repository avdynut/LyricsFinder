using Lyrixound.Configuration;
using NLog;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public class GaMeasurementClient
{
    public const string MeasurementId = "G-23L4SNENEV";
    public const int MaxParameterLength = 100;

    private static readonly string ApiSecret = GaSecrets.ApiSecret ?? "";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly string AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
    private readonly Settings _settings;

    public GaMeasurementClient(Settings settings)
    {
        _settings = settings;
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

        _ = SendAsync(eventName, parameters);
#endif
    }

    public static string Truncate(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= MaxParameterLength)
            return value;
        return value.Substring(0, MaxParameterLength);
    }

    private async Task SendAsync(string eventName, Dictionary<string, object> parameters)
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
                        ["name"] = eventName,
                        ["params"] = parameters
                    }
                }
            });

            var url = $"https://www.google-analytics.com/mp/collect?measurement_id={MeasurementId}&api_secret={ApiSecret}";
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(url, content);
            if (!response.IsSuccessStatusCode)
                _logger.Debug("GA event {Event} was not accepted: {Status}", eventName, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "GA event {Event} was not sent", eventName);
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
}
