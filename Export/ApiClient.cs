using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace TownOfUsStatsExporter.Export;

/// <summary>
/// Result of sending a payload to the API.
/// </summary>
public enum SendResult
{
    /// <summary>Accepted by the API.</summary>
    Success,

    /// <summary>Network error, timeout or 5xx/429 - worth retrying later.</summary>
    Retryable,

    /// <summary>Rejected by the API (4xx: validation, auth, duplicate) - retrying will not help.</summary>
    Rejected,
}

/// <summary>
/// HTTP client for sending data to API.
/// </summary>
public static class ApiClient
{
    private static readonly HttpClient HttpClient = CreateClient();

    /// <summary>
    /// Builds the final API URL: appends "/among-data" when missing.
    /// </summary>
    /// <param name="endpoint">The configured endpoint.</param>
    /// <returns>The URL to post to.</returns>
    public static string BuildApiUrl(string endpoint)
    {
        var apiUrl = endpoint.Trim().TrimEnd('/');
        return apiUrl.EndsWith("/among-data", StringComparison.OrdinalIgnoreCase) ? apiUrl : apiUrl + "/among-data";
    }

    /// <summary>
    /// Sends an already serialized game stats payload to the API endpoint.
    /// </summary>
    /// <param name="json">The JSON payload.</param>
    /// <param name="endpoint">The configured API endpoint.</param>
    /// <returns>The send result.</returns>
    public static async Task<SendResult> SendToApiAsync(string json, string endpoint)
    {
        var apiUrl = BuildApiUrl(endpoint);
        if (apiUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            TownOfUsStatsPlugin.Logger.LogWarning("API endpoint uses plain HTTP - token and secret are sent unencrypted");
        }

        try
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await HttpClient.PostAsync(apiUrl, content);
            var body = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                TownOfUsStatsPlugin.Logger.LogInfo($"API accepted game stats ({(int)response.StatusCode})");
                TownOfUsStatsPlugin.Logger.LogDebug($"API response: {body}");
                return SendResult.Success;
            }

            var code = (int)response.StatusCode;
            TownOfUsStatsPlugin.Logger.LogError($"API returned error: {code} - {body}");
            return code >= 500 || code == 429 || code == 408 ? SendResult.Retryable : SendResult.Rejected;
        }
        catch (HttpRequestException httpEx)
        {
            TownOfUsStatsPlugin.Logger.LogError($"HTTP error sending to API: {httpEx.Message}");
        }
        catch (TaskCanceledException)
        {
            TownOfUsStatsPlugin.Logger.LogError($"API request timeout ({HttpClient.Timeout.TotalSeconds}s exceeded)");
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Unexpected error sending to API: {ex.Message}");
        }

        return SendResult.Retryable;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.Add("User-Agent", $"TownOfUs-StatsExporter/{TownOfUsStatsPlugin.PluginVersion}");
        return client;
    }
}
