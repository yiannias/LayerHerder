using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using AcLayerStandardizer.Core;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Commands;

public static class UndoCommand
{
    private const string Warning =
        "\nLayer colors and settings go back to what they were before the Apply, even if changed since."
        + "\nFor layers that were merged away, these cannot be put back: per-viewport freeze and"
        + "\noverrides, layer states and filters, material, and annotative or other extra data."
        + "\nThe current layer is not changed back.";

    [CommandMethod("ACLAYERSTD", "UndoStandardization", CommandFlags.Modal)]
    public static void UndoStandardization()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        var ed = doc.Editor;
        var db = doc.Database;

        try
        {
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
            ed.WriteMessage(Warning);

            var kwOpts = new PromptKeywordOptions("\nRevert these changes?", "Yes No");
            kwOpts.Keywords.Default = "No";
            var pr = ed.GetKeywords(kwOpts);
            if (pr.Status != PromptStatus.OK || pr.StringResult != "Yes")
            {
                ed.WriteMessage("\nCancelled.");
                return;
            }

            // One transaction: either the whole rollback happens or none of it.
            RollbackReport report;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                report = RollbackSteps.Run(new DrawingRollback(db, tr), snapshot);
                tr.Commit();
            }

            if (report.Missing > 0)
                ed.WriteMessage($"\n  {report.Missing} objects no longer exist and were skipped.");
            if (report.ChangedSince > 0)
                ed.WriteMessage($"\n  {report.ChangedSince} objects were moved to another layer since, and were left there.");
            if (report.Refused > 0)
                ed.WriteMessage($"\n  {report.Refused} objects refused the change.");
            foreach (var what in report.Failed)
                ed.WriteMessage($"\n  Could not restore {what}.");
            ed.WriteMessage("\nLayer Herder: rollback complete. One U reverses it.");
        }
        catch (System.Exception ex)
        {
            ed.WriteMessage($"\nRollback did not run. No changes were made. {ex.Message}");
        }
    }
}
