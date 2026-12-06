using System;
using System.Threading.Tasks;
using HarmonyLib;
using InnerNet;

namespace TownOfUsStatsExporter.Patches;

/// <summary>
/// Patch on AmongUsClient.OnGameEnd to trigger stats export.
/// Low priority: runs after TOU Mira's own postfix that calls BuildEndGameData().
/// </summary>
[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
public static class EndGameExportPatch
{
    /// <summary>
    /// Collects data synchronously on the main thread (game objects are not thread-safe and
    /// TOU clears EndGameData in EndGameManager.Start), then writes and sends in the background.
    /// </summary>
    /// <param name="__instance">The AmongUsClient instance.</param>
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Low)]
    public static void Postfix(AmongUsClient __instance)
    {
        try
        {
            if (__instance.NetworkMode != NetworkModes.OnlineGame)
            {
                TownOfUsStatsPlugin.Logger.LogInfo($"{__instance.NetworkMode} game - skipping export");
                return;
            }

            if (GameOptionsManager.Instance?.CurrentGameOptions?.GameMode == AmongUs.GameOptions.GameModes.HideNSeek)
            {
                TownOfUsStatsPlugin.Logger.LogInfo("Hide & Seek mode - skipping export");
                return;
            }

            var collected = Export.StatsExporter.CollectGameStats();
            if (collected is not { } result)
            {
                return;
            }

            // Fire-and-forget: file and network I/O must not block the end game screen.
            _ = Task.Run(() => Export.StatsExporter.WriteAndSendAsync(result.Data, result.Config));
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Error in EndGameExportPatch: {ex}");
        }
        finally
        {
            Export.StatsExporter.MatchStartUtc = null;
        }
    }
}

/// <summary>
/// Remembers when the match started, for the duration field.
/// </summary>
[HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.CoBegin))]
public static class GameStartPatch
{
    /// <summary>
    /// Runs when the intro cutscene starts (all clients).
    /// </summary>
    [HarmonyPrefix]
    public static void Prefix() => Export.StatsExporter.MatchStartUtc = DateTime.UtcNow;
}
