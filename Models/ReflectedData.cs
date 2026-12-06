using System.Collections.Generic;

namespace TownOfUsStatsExporter.Models;

/// <summary>
/// DTO for player record data extracted via reflection from TOU Mira (EndGameData.PlayerRecords).
/// </summary>
public class PlayerRecordData
{
    /// <summary>
    /// Gets or sets the player's name.
    /// </summary>
    public string PlayerName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the role string representation (rich text, localized).
    /// </summary>
    public string RoleString { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the player won.
    /// </summary>
    public bool Winner { get; set; }

    /// <summary>
    /// Gets or sets the player ID.
    /// </summary>
    public byte PlayerId { get; set; }

    /// <summary>
    /// Gets or sets the team string representation (ModdedRoleTeams).
    /// </summary>
    public string TeamString { get; set; } = string.Empty;
}

/// <summary>
/// DTO for per-player data from TOU Mira GameHistory.PlayerStats.
/// </summary>
public class PlayerHistoryData
{
    /// <summary>
    /// Gets or sets a value indicating whether the player was a spectator.
    /// </summary>
    public bool IsSpectator { get; set; }

    /// <summary>
    /// Gets the displayed (localized) names of roles the player had, in order.
    /// </summary>
    public List<string> RoleNames { get; } = new();

    /// <summary>
    /// Gets the language-independent role identifiers, parallel to <see cref="RoleNames"/>.
    /// </summary>
    public List<string> RoleIds { get; } = new();

    /// <summary>
    /// Gets the displayed (localized) names of the player's modifiers.
    /// </summary>
    public List<string> ModifierNames { get; } = new();

    /// <summary>
    /// Gets the language-independent modifier identifiers, parallel to <see cref="ModifierNames"/>.
    /// </summary>
    public List<string> ModifierIds { get; } = new();

    /// <summary>
    /// Gets or sets the number of correct kills.
    /// </summary>
    public int CorrectKills { get; set; }

    /// <summary>
    /// Gets or sets the number of incorrect kills.
    /// </summary>
    public int IncorrectKills { get; set; }

    /// <summary>
    /// Gets or sets the number of correct assassin kills.
    /// </summary>
    public int CorrectAssassinKills { get; set; }

    /// <summary>
    /// Gets or sets the number of incorrect assassin kills.
    /// </summary>
    public int IncorrectAssassinKills { get; set; }
}

/// <summary>
/// DTO for killed player data.
/// </summary>
public class KilledPlayerData
{
    /// <summary>
    /// Gets or sets the killer's player ID.
    /// </summary>
    public byte KillerId { get; set; }

    /// <summary>
    /// Gets or sets the victim's player ID.
    /// </summary>
    public byte VictimId { get; set; }
}
