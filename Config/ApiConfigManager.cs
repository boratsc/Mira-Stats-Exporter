using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace TownOfUsStatsExporter.Config;

/// <summary>
/// Manager for reading API configuration (ApiSet.ini).
/// </summary>
public static class ApiConfigManager
{
    private const string ConfigFileName = "ApiSet.ini";

    /// <summary>
    /// Gets the folder used for logs and the fallback config: Documents/TownOfUs.
    /// </summary>
    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TownOfUs");

    /// <summary>
    /// Reads the API configuration from disk, creating a default file if none exists.
    /// Read on every export so edits apply without restarting the game.
    /// </summary>
    /// <returns>The configuration object.</returns>
    public static ApiConfig ReadConfig()
    {
        try
        {
            var configPath = GetConfigSearchPaths().FirstOrDefault(File.Exists);
            if (configPath != null)
            {
                var config = ParseIniFile(File.ReadAllLines(configPath));
                TownOfUsStatsPlugin.Logger.LogDebug($"Config loaded from {configPath}: EnableExport={config.EnableApiExport}");
                return config;
            }

            var defaultPath = GetConfigSearchPaths().Last();
            Directory.CreateDirectory(Path.GetDirectoryName(defaultPath)!);
            File.WriteAllText(defaultPath, DefaultConfig);
            TownOfUsStatsPlugin.Logger.LogWarning($"Config file created at: {defaultPath}");
        }
        catch (Exception ex)
        {
            TownOfUsStatsPlugin.Logger.LogError($"Error reading config: {ex.Message}");
        }

        return new ApiConfig();
    }

    private static IEnumerable<string> GetConfigSearchPaths()
    {
        // 1. Next to the plugin DLL (BepInEx/plugins)
        var pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (!string.IsNullOrEmpty(pluginDirectory))
        {
            yield return Path.Combine(pluginDirectory, ConfigFileName);
        }

        // 2. Documents/TownOfUs (default location for a new file)
        yield return Path.Combine(DataFolder, ConfigFileName);
    }

    private static ApiConfig ParseIniFile(string[] lines)
    {
        var config = new ApiConfig();

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
            {
                continue;
            }

            var parts = line.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            var value = parts[1].Trim();
            var hasValue = value.Length > 0 && value != "null";

            switch (parts[0].Trim().ToLowerInvariant())
            {
                case "enableapiexport":
                    config.EnableApiExport = bool.TryParse(value, out var enable) && enable;
                    break;
                case "apitoken" when hasValue:
                    config.ApiToken = value;
                    break;
                case "apiendpoint" when hasValue:
                    config.ApiEndpoint = value;
                    break;
                case "savelocalbackup":
                    config.SaveLocalBackup = bool.TryParse(value, out var save) && save;
                    break;
                case "secret" when hasValue:
                    config.Secret = value;
                    break;
            }
        }

        return config;
    }

    private const string DefaultConfig = @"# TownOfUs Stats Exporter Configuration
# Whether to enable API export (true/false)
EnableApiExport=false

# API Authentication Token
ApiToken=

# API Endpoint URL. ""/among-data"" is appended automatically if missing,
# e.g. https://api.example.com/api -> https://api.example.com/api/among-data
ApiEndpoint=

# Whether to save local backup copies to Documents/TownOfUs/GameLogs (true/false)
SaveLocalBackup=false

# Secret/password for API authentication (required by the API)
Secret=

# Example configuration:
# EnableApiExport=true
# ApiToken=your_secret_token_here
# ApiEndpoint=https://api.example.com/api/among-data
# SaveLocalBackup=true
# Secret=your_secret_key_here
";
}
