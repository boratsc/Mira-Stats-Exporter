using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using TownOfUsStatsExporter.Config;
using TownOfUsStatsExporter.Models;

namespace TownOfUsStatsExporter.Export;

/// <summary>
/// Orchestrates stats export: collect on the main thread, write and send in the background.
/// </summary>
public static class StatsExporter
{
    // Cap for queued payloads so a dead endpoint can't fill the disk.
    private const int MaxPendingExports = 50;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly JsonSerializerOptions IndentedJsonOptions = new(JsonOptions) { WriteIndented = true };

    // One background export at a time, so the pending queue is never processed twice in parallel.
    private static readonly SemaphoreSlim SendLock = new(1, 1);

    private static string GameLogsFolder => Path.Combine(ApiConfigManager.DataFolder, "GameLogs");

    private static string PendingFolder => Path.Combine(ApiConfigManager.DataFolder, "PendingExports");

    /// <summary>
    /// Gets or sets the UTC time the current match started (set by GameStartPatch).
    /// </summary>
    public static DateTime? MatchStartUtc { get; set; }

    /// <summary>
    /// Collects game data. Must run on the main thread, right after TOU built EndGameData
    /// (TOU clears it again in EndGameManager.Start).
    /// </summary>
    /// <returns>The collected data with its config, or null when there is nothing to export.</returns>
    public static (GameStatsData Data, ApiConfig Config)? CollectGameStats()
    {
        var config = ApiConfigManager.ReadConfig();
        var sendToApi = config.IsValid();

        if (!sendToApi && config.EnableApiExport)
        {
            TownOfUsStatsPlugin.Logger.LogWarning("API configuration is incomplete (ApiToken, ApiEndpoint and Secret are required) - API export skipped");
        }

        if (!sendToApi && !config.SaveLocalBackup)
        {
            TownOfUsStatsPlugin.Logger.LogDebug("API export and local backup are disabled - skipping");
            return null;
        }

        var bridge = ReflectionBridgeProvider.GetBridge();
        var playerRecords = bridge.GetPlayerRecords();
        if (playerRecords.Count == 0)
        {
            TownOfUsStatsPlugin.Logger.LogWarning("No player data available - skipping export");
            return null;
        }

        var gameData = DataTransformer.TransformToExportFormat(
            playerRecords,
            bridge.GetPlayerHistory(),
            bridge.GetKilledPlayers(),
            bridge.GetWinningFaction(),
            config.ApiToken ?? string.Empty,
            config.Secret,
            MatchStartUtc);

        TownOfUsStatsPlugin.Logger.LogInfo($"Collected stats for {gameData.Players.Count} players");
        return (gameData, config);
    }

    /// <summary>
    /// Writes the local backup and sends data to the API (with retry queue). Safe to run off the main thread.
    /// </summary>
    /// <param name="data">The collected game data.</param>
    /// <param name="config">The config read during collection.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task WriteAndSendAsync(GameStatsData data, ApiConfig config)
    {
        await SendLock.WaitAsync();
        try
        {
            if (config.SaveLocalBackup)
            {
                await SaveLocalBackupAsync(data);
            }

            if (!config.IsValid())
            {
                return;
            }

            await SendPendingAsync(config);

            var json = JsonSerializer.Serialize(data, JsonOptions);
            if (await ApiClient.SendToApiAsync(json, config.ApiEndpoint!) == SendResult.Retryable)
            {
                await QueuePendingAsync(data);
            }
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Error during stats export: {ex}");
        }
        finally
        {
            SendLock.Release();
        }
    }

    private static async Task SaveLocalBackupAsync(GameStatsData data)
    {
        try
        {
            Directory.CreateDirectory(GameLogsFolder);
            var filePath = Path.Combine(GameLogsFolder, $"Game_{DateTime.Now:yyyyMMdd_HHmmss}_{ShortId(data.GameInfo.GameId)}.json");

            await File.WriteAllTextAsync(filePath, ToJsonWithoutCredentials(data, IndentedJsonOptions), Encoding.UTF8);
            TownOfUsStatsPlugin.Logger.LogInfo($"Local backup saved: {filePath}");
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Failed to save local backup: {ex}");
        }
    }

    // Queued payloads are stored without credentials, the current ones are added when sending.
    private static async Task QueuePendingAsync(GameStatsData data)
    {
        try
        {
            Directory.CreateDirectory(PendingFolder);
            await File.WriteAllTextAsync(
                Path.Combine(PendingFolder, $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{ShortId(data.GameInfo.GameId)}.json"),
                ToJsonWithoutCredentials(data, JsonOptions),
                Encoding.UTF8);

            foreach (var old in PendingFiles().SkipLast(MaxPendingExports))
            {
                TownOfUsStatsPlugin.Logger.LogWarning($"Pending export queue full, dropping {Path.GetFileName(old)}");
                File.Delete(old);
            }

            TownOfUsStatsPlugin.Logger.LogWarning("Export queued, will retry after the next game");
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Failed to queue export for retry: {ex}");
        }
    }

    // Never throws: a broken queue must not stop the current game from being sent.
    private static async Task SendPendingAsync(ApiConfig config)
    {
        string[] files;
        try
        {
            files = Directory.Exists(PendingFolder) ? PendingFiles() : Array.Empty<string>();
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Cannot read pending export queue: {ex.Message}");
            return;
        }

        foreach (var file in files)
        {
            try
            {
                var payload = JsonNode.Parse(await File.ReadAllTextAsync(file))!.AsObject();
                payload["token"] = config.ApiToken;
                payload["secret"] = config.Secret;

                var result = await ApiClient.SendToApiAsync(payload.ToJsonString(JsonOptions), config.ApiEndpoint!);
                if (result == SendResult.Retryable)
                {
                    return; // API still unavailable, keep the rest for later
                }

                if (result == SendResult.Rejected)
                {
                    TownOfUsStatsPlugin.Logger.LogWarning($"Queued export {Path.GetFileName(file)} rejected by API, dropping it");
                }

                File.Delete(file);
            }
            catch (Exception ex)
            {
                TownOfUsStatsPlugin.Logger.LogError($"Skipping queued export {Path.GetFileName(file)}: {ex.Message}");
            }
        }
    }

    private static string ToJsonWithoutCredentials(GameStatsData data, JsonSerializerOptions options)
    {
        var node = JsonSerializer.SerializeToNode(data, options)!.AsObject();
        node.Remove("token");
        node.Remove("secret");
        return node.ToJsonString(options);
    }

    // File names start with a sortable UTC timestamp: oldest first.
    private static string[] PendingFiles() =>
        Directory.GetFiles(PendingFolder, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();

    private static string ShortId(string gameId) => gameId.Length > 8 ? gameId[..8] : gameId;
}
