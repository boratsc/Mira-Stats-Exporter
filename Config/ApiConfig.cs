namespace TownOfUsStatsExporter.Config;

/// <summary>
/// Configuration model for API settings.
/// </summary>
public class ApiConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether API export is enabled.
    /// </summary>
    public bool EnableApiExport { get; set; }

    /// <summary>
    /// Gets or sets the API authentication token.
    /// </summary>
    public string? ApiToken { get; set; }

    /// <summary>
    /// Gets or sets the API endpoint URL.
    /// </summary>
    public string? ApiEndpoint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether local backups should be saved.
    /// </summary>
    public bool SaveLocalBackup { get; set; }

    /// <summary>
    /// Gets or sets the secret for authentication (required by Clair API).
    /// </summary>
    public string? Secret { get; set; }

    /// <summary>
    /// Checks if the configuration is complete for API export.
    /// </summary>
    /// <returns>True if configuration is valid.</returns>
    public bool IsValid()
    {
        return EnableApiExport
               && !string.IsNullOrWhiteSpace(ApiToken)
               && !string.IsNullOrWhiteSpace(ApiEndpoint)
               && !string.IsNullOrWhiteSpace(Secret);
    }
}
