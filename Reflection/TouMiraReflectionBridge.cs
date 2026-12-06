using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using TownOfUsStatsExporter.Export;
using TownOfUsStatsExporter.Models;

namespace TownOfUsStatsExporter.Reflection;

/// <summary>
/// Bridge for reading TOU Mira data through reflection (no compile-time dependency on TOU or MiraAPI).
/// All Get* methods touch game objects and must be called on the main thread.
/// </summary>
public class TouMiraReflectionBridge
{
    /// <summary>
    /// BepInEx GUID of Town of Us Mira.
    /// </summary>
    public const string TouMiraGuid = "auavengers.tou.mira";

    private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

    private PropertyInfo? playerRecordsProperty;
    private FieldInfo? playerStatsField;
    private FieldInfo? killedPlayersField;
    private FieldInfo? winningFactionField;
    private MethodInfo? getRoleNameMethod;

    /// <summary>
    /// Gets the TOU Mira version reported by BepInEx.
    /// </summary>
    public string TouMiraVersion { get; private set; } = "Unknown";

    /// <summary>
    /// Finds TOU Mira through the BepInEx chainloader and caches reflection metadata.
    /// </summary>
    /// <returns>True if all required members were found.</returns>
    public bool Initialize()
    {
        try
        {
            if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(TouMiraGuid, out var touPlugin) || touPlugin.Instance == null)
            {
                TownOfUsStatsPlugin.Logger.LogError($"Plugin {TouMiraGuid} not loaded");
                return false;
            }

            TouMiraVersion = touPlugin.Metadata.Version.ToString();
            var touAssembly = touPlugin.Instance.GetType().Assembly;

            var endGameDataType = touAssembly.GetType("TownOfUs.Patches.EndGamePatches+EndGameData");
            var gameHistoryType = touAssembly.GetType("TownOfUs.Modules.GameHistory");

            playerRecordsProperty = endGameDataType?.GetProperty("PlayerRecords", PublicStatic);
            playerStatsField = gameHistoryType?.GetField("PlayerStats", PublicStatic);
            killedPlayersField = gameHistoryType?.GetField("KilledPlayers", PublicStatic);
            winningFactionField = gameHistoryType?.GetField("WinningFaction", PublicStatic);

            // GetRoleName is an extension method in MiraAPI (MiraAPI.Utilities.Helpers), not an instance method.
            getRoleNameMethod = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MiraAPI.Utilities.Helpers"))
                .FirstOrDefault(t => t != null)
                ?.GetMethod("GetRoleName", PublicStatic, null, new[] { typeof(RoleBehaviour) }, null);

            if (playerRecordsProperty == null || playerStatsField == null)
            {
                TownOfUsStatsPlugin.Logger.LogError(
                    $"Required TOU Mira members not found (EndGameData.PlayerRecords: {playerRecordsProperty != null}, GameHistory.PlayerStats: {playerStatsField != null})");
                return false;
            }

            if (killedPlayersField == null || winningFactionField == null || getRoleNameMethod == null)
            {
                TownOfUsStatsPlugin.Logger.LogWarning(
                    $"Optional members missing (KilledPlayers: {killedPlayersField != null}, WinningFaction: {winningFactionField != null}, Helpers.GetRoleName: {getRoleNameMethod != null}) - some data will be incomplete");
            }

            return true;
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Failed to initialize reflection bridge: {ex}");
            return false;
        }
    }

    /// <summary>
    /// Gets player records from EndGameData (filled by TOU in its OnGameEnd postfix).
    /// </summary>
    /// <returns>List of player records.</returns>
    public List<PlayerRecordData> GetPlayerRecords()
    {
        var result = new List<PlayerRecordData>();
        if (playerRecordsProperty!.GetValue(null) is not IEnumerable records)
        {
            return result;
        }

        foreach (var record in records)
        {
            if (record == null)
            {
                continue;
            }

            result.Add(new PlayerRecordData
            {
                PlayerName = GetPropertyValue<string>(record, "PlayerName") ?? "Unknown",
                RoleString = GetPropertyValue<string>(record, "RoleString") ?? string.Empty,
                Winner = GetPropertyValue<bool>(record, "Winner"),
                PlayerId = GetPropertyValue<byte>(record, "PlayerId"),
                TeamString = GetPropertyValue<object>(record, "Team")?.ToString() ?? "Unknown",
            });
        }

        return result;
    }

    /// <summary>
    /// Gets per-player roles, modifiers and counters from GameHistory.PlayerStats.
    /// </summary>
    /// <returns>Dictionary keyed by player ID.</returns>
    public Dictionary<byte, PlayerHistoryData> GetPlayerHistory()
    {
        var result = new Dictionary<byte, PlayerHistoryData>();
        if (playerStatsField!.GetValue(null) is not IDictionary statsDict)
        {
            return result;
        }

        foreach (DictionaryEntry entry in statsDict)
        {
            var stats = entry.Value;
            if (entry.Key is not byte playerId || stats == null)
            {
                continue;
            }

            var history = new PlayerHistoryData
            {
                IsSpectator = GetPropertyValue<bool>(stats, "IsSpectator"),
                CorrectKills = GetPropertyValue<int>(stats, "CorrectKills"),
                IncorrectKills = GetPropertyValue<int>(stats, "IncorrectKills"),
                CorrectAssassinKills = GetPropertyValue<int>(stats, "CorrectAssassinKills"),
                IncorrectAssassinKills = GetPropertyValue<int>(stats, "IncorrectAssassinKills"),
            };

            // TrackedRoles already skips basic ghost roles (TOU GameHistory.RegisterRole).
            foreach (var role in Enumerate(GetPropertyValue<object>(stats, "TrackedRoles")).OfType<RoleBehaviour>())
            {
                var name = GetRoleName(role);
                if (name.Length > 0)
                {
                    history.RoleNames.Add(name);
                    history.RoleIds.Add(GetRoleId(role));
                }
            }

            // LastKnownModifiers only contains modifiers shown in the TOU summary.
            foreach (var modifier in Enumerate(GetPropertyValue<object>(stats, "LastKnownModifiers")))
            {
                var name = RichText.Strip(GetPropertyValue<string>(modifier, "ModifierName"));
                if (name.Length > 0)
                {
                    history.ModifierNames.Add(name);
                    history.ModifierIds.Add(modifier.GetType().Name);
                }
            }

            result[playerId] = history;
        }

        return result;
    }

    /// <summary>
    /// Gets the killed players list.
    /// </summary>
    /// <returns>List of kills.</returns>
    public List<KilledPlayerData> GetKilledPlayers() =>
        Enumerate(killedPlayersField?.GetValue(null))
            .Select(k => new KilledPlayerData
            {
                KillerId = GetPropertyValue<byte>(k, "KillerId"),
                VictimId = GetPropertyValue<byte>(k, "VictimId"),
            })
            .ToList();

    /// <summary>
    /// Gets the winning faction string set by TOU.
    /// </summary>
    /// <returns>The winning faction name or empty string.</returns>
    public string GetWinningFaction() => RichText.Strip(winningFactionField?.GetValue(null) as string);

    private static IEnumerable<object> Enumerate(object? collection) =>
        collection is IEnumerable enumerable ? enumerable.Cast<object>().Where(x => x != null) : Enumerable.Empty<object>();

    // Mira roles are injected managed classes, so the class name is a stable, language-independent ID.
    // Vanilla roles come back as interop wrappers, for them the RoleTypes value is used.
    private static string GetRoleId(RoleBehaviour role)
    {
        var type = role.GetType();
        return type.Assembly == typeof(RoleBehaviour).Assembly ? role.Role.ToString() : type.Name;
    }

    private string GetRoleName(RoleBehaviour role)
    {
        try
        {
            if (getRoleNameMethod?.Invoke(null, new object[] { role }) is string name && RichText.Strip(name).Length > 0)
            {
                return RichText.Strip(name);
            }
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogDebug($"GetRoleName failed: {ex.Message}");
        }

        return role.Role.ToString();
    }

    private static T? GetPropertyValue<T>(object obj, string propertyName)
    {
        try
        {
            return obj.GetType().GetProperty(propertyName)?.GetValue(obj) is T value ? value : default;
        }
        catch
        {
            return default;
        }
    }
}
