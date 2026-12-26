using Autodesk.AutoCAD.DatabaseServices;

namespace AcLayerStandardizer.Core;

/// <summary>The one walk over a drawing's objects, shared by count, apply, and rollback.</summary>
internal static class DrawingObjects
{
    /// <summary>
    /// Every object in model space, layouts, and block definitions (nested and anonymous
    /// ones included), plus what those objects own: a block insert's attributes, and a
    /// heavy polyline's or mesh's vertices. External references are not ours to edit.
    /// </summary>
    internal static IEnumerable<ObjectId> All(Database db, Transaction tr)
    {
        var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        foreach (ObjectId blockId in blocks)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            if (block.IsFromExternalReference || block.IsFromOverlayReference || block.IsDependent) continue;

            foreach (ObjectId id in block)
            {
                yield return id;

                var owner = tr.GetObject(id, OpenMode.ForRead);
                if (owner is BlockReference insert)
                {
                    foreach (ObjectId attribute in insert.AttributeCollection)
                        yield return attribute;
                }
                else if (owner is Polyline2d or Polyline3d or PolyFaceMesh or PolygonMesh)
                {
                    foreach (var vertex in (System.Collections.IEnumerable)owner)
                        if (vertex is ObjectId vertexId)
                            yield return vertexId;
                }
            }
        }
    }

    /// <summary>
    /// The layers AutoCAD itself says nothing references. It never includes the current
    /// layer, layer 0, or a layer with anything on it.
    /// </summary>
    internal static HashSet<ObjectId> Unreferenced(Database db, IEnumerable<ObjectId> layerIds) =>
        LayerSafety.AskAbout(layerIds, wanted =>
        {
            var ids = new ObjectIdCollection(wanted);
            db.Purge(ids);
            return ids.Cast<ObjectId>().ToHashSet();
        });
}
