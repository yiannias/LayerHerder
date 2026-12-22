using Autodesk.AutoCAD.DatabaseServices;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Core;

/// <summary>The drawing side of a rollback, inside one transaction.</summary>
internal sealed class DrawingRollback(Database db, Transaction tr) : IRollbackDrawing
{
    private LayerTable Table => (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

    private Entity? Find(long handle) =>
        db.TryGetObjectId(new Handle(handle), out var id) && !id.IsErased
            ? tr.GetObject(id, OpenMode.ForRead) as Entity
            : null;

    private LayerTableRecord Layer(ObjectId id, OpenMode mode) => (LayerTableRecord)tr.GetObject(id, mode);

    private ObjectId Id(string name) =>
        LayerTables.TryFind(Table, tr, name, out var id)
            ? id
            : throw new InvalidOperationException($"Layer {name} was not found.");

    public bool TryGetLayer(long handle, out string layer)
    {
        layer = Find(handle) is { } entity ? Layer(entity.LayerId, OpenMode.ForRead).Name : "";
        return layer.Length > 0;
    }

    public bool IsLocked(string layer) => Layer(Id(layer), OpenMode.ForRead).IsLocked;

    public bool LayerExists(string name) => LayerTables.TryFind(Table, tr, name, out _);

    public void RenameLayer(string from, string to) => Layer(Id(from), OpenMode.ForWrite).Name = to;

    public bool LayerTableIsWritable => Table.IsWriteEnabled;

    public void OpenLayerTableForWrite() => Table.UpgradeOpen();

    public void CreateLayer(string name)
    {
        var table = Table;
        var layer = new LayerTableRecord { Name = name };
        table.Add(layer);
        tr.AddNewlyCreatedDBObject(layer, true);
    }

    public void RestoreObject(EntityState state)
    {
        var entity = Find(state.Handle)!;
        Writable.Ensure(entity.IsWriteEnabled, entity.UpgradeOpen);
        entity.LayerId = Id(state.Layer);
        LayerStates.RestoreOverrides(entity, state);
    }

    public IEnumerable<string> RestoreLayer(LayerState state) =>
        LayerStates.Restore(db, tr, Layer(Id(state.Name), OpenMode.ForWrite), state);

    // The record file stays, so that U followed by another rollback still works.
    public void RemoveStamp() => RollbackStamps.Remove(db, tr);
}

internal static class LayerTables
{
    /// <summary>A layer by name, never an erased one.</summary>
    internal static bool TryFind(LayerTable table, Transaction tr, string name, out ObjectId found) =>
        LiveLookup.TryFind(
            table.Cast<ObjectId>(),
            id => id.IsErased,
            id => ((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name,
            name,
            out found);
}
