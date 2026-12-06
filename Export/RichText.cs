using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TownOfUsStatsExporter.Export;

/// <summary>
/// Pure text helpers for TMP rich text coming from TOU Mira (no game dependencies, unit tested).
/// </summary>
public static class RichText
{
    // Any TMP tag: <color=#..>, </color>, <sprite name="..">, <b>, <size=..> etc.
    private static readonly Regex TagRegex = new(@"<[^<>]*>", RegexOptions.Compiled);
    private static readonly Regex TrailingTasksRegex = new(@"\s*\(\d+/\d+\)\s*$", RegexOptions.Compiled);
    private static readonly Regex ParenRegex = new(@"\(([^)]+)\)", RegexOptions.Compiled);

    /// <summary>
    /// Removes all rich text tags and trims the result.
    /// </summary>
    /// <param name="text">Text with rich text tags.</param>
    /// <returns>Plain text.</returns>
    public static string Strip(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : TagRegex.Replace(text, string.Empty).Trim();

    /// <summary>
    /// Parses role names from a TOU RoleString. Fallback only, used when GameHistory is unavailable.
    /// Format: "Role1 > Role2 (Mod1, Mod2) (1/4) | Kills: 1 | Alive".
    /// </summary>
    /// <param name="roleString">The TOU RoleString.</param>
    /// <returns>Role names in order.</returns>
    public static List<string> ParseRoles(string? roleString)
    {
        var roles = new List<string>();
        foreach (var part in RoleSection(roleString).Split(" > ", StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part;
            var parenIndex = name.IndexOf('(');
            if (parenIndex > 0)
            {
                name = name[..parenIndex];
            }

            name = name.Trim();
            if (name.Length > 0)
            {
                roles.Add(name);
            }
        }

        return roles;
    }

    /// <summary>
    /// Parses modifier names from a TOU RoleString. Fallback only, used when GameHistory is unavailable.
    /// Modifiers are the parenthesised, comma-separated list after the last role.
    /// </summary>
    /// <param name="roleString">The TOU RoleString.</param>
    /// <returns>Modifier names.</returns>
    public static List<string> ParseModifiers(string? roleString)
    {
        var modifiers = new List<string>();
        var section = RoleSection(roleString);
        var lastRole = section[(section.LastIndexOf(" > ", StringComparison.Ordinal) + 1)..];

        // shortcut: takes only the first parenthesised group, a role tally like "(2/3)" is already cut off
        var match = ParenRegex.Match(lastRole);
        if (!match.Success)
        {
            return modifiers;
        }

        foreach (var name in match.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = name.Trim();
            if (trimmed.Length > 0)
            {
                modifiers.Add(trimmed);
            }
        }

        return modifiers;
    }

    // Plain-text part before the first " |" with the trailing task counter removed.
    private static string RoleSection(string? roleString)
    {
        var clean = Strip(roleString);
        var pipeIndex = clean.IndexOf(" |", StringComparison.Ordinal);
        if (pipeIndex >= 0)
        {
            clean = clean[..pipeIndex];
        }

        return TrailingTasksRegex.Replace(clean, string.Empty).Trim();
    }
}
