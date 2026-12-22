using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Core;

public static class LayerApplier
{
    public sealed record ApplyMappingsResult(int Renamed, int Synced, IReadOnlyList<string> KeptLayers, int Refused);

    /// <summary>
    /// Runs inside one AutoCAD command (one undo step). Objects are moved and committed
    /// first; only then are merged layers erased, and only those AutoCAD says are unused.
    /// </summary>
    public static ApplyMappingsResult ApplyMappings(
        Document document,
        IReadOnlyDictionary<string, string> mappings,
        IReadOnlyDictionary<string, LayerProperties> standardLayers,
        PropertyMatchSettings? propSettings = null)
    {
        if (LayerHelper.FindUnapplicableMapping(mappings) is { } problem)
            throw new InvalidOperationException(problem);

        var db = document.Database;
        var settings = propSettings ?? new PropertyMatchSettings();
        var snapshot = new RollbackSnapshot();
        var merged = new List<(ObjectId Id, string Name)>();
        var renamed = 0;
        var synced = 0;
        var refusedCount = 0;

        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var objects = ObjectsByLayer(db, tr);
            ThrowIfLocked(tr, lt, objects, mappings, settings.MakeByLayer);
            ConfirmVisibility(db, tr, lt, objects, mappings);

            var stamp = RollbackStamp.Next(RollbackStamps.Read(db, tr), document.Name);
            snapshot.DrawingKey = stamp.DrawingKey;
            snapshot.ApplyId = stamp.ApplyId;

            // Every layer and object is recorded once, as it was before this Apply.
            var originalNames = new Dictionary<ObjectId, string>();
            string Record(ObjectId layerId)
            {
                if (originalNames.TryGetValue(layerId, out var name)) return name;
                var layer = (LayerTableRecord)tr.GetObject(layerId, OpenMode.ForRead);
                snapshot.Layers.Add(LayerStates.Capture(db, tr, layer));
                return originalNames[layerId] = layer.Name;
            }

            var entities = new Dictionary<ObjectId, EntityState>();
            EntityState RecordEntity(Entity entity, string layerName)
            {
                if (!entities.TryGetValue(entity.ObjectId, out var state))
                {
                    state = new EntityState
                    {
                        Handle = entity.Handle.Value, Layer = layerName, IsVertex = entity is Vertex,
                    };
                    entities[entity.ObjectId] = state;
                    snapshot.Entities.Add(state);
                }
                return state;
            }

            // Everything that will be edited is recorded before anything changes, with the
            // vertices of old-style polylines and meshes, which can change with their owner.
            var existing = lt.Cast<ObjectId>()
                .Select(id => ((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name)
                .ToList();
            foreach (var source in LayerSafety.LayersWhoseObjectsChange(
                         mappings.Select(m => (m.Key, m.Value)), existing, settings.MakeByLayer))
            {
                if (!LayerTables.TryFind(lt, tr, source, out var layerId) || !objects.TryGetValue(layerId, out var ids))
                    continue;
                var layerName = Record(layerId);
                foreach (var id in ids)
                {
                    var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    RecordEntity(entity, layerName);
                    if (entity is not (Polyline2d or Polyline3d or PolyFaceMesh or PolygonMesh)) continue;
                    foreach (var item in (System.Collections.IEnumerable)entity)
                        if (item is ObjectId vertexId && tr.GetObject(vertexId, OpenMode.ForRead) is Entity vertex)
                            RecordEntity(vertex, ((LayerTableRecord)tr.GetObject(vertex.LayerId, OpenMode.ForRead)).Name);
                }
            }

            // Moves (and, if asked, resets to ByLayer) everything on one layer.
            void Edit(ObjectId from, ObjectId to)
            {
                if (!objects.TryGetValue(from, out var ids)) return;
                var fromName = Record(from);
                // An object that refuses is left as it was, and keeps its layer in use.
                var refused = Changes.TryEach(ids, id =>
                {
                    var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    var state = RecordEntity(entity, fromName);
                    // One Apply can move an object twice.
                    Writable.Ensure(entity.IsWriteEnabled, entity.UpgradeOpen);
                    if (from != to) entity.LayerId = to;
                    if (settings.MakeByLayer && entity is not Vertex)
                    {
                        if (state.Color is null) LayerStates.CaptureOverrides(entity, state);
                        SetEntityByLayer(entity);
                    }
                });
                refusedCount += refused.Count;
                if (from != to)
                {
                    if (!objects.TryGetValue(to, out var moved)) objects[to] = moved = [];
                    moved.AddRange(ids.Except(refused));
                    objects[from] = refused;
                }
            }

            foreach (var (source, target) in mappings)
            {
                if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) continue;
                if (!LayerTables.TryFind(lt, tr, source, out var sourceId)) continue;

                EnsureNotCurrentLayer(db, tr, source);
                var sourceName = Record(sourceId);

                if (LayerTables.TryFind(lt, tr, target, out var targetId))
                {
                    Record(targetId);
                    Edit(sourceId, targetId);
                    merged.Add((sourceId, source));
                }
                else
                {
                    var layer = (LayerTableRecord)tr.GetObject(sourceId, OpenMode.ForWrite);
                    snapshot.Renames.Add(new RenameRecord(layer.Name, target));
                    layer.Name = target;
                    targetId = sourceId;
                    if (settings.MakeByLayer) Edit(sourceId, sourceId);
                }

                if (standardLayers.TryGetValue(target, out var props))
                {
                    var ltr = (LayerTableRecord)tr.GetObject(targetId, OpenMode.ForWrite);

                    if (settings.MatchColor)
                        ltr.Color = props.Color;

                    if (settings.MatchLinetype)
                        ltr.LinetypeObjectId = GetLinetypeId(db, tr, props.Linetype);

                    if (settings.MatchLineweight)
                        ltr.LineWeight = props.LineWeight;

                    ltr.IsPlottable = props.IsPlottable;

                    if (!string.IsNullOrEmpty(props.Description))
                        ltr.Description = props.Description;

                    synced++;
                }

                renamed++;
            }

            foreach (var (id, state) in entities.Select(pair => (pair.Key, pair.Value)))
                state.NewLayer = ((LayerTableRecord)tr.GetObject(
                    ((Entity)tr.GetObject(id, OpenMode.ForRead)).LayerId, OpenMode.ForRead)).Name;

            RollbackStamps.Write(db, tr, stamp);
            // Saved before the commit: if it cannot be written, nothing changes.
            new RollbackStore(RollbackDirectory).Save(snapshot);
            tr.Commit();
        }

        return new ApplyMappingsResult(renamed, synced, EraseMerged(db, merged), refusedCount);
    }

    internal static string RollbackDirectory =>
        System.IO.Path.Combine(PluginConfig.ConfigDirectory, "rollback");

    private static Dictionary<ObjectId, List<ObjectId>> ObjectsByLayer(Database db, Transaction tr)
    {
        var byLayer = new Dictionary<ObjectId, List<ObjectId>>();
        foreach (var id in DrawingObjects.All(db, tr))
        {
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity entity) continue;
            if (!byLayer.TryGetValue(entity.LayerId, out var ids)) byLayer[entity.LayerId] = ids = [];
            ids.Add(id);
        }
        return byLayer;
    }

    // A merge gives objects the target's visibility. Asked before anything changes.
    private static void ConfirmVisibility(
        Database db,
        Transaction tr,
        LayerTable lt,
        Dictionary<ObjectId, List<ObjectId>> objects,
        IReadOnlyDictionary<string, string> mappings)
    {
        // For each layer, the viewports that freeze it.
        var frozenIn = new Dictionary<ObjectId, List<string>>();
        foreach (var ids in objects.Values)
            foreach (var id in ids)
                if (tr.GetObject(id, OpenMode.ForRead) is Viewport viewport)
                    foreach (ObjectId layerId in viewport.GetFrozenLayers())
                    {
                        if (!frozenIn.TryGetValue(layerId, out var viewports)) frozenIn[layerId] = viewports = [];
                        viewports.Add(viewport.Handle.ToString());
                    }

        var layers = new Dictionary<string, LayerVisibility>(StringComparer.OrdinalIgnoreCase);
        foreach (ObjectId id in lt)
        {
            var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            var hidden = frozenIn.TryGetValue(id, out var viewports) ? viewports : [];
            if (layer.IsOff || layer.IsFrozen) hidden = [LayerVisibility.Everywhere];
            layers[layer.Name] = new LayerVisibility(hidden, objects.TryGetValue(id, out var on) && on.Count > 0);
        }

        var warning = Visibility.MergeWarning(mappings.Select(m => (m.Key, m.Value)), layers);
        if (warning is null) return;

        // Owned by AutoCAD's window, so that the question cannot open behind it.
        const uint yesNo = 0x4, warningIcon = 0x30, noIsDefault = 0x100, toFront = 0x10000;
        const int yes = 6;
        var answer = MessageBox(
            Application.MainWindow.Handle, warning + "\n\nApply anyway?", "Layer Herder",
            yesNo | warningIcon | noIsDefault | toFront);
        if (answer != yes)
            throw new InvalidOperationException("Apply cancelled. No changes were made.");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);

    // Checked before anything changes. Nothing is ever unlocked for the user.
    private static void ThrowIfLocked(
        Transaction tr,
        LayerTable lt,
        Dictionary<ObjectId, List<ObjectId>> objects,
        IReadOnlyDictionary<string, string> mappings,
        bool makeByLayer)
    {
        var existing = new List<string>();
        var lockedWithObjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ObjectId id in lt)
        {
            var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            existing.Add(layer.Name);
            if (layer.IsLocked && objects.ContainsKey(id)) lockedWithObjects.Add(layer.Name);
        }

        var blocked = LayerSafety.LayersWhoseObjectsChange(
                mappings.Select(m => (m.Key, m.Value)), existing, makeByLayer)
            .Where(lockedWithObjects.Contains)
            .ToList();
        if (blocked.Count > 0)
            throw new InvalidOperationException(LayerSafety.LockedMessage(blocked));
    }

    // Returns the merged layers that stay because AutoCAD says they are still used.
    private static List<string> EraseMerged(Database db, List<(ObjectId Id, string Name)> merged)
    {
        var kept = new List<string>();
        if (merged.Count == 0) return kept;

        using var tr = db.TransactionManager.StartTransaction();
        var free = DrawingObjects.Unreferenced(db, merged.Select(layer => layer.Id));
        foreach (var (id, name) in merged)
        {
            if (!free.Contains(id))
            {
                kept.Add(name);
                continue;
            }
            try
            {
                ((LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite)).Erase(true);
            }
            catch (System.Exception)
            {
                kept.Add(name);
            }
        }
        tr.Commit();
        return kept;
    }

    private static void EnsureNotCurrentLayer(Database db, Transaction tr, string layerName)
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        if (doc.Database != db) return;

        var curLtr = (LayerTableRecord)tr.GetObject(doc.Database.Clayer, OpenMode.ForRead);
        if (!string.Equals(curLtr.Name, layerName, StringComparison.OrdinalIgnoreCase)) return;

        Writable.Ensure(curLtr.IsWriteEnabled, curLtr.UpgradeOpen);
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (lt.Has("0"))
            doc.Database.Clayer = lt["0"];

        var ed = doc.Editor;
        ed.WriteMessage($"\n  Switched current layer from '{layerName}' to '0'.");
    }

    internal static ObjectId GetLinetypeId(Database db, Transaction tr, string name)
    {
        var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
        if (lt.Has(name))
            return lt[name];
        return lt["Continuous"];
    }

    internal static string GetLinetypeName(Transaction tr, LayerTableRecord ltr)
    {
        if (!ltr.LinetypeObjectId.IsValid)
            return "Continuous";
        var ltrLt = (LinetypeTableRecord)tr.GetObject(ltr.LinetypeObjectId, OpenMode.ForRead);
        return ltrLt.Name;
    }

    internal static LineWeight ParseLineWeight(string value) =>
        Enum.TryParse<LineWeight>(value, out var result)
            ? result
            : LineWeight.LineWeight000;

    private static void SetEntityByLayer(Entity ent)
    {
        ent.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
        ent.Linetype = "ByLayer";
        ent.LineWeight = LineWeight.ByLayer;
        ent.Transparency = new Transparency(TransparencyMethod.ByLayer);
    }
}
