using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using AcLayerStandardizer.Core;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Commands;

public static class UndoCommand
{
    private const string CannotRestore =
        "\nFor layers that were merged away, these cannot be put back: per-viewport freeze and"
        + "\noverrides, layer states and filters, material, and annotative or other extra data."
        + "\nThe current layer is not changed back.";

    [CommandMethod("ACLAYERSTD", "UndoStandardization", CommandFlags.Modal)]
    public static void UndoStandardization()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        var ed = doc.Editor;
        var db = doc.Database;

        RollbackStamp? stamp;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            stamp = RollbackStamps.Read(db, tr);
            tr.Commit();
        }

        var snapshot = stamp is null
            ? null
            : new RollbackStore(LayerApplier.RollbackDirectory).Load(stamp.DrawingKey);
        var legacy = System.IO.File.Exists(
            System.IO.Path.Combine(PluginConfig.ConfigDirectory, "rollback_snapshot.json"));
        if (RollbackStore.Refusal(stamp, snapshot, legacy) is { } refusal)
        {
            ed.WriteMessage($"\n{refusal}");
            return;
        }

        ed.WriteMessage($"\nLast Apply in this drawing, {snapshot!.Timestamp.ToLocalTime():g}:");
        ed.WriteMessage($"\n  {snapshot.Renames.Count} renamed layers");
        ed.WriteMessage($"\n  {snapshot.Layers.Count} layers and {snapshot.Entities.Count} objects recorded");
        ed.WriteMessage(CannotRestore);

        var kwOpts = new PromptKeywordOptions("\nRevert these changes?", "Yes No");
        kwOpts.Keywords.Default = "No";
        var pr = ed.GetKeywords(kwOpts);
        if (pr.Status != PromptStatus.OK || pr.StringResult != "Yes")
        {
            ed.WriteMessage("\nCancelled.");
            return;
        }

        try
        {
            var failed = Restore(db, snapshot, out var missing);
            if (missing > 0)
                ed.WriteMessage($"\n  {missing} objects no longer exist and were skipped.");
            foreach (var what in failed)
                ed.WriteMessage($"\n  Could not restore {what}.");
            ed.WriteMessage("\nLayer Herder: rollback complete. One U reverses it.");
        }
        catch (InvalidOperationException ex)
        {
            ed.WriteMessage($"\n{ex.Message}");
        }
    }

    // One transaction: either the whole rollback happens or none of it.
    private static List<string> Restore(Database db, RollbackSnapshot snapshot, out int missing)
    {
        var failed = new List<string>();
        missing = 0;

        using var tr = db.TransactionManager.StartTransaction();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

        var objects = new List<(Entity Entity, EntityState State)>();
        var locked = new List<string>();
        foreach (var state in snapshot.Entities)
        {
            if (!db.TryGetObjectId(new Handle(state.Handle), out var id) || id.IsErased
                || tr.GetObject(id, OpenMode.ForRead) is not Entity entity)
            {
                missing++;
                continue;
            }
            var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
            if (layer.IsLocked) locked.Add(layer.Name);
            objects.Add((entity, state));
        }
        if (locked.Count > 0)
            throw new InvalidOperationException(LayerSafety.LockedMessage(locked));

        for (var i = snapshot.Renames.Count - 1; i >= 0; i--)
        {
            var (from, to) = snapshot.Renames[i];
            if (lt.Has(to) && !lt.Has(from))
                ((LayerTableRecord)tr.GetObject(lt[to], OpenMode.ForWrite)).Name = from;
            else
                failed.Add($"the name {from} (layer {to} is missing, or {from} exists again)");
        }

        lt.UpgradeOpen();
        foreach (var state in snapshot.Layers)
        {
            if (lt.Has(state.Name)) continue;
            var created = new LayerTableRecord { Name = state.Name };
            lt.Add(created);
            tr.AddNewlyCreatedDBObject(created, true);
        }

        foreach (var (entity, state) in objects)
        {
            if (!lt.Has(state.Layer)) continue;
            try
            {
                entity.UpgradeOpen();
                entity.LayerId = lt[state.Layer];
                LayerStates.RestoreOverrides(entity, state);
            }
            catch (System.Exception)
            {
                failed.Add($"object {entity.Handle}");
            }
        }

        // Layer settings last, so that a layer is locked again only after its objects are back.
        foreach (var state in snapshot.Layers)
        {
            var layer = (LayerTableRecord)tr.GetObject(lt[state.Name], OpenMode.ForWrite);
            failed.AddRange(LayerStates.Restore(db, tr, layer, state));
        }

        // The record file stays, so that U followed by another rollback still works.
        RollbackStamps.Remove(db, tr);
        tr.Commit();
        return failed;
    }
}
