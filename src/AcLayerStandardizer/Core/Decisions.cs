using System.Security.Cryptography;
using System.Text;

namespace AcLayerStandardizer.Core;

/// <summary>Whether AutoCAD is free to run a change. No AutoCAD types, so it can be tested.</summary>
public static class CommandState
{
    // AutoCAD may list this while it runs our own request. It is not the user's work.
    private const string OwnContext = "EXECUTEFUNCTION";

    // CMDACTIVE bits for a script, dialog, DDE, or LISP. Those have no command name.
    private const int NamelessWork = 4 | 8 | 16 | 32;

    /// <summary>Why a change must wait, or null. The message says what AutoCAD reported.</summary>
    public static string? BusyReason(string? commandNames, int commandActive)
    {
        var other = (commandNames ?? "").Split('\'')
            .Any(name => name.Length > 0 && !name.Equals(OwnContext, StringComparison.OrdinalIgnoreCase));
        if (!other && (commandActive & NamelessWork) == 0) return null;
        return "AutoCAD is busy. Finish or cancel what it is doing and try again. No changes were made. "
            + $"(AutoCAD reports CMDNAMES='{commandNames}', CMDACTIVE={commandActive}.)";
    }
}

/// <summary>Name lookup that never returns an erased record.</summary>
public static class LiveLookup
{
    public static bool TryFind<T>(
        IEnumerable<T> records, Func<T, bool> isErased, Func<T, string> nameOf, string wanted, out T found)
    {
        foreach (var record in records)
        {
            // Erased is checked first: an erased record cannot be opened for its name.
            if (isErased(record) || !string.Equals(nameOf(record), wanted, StringComparison.OrdinalIgnoreCase))
                continue;
            found = record;
            return true;
        }
        found = default!;
        return false;
    }
}

public static class Changes
{
    /// <summary>Applies a change to each item and returns the ones that refused it.</summary>
    public static List<T> TryEach<T>(IEnumerable<T> items, Action<T> change)
    {
        var refused = new List<T>();
        foreach (var item in items)
        {
            try { change(item); }
            catch (Exception) { refused.Add(item); }
        }
        return refused;
    }
}

/// <summary>A merge takes objects to the target's visibility; say so when that differs.</summary>
public static class Visibility
{
    public static string? MergeWarning(
        IEnumerable<(string Source, bool SourceHidden, string Target, bool TargetHidden)> merges)
    {
        var lines = merges
            .Where(merge => merge.SourceHidden != merge.TargetHidden)
            .Select(merge => merge.SourceHidden
                ? $"Hidden objects on {merge.Source} will show (merged into {merge.Target})."
                : $"Objects on {merge.Source} will be hidden (merged into {merge.Target}).")
            .ToList();
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }
}

public static class PathHash
{
    /// <summary>Tells two paths apart without writing folder or client names into the drawing.</summary>
    public static string Of(string path)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
        return BitConverter.ToString(bytes, 0, 16).Replace("-", "");
    }
}

/// <summary>Where this copy of the plug-in keeps its settings, and how its window finds it.</summary>
public static class Session
{
    public static string PipeName(int processId) => $"acad_layer_standardizer_{processId}";

    /// <summary>A "test-settings" folder beside the DLL keeps a test copy away from real settings.</summary>
    public static string? TestSettingsDirectory(string? pluginDirectory)
    {
        if (string.IsNullOrEmpty(pluginDirectory)) return null;
        var directory = System.IO.Path.Combine(pluginDirectory, "test-settings");
        return System.IO.Directory.Exists(directory) ? directory : null;
    }

    public static string WindowArguments(string pipeName, string? testSettings) =>
        $" --pipe={pipeName}" + (testSettings is null ? "" : $" \"--settings={testSettings}\"");
}
