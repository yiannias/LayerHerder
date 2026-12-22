using AcLayerStandardizer.Core;

namespace AcLayerStandardizer.Data;

/// <summary>What a rollback needs from a drawing.</summary>
public interface IRollbackDrawing
{
    /// <summary>The layer an object is on now, or false when it no longer exists.</summary>
    bool TryGetLayer(long handle, out string layer);
    bool IsLocked(string layer);
    bool LayerExists(string name);
    void RenameLayer(string from, string to);
    bool LayerTableIsWritable { get; }
    /// <summary>Fails, as AutoCAD does, when the table is already open for writing.</summary>
    void OpenLayerTableForWrite();
    void CreateLayer(string name);
    void RestoreObject(EntityState state);
    IEnumerable<string> RestoreLayer(LayerState state);
    void RemoveStamp();
}

public sealed record RollbackReport(int Missing, int ChangedSince, int Refused, List<string> Failed);

/// <summary>The order of a rollback.</summary>
public static class RollbackSteps
{
    public static RollbackReport Run(IRollbackDrawing drawing, RollbackSnapshot snapshot)
    {
        var missing = 0;
        var changedSince = 0;
        var locked = new List<string>();
        var restore = new List<EntityState>();

        // Everything is checked before anything changes.
        foreach (var state in snapshot.Entities)
        {
            if (!drawing.TryGetLayer(state.Handle, out var layer))
                missing++;
            else if (!string.Equals(layer, state.NewLayer, StringComparison.OrdinalIgnoreCase))
                changedSince++; // moved since the Apply: that later work is left alone
            else
            {
                if (drawing.IsLocked(layer)) locked.Add(layer);
                restore.Add(state);
            }
        }
        if (locked.Count > 0)
            throw new InvalidOperationException(LayerSafety.LockedMessage(locked));

        var failed = new List<string>();
        for (var i = snapshot.Renames.Count - 1; i >= 0; i--)
        {
            var rename = snapshot.Renames[i];
            if (drawing.LayerExists(rename.To) && !drawing.LayerExists(rename.From))
                drawing.RenameLayer(rename.To, rename.From);
            else
                failed.Add($"the name {rename.From} (layer {rename.To} is missing, or {rename.From} exists again)");
        }

        foreach (var state in snapshot.Layers)
        {
            if (drawing.LayerExists(state.Name)) continue;
            Writable.Ensure(drawing.LayerTableIsWritable, drawing.OpenLayerTableForWrite);
            drawing.CreateLayer(state.Name);
        }

        // Vertices last: moving a polyline can carry its vertices with it.
        var refused = Changes.TryEach(restore.OrderBy(state => state.IsVertex), drawing.RestoreObject).Count;

        // Layer settings after the objects, so that a layer is locked again only then.
        foreach (var state in snapshot.Layers)
            failed.AddRange(drawing.RestoreLayer(state));

        drawing.RemoveStamp();
        return new RollbackReport(missing, changedSince, refused, failed);
    }
}
