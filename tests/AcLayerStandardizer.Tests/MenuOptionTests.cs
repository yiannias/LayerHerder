using System.Text.Json;
using AcLayerStandardizer.Core;
using Xunit;

namespace AcLayerStandardizer.Tests;

public class MenuOptionTests
{
    // Only the JSON reader is used: Load and Save would touch this PC's real settings.
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"InstallMenu\": true}")]
    [InlineData("{\"InstallMenu\": false}")]
    public void The_menu_is_on_whatever_the_settings_file_says(string json)
    {
        var config = JsonSerializer.Deserialize<PluginConfig>(json)!;

        Assert.True(config.InstallMenu);
        Assert.Contains("\"InstallMenu\":true", JsonSerializer.Serialize(config));
    }

    [Fact]
    public void The_ribbon_button_can_still_be_turned_off()
    {
        var config = JsonSerializer.Deserialize<PluginConfig>("{\"InstallRibbon\": false}")!;

        Assert.False(config.InstallRibbon);
    }
}
