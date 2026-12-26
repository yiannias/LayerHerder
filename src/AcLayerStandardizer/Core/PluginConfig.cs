using System.IO;
using System.Text.Json;

namespace AcLayerStandardizer.Core;

public class PluginConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public string TemplateDwgPath { get; set; } = string.Empty;
    public string MemoryFilePath { get; set; } = string.Empty;
    public double HeuristicThreshold { get; set; } = 0.6;
    public bool InstallRibbon { get; set; } = true;
    // The menu item is always installed. Releases that offered a choice may have left
    // false in config.json: it reads, and is saved back, as true.
    public bool InstallMenu { get => true; set { } }

    // Only a test build (-p:TestSettingsBuild=true) has this switch, and then only with a
    // "test-settings" folder beside its DLL.
#if TEST_SETTINGS
    internal static string? TestSettings { get; } =
        Session.TestSettingsDirectory(Path.GetDirectoryName(typeof(PluginConfig).Assembly.Location));
#else
    internal static string? TestSettings => null;
#endif

    public static string ConfigDirectory =>
        Path.Combine(
            TestSettings ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AcLayerStandardizer");

    public static string ConfigPath =>
        Path.Combine(ConfigDirectory, "config.json");

    // A blank setting means the default file in the config folder; a relative one is
    // relative to the config folder too (the Rust window applies the same rule).
    public string GetEffectiveMemoryPath()
    {
        if (string.IsNullOrWhiteSpace(MemoryFilePath))
            return Path.Combine(ConfigDirectory, "standards_memory.json");
        return Path.IsPathRooted(MemoryFilePath)
            ? MemoryFilePath
            : Path.Combine(ConfigDirectory, MemoryFilePath);
    }

    public static PluginConfig Load()
    {
        if (!File.Exists(ConfigPath))
        {
            return new PluginConfig();
        }

        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<PluginConfig>(json) ?? new PluginConfig();
        }
        catch
        {
            return new PluginConfig();
        }
    }

    // Fills in the default memory path and writes it, but never over a file that
    // cannot be read: that would replace the user's paths with defaults.
    public static PluginConfig LoadAndCompleteAtStartup()
    {
        var config = new PluginConfig();
        var damaged = false;
        if (File.Exists(ConfigPath))
        {
            try
            {
                config = JsonSerializer.Deserialize<PluginConfig>(File.ReadAllText(ConfigPath)) ?? config;
            }
            catch
            {
                damaged = true;
            }
        }

        if (string.IsNullOrWhiteSpace(config.MemoryFilePath))
        {
            config.MemoryFilePath = Path.Combine(ConfigDirectory, "standards_memory.json");
            if (!damaged) config.Save();
        }

        return config;
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDirectory);
        var json = JsonSerializer.Serialize(this, JsonOptions);
        File.WriteAllText(ConfigPath, json);
    }
}
