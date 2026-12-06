using System;
using System.Collections.Generic;
using System.Linq;
using TownOfUsStatsExporter.Models;

namespace TownOfUsStatsExporter.Export;

/// <summary>
/// Transforms reflected TOU Mira data into export format. Touches game objects: main thread only.
/// </summary>
public static class DataTransformer
{
    // Values of MapId (TOU ExpandedMapNames).
    private static readonly Dictionary<byte, string> MapNames = new()
    {
        { 0, "The Skeld" },
        { 1, "MIRA HQ" },
        { 2, "Polus" },
        { 3, "dlekS ehT" },
        { 4, "Airship" },
        { 5, "The Fungle" },
        { 6, "Submerged" },
        { 7, "LevelImpostor" },
    };

    // Clair API limit for the platform field.
    private const int MaxPlatformLength = 20;

    /// <summary>
    /// Transforms TOU Mira data to export format.
    /// </summary>
    /// <param name="playerRecords">Player records from TOU Mira.</param>
    /// <param name="playerHistory">Per-player data from GameHistory.PlayerStats.</param>
    /// <param name="killedPlayers">Killed players list from TOU Mira.</param>
    /// <param name="winningFaction">Winning faction name.</param>
    /// <param name="apiToken">API authentication token.</param>
    /// <param name="secret">Secret for authentication.</param>
    /// <param name="matchStartUtc">Time the match started, if known.</param>
    /// <returns>Game statistics data ready for export.</returns>
    public static GameStatsData TransformToExportFormat(
        List<PlayerRecordData> playerRecords,
        Dictionary<byte, PlayerHistoryData> playerHistory,
        List<KilledPlayerData> killedPlayers,
        string winningFaction,
        string apiToken,
        string? secret,
        DateTime? matchStartUtc)
    {
        var gameData = new GameStatsData
        {
            Token = apiToken,
            Secret = secret,
            GameInfo = BuildGameInfo(matchStartUtc),
            GameResult = new GameResultData
            {
                WinningTeam = DetermineWinningTeam(winningFaction, playerRecords),
            },
        };

        foreach (var record in playerRecords)
        {
            var history = playerHistory.GetValueOrDefault(record.PlayerId);
            if (history?.IsSpectator == true)
            {
                continue;
            }

            try
            {
                gameData.Players.Add(TransformPlayerData(record, history, killedPlayers));
            }
            catch (Exception ex)
            {
                TownOfUsStatsPlugin.Logger.LogError($"Error transforming player {record.PlayerName}: {ex}");
            }
        }

        return gameData;
    }

    private static GameInfoData BuildGameInfo(DateTime? matchStartUtc)
    {
        var now = DateTime.UtcNow;
        var options = GameOptionsManager.Instance?.CurrentGameOptions;
        return new GameInfoData
        {
            GameId = Guid.NewGuid().ToString(),
            Timestamp = now,
            LobbyCode = InnerNet.GameCode.IntToGameName(AmongUsClient.Instance.GameId),
            GameMode = options?.GameMode.ToString() ?? "Unknown",
            Duration = matchStartUtc.HasValue ? (float)Math.Max(0, (now - matchStartUtc.Value).TotalSeconds) : 0,
            Map = GetMapName(options?.MapId ?? 0),
        };
    }

    private static PlayerExportData TransformPlayerData(
        PlayerRecordData record,
        PlayerHistoryData? history,
        List<KilledPlayerData> killedPlayers)
    {
        // GameData keeps players that disconnected, PlayerControl does not.
        var info = GameData.Instance ? GameData.Instance.GetPlayerById(record.PlayerId) : null;

        List<string> roles;
        List<string> roleIds;
        if (history != null && history.RoleNames.Count > 0)
        {
            roles = history.RoleNames;
            roleIds = history.RoleIds;
        }
        else
        {
            TownOfUsStatsPlugin.Logger.LogDebug($"No GameHistory roles for player {record.PlayerId}, parsing RoleString");
            roles = RichText.ParseRoles(record.RoleString);
            roleIds = new List<string>();
        }

        List<string> modifiers;
        List<string> modifierIds;
        if (history != null)
        {
            modifiers = history.ModifierNames;
            modifierIds = history.ModifierIds;
        }
        else
        {
            modifiers = RichText.ParseModifiers(record.RoleString);
            modifierIds = new List<string>();
        }

        var (totalTasks, completedTasks) = GetTaskCounts(info);

        return new PlayerExportData
        {
            PlayerId = record.PlayerId,
            PlayerName = RichText.Strip(record.PlayerName),
            PlayerTag = string.IsNullOrEmpty(info?.FriendCode) ? null : info!.FriendCode,
            Platform = GetPlayerPlatform(info),
            Role = roles.LastOrDefault() ?? "Unknown",
            Roles = roles,
            RoleIds = roleIds,
            Modifiers = modifiers,
            ModifierIds = modifierIds,
            IsWinner = record.Winner,
            Stats = new PlayerStatsNumbers
            {
                TotalTasks = totalTasks,
                TasksCompleted = completedTasks,
                Kills = killedPlayers.Count(k => k.KillerId == record.PlayerId && k.VictimId != record.PlayerId),
                // The API rejects the whole game on a negative counter (min 0), so clamp defensively.
                CorrectKills = Math.Max(0, history?.CorrectKills ?? 0),
                IncorrectKills = Math.Max(0, history?.IncorrectKills ?? 0),
                CorrectAssassinKills = Math.Max(0, history?.CorrectAssassinKills ?? 0),
                IncorrectAssassinKills = Math.Max(0, history?.IncorrectAssassinKills ?? 0),
            },
        };
    }

    // Impostors and most neutrals get fake tasks, count only roles whose tasks count toward progress.
    private static (int Total, int Completed) GetTaskCounts(NetworkedPlayerInfo? info)
    {
        if (info?.Tasks == null || info.Role == null || !info.Role.TasksCountTowardProgress)
        {
            return (0, 0);
        }

        var tasks = info.Tasks.ToArray();
        return (tasks.Length, tasks.Count(t => t.Complete));
    }

    private static string DetermineWinningTeam(string winningFaction, List<PlayerRecordData> playerRecords)
    {
        if (!string.IsNullOrEmpty(winningFaction))
        {
            return winningFaction;
        }

        return playerRecords.FirstOrDefault(r => r.Winner)?.TeamString switch
        {
            "Crewmate" => "Crewmates",
            "Impostor" => "Impostors",
            "Neutral" => "Neutrals",
            "Custom" => "Custom",
            _ => "Unknown",
        };
    }

    private static string GetMapName(byte mapId) =>
        MapNames.TryGetValue(mapId, out var name) ? name : $"Unknown Map ({mapId})";

    private static string GetPlayerPlatform(NetworkedPlayerInfo? info)
    {
        if (info == null || !AmongUsClient.Instance)
        {
            return "Unknown";
        }

        foreach (var client in AmongUsClient.Instance.allClients)
        {
            if (client != null && client.Id == info.ClientId && client.PlatformData != null)
            {
                var platform = client.PlatformData.Platform.ToString();
                return platform.Length > MaxPlatformLength ? platform[..MaxPlatformLength] : platform;
            }
        }

        return "Unknown";
    }
}
