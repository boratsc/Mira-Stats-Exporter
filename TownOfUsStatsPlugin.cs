using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Reactor;
using TownOfUsStatsExporter.Reflection;

namespace TownOfUsStatsExporter;

/// <summary>
/// Main BepInEx plugin for TownOfUs Stats Exporter.
/// Standalone plugin that reads TOU Mira data through reflection and exports game statistics.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(TouMiraReflectionBridge.TouMiraGuid, BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(ReactorPlugin.Id, BepInDependency.DependencyFlags.HardDependency)]
public class TownOfUsStatsPlugin : BasePlugin
{
    /// <summary>
    /// Plugin GUID for BepInEx identification.
    /// </summary>
    public const string PluginGuid = "com.townofus.stats.exporter";

    /// <summary>
    /// Plugin display name.
    /// </summary>
    public const string PluginName = "TownOfUs Stats Exporter";

    /// <summary>
    /// Plugin version. Keep in sync with Version in the csproj.
    /// </summary>
    public const string PluginVersion = "1.1.0";

    /// <summary>
    /// Gets the logger instance for the plugin.
    /// </summary>
    internal static ManualLogSource Logger { get; private set; } = null!;

    /// <summary>
    /// Gets the Harmony instance for patching.
    /// </summary>
    internal static Harmony Harmony { get; private set; } = null!;

    /// <summary>
    /// Called when the plugin is loaded by BepInEx.
    /// </summary>
    public override void Load()
    {
        Logger = Log;
        Harmony = new Harmony(PluginGuid);

        Logger.LogInfo($"{PluginName} v{PluginVersion}");

        var bridge = new TouMiraReflectionBridge();
        if (!bridge.Initialize())
        {
            Logger.LogError("Failed to initialize TOU Mira reflection bridge - this TOU Mira version is not supported. Plugin disabled.");
            return;
        }

        Logger.LogInfo($"Connected to TOU Mira v{bridge.TouMiraVersion}");
        ReflectionBridgeProvider.SetBridge(bridge);

        try
        {
            Harmony.PatchAll(Assembly.GetExecutingAssembly());
            Logger.LogInfo("Stats will be exported at the end of each game.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Failed to apply Harmony patches: {ex}");
        }
    }

    /// <summary>
    /// Called when the plugin is unloaded.
    /// </summary>
    /// <returns>True if unloading was successful.</returns>
    public override bool Unload()
    {
        Harmony?.UnpatchSelf();
        return true;
    }
}

/// <summary>
/// Static provider for accessing reflection bridge from patches.
/// </summary>
internal static class ReflectionBridgeProvider
{
    private static TouMiraReflectionBridge? bridge;

    /// <summary>
    /// Sets the reflection bridge instance.
    /// </summary>
    /// <param name="b">The bridge instance.</param>
    public static void SetBridge(TouMiraReflectionBridge b) => bridge = b;

    /// <summary>
    /// Gets the reflection bridge instance.
    /// </summary>
    /// <returns>The bridge instance.</returns>
    /// <exception cref="InvalidOperationException">Thrown if bridge is not initialized.</exception>
    public static TouMiraReflectionBridge GetBridge() =>
        bridge ?? throw new InvalidOperationException("Bridge not initialized");
}
