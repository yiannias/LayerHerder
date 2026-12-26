namespace AcLayerStandardizer.Core;

/// <summary>Decisions that protect a drawing's data. No AutoCAD types, so they can be tested.</summary>
public static class LayerSafety
{
    /// <summary>
    /// Puts a question about a list to AutoCAD only when the list has something on it:
    /// new ObjectIdCollection(ids) throws IndexOutOfRangeException on an empty array.
    /// </summary>
    public static HashSet<T> AskAbout<T>(IEnumerable<T> items, Func<T[], HashSet<T>> ask)
    {
        var list = items.ToArray();
        return list.Length == 0 ? new HashSet<T>() : ask(list);
    }

    /// <summary>
    /// A layer counts as empty only if our own count found nothing on it AND AutoCAD
    /// says nothing references it. Our count alone is never enough to erase.
    /// </summary>
    public static IReadOnlyList<string> TrulyEmpty(
        IEnumerable<string> countedEmpty, IEnumerable<string> unreferenced)
    {
        var free = new HashSet<string>(unreferenced, StringComparer.OrdinalIgnoreCase);
        return countedEmpty.Where(free.Contains).ToList();
    }

    /// <summary>
    /// The source layers whose objects an Apply will edit: merged ones (the target
    /// exists, or an earlier mapping creates it), and every mapped one with
    /// "make ByLayer". A plain rename edits no object.
    /// </summary>
    public static IReadOnlyList<string> LayersWhoseObjectsChange(
        IEnumerable<(string Source, string Target)> mappings,
        IEnumerable<string> existingLayers,
        bool makeByLayer)
    {
        var names = new HashSet<string>(existingLayers, StringComparer.OrdinalIgnoreCase);
        var edited = new List<string>();
        foreach (var (source, target) in mappings)
        {
            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) continue;
            if (!names.Contains(source)) continue;
            var merge = names.Contains(target);
            if (merge || makeByLayer) edited.Add(source);
            names.Remove(source);
            names.Add(target);
        }
        return edited;
    }

    public static string LockedMessage(IEnumerable<string> layers) =>
        "These layers are locked and hold objects that would be changed: "
        + string.Join(", ", layers.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        + ". Unlock them in AutoCAD and try again. No changes were made.";
}
