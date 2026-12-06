using TownOfUsStatsExporter.Export;
using Xunit;

public class RichTextTests
{
    // Format produced by TOU Mira 1.7.x EndGamePatches.BuildEndGameData
    private const string RoleString =
        "<color=#FFFF00FF><sprite name=\"Amnesiac.Masked\">Amnesiac</color> > " +
        "<color=#FFCC00FF><sprite name=\"Sheriff.Masked\">Sheriff</color> " +
        "(<color=#FF0000FF>Button Barry</color>, <color=#00FF00FF>Flash</color>) (2/4)" +
        " | <color=#00FF00FF>Kills: 1</color> | <color=#FFFF00FF>Alive</color>";

    [Fact]
    public void Strip_RemovesColorSpriteAndStyleTags() =>
        Assert.Equal("Sheriff", RichText.Strip("<color=#FFCC00FF><sprite name=\"Sheriff.Masked\"><b>Sheriff</b></color>"));

    [Fact]
    public void Strip_HandlesNull() => Assert.Equal(string.Empty, RichText.Strip(null));

    [Fact]
    public void ParseRoles_ReturnsCleanRoleHistory() =>
        Assert.Equal(new[] { "Amnesiac", "Sheriff" }, RichText.ParseRoles(RoleString));

    [Fact]
    public void ParseModifiers_ReturnsOnlyModifiers() =>
        Assert.Equal(new[] { "Button Barry", "Flash" }, RichText.ParseModifiers(RoleString));

    [Fact]
    public void ParseModifiers_NoModifiersAndTaskCounter_ReturnsEmpty() =>
        Assert.Empty(RichText.ParseModifiers("<color=#00FFFFFF>Engineer</color> (3/5) | <color=#FFFF00FF>Alive</color>"));

    [Fact]
    public void ParseRoles_Spectator() =>
        Assert.Equal(new[] { "Spectator" }, RichText.ParseRoles("<sprite name=\"Spectator.Masked\">Spectator"));
}
