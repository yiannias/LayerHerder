using Autodesk.AutoCAD.DatabaseServices;

namespace AcLayerStandardizer.Core;

internal static class LayerReader
{
    /// <summary>
    /// Layers with nothing on them that AutoCAD also says nothing references. Our own
    /// count is never enough to call a layer empty.
    /// </summary>
    internal static HashSet<string> GetEmptyLayers(Database db)
    {
        using var tr = db.TransactionManager.StartTransaction();

        var names = new Dictionary<ObjectId, string>();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        foreach (ObjectId id in lt)
            names[id] = ((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name;

        var used = new HashSet<ObjectId>();
        foreach (var id in DrawingObjects.All(db, tr))
            if (tr.GetObject(id, OpenMode.ForRead) is Entity { IsErased: false } entity)
                used.Add(entity.LayerId);

        var counted = names.Where(kvp => !used.Contains(kvp.Key) && !LayerHelper.ShouldSkip(kvp.Value))
            .ToList();
        var free = DrawingObjects.Unreferenced(db, counted.Select(kvp => kvp.Key));
        var empty = LayerSafety.TrulyEmpty(
            counted.Select(kvp => kvp.Value),
            counted.Where(kvp => free.Contains(kvp.Key)).Select(kvp => kvp.Value));

        tr.Commit();
        return new HashSet<string>(empty, StringComparer.OrdinalIgnoreCase);
    }

    internal static List<string> GetActiveLayerNames(Database db)
    {
        var names = new List<string>();

        using var tr = db.TransactionManager.StartTransaction();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

        foreach (ObjectId id in lt)
        {
            var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            if (!Core.LayerHelper.ShouldSkip(ltr.Name))
                names.Add(ltr.Name);
        }

        tr.Commit();
        return names;
    }
}
