using Autodesk.AutoCAD.DatabaseServices;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Core;

/// <summary>Keeps the rollback stamp in the drawing's named object dictionary.</summary>
internal static class RollbackStamps
{
    private const string Entry = "LAYERHERDER_ROLLBACK";

    internal static RollbackStamp? Read(Database db, Transaction tr)
    {
        var dictionary = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
        if (!dictionary.Contains(Entry)) return null;
        if (tr.GetObject(dictionary.GetAt(Entry), OpenMode.ForRead) is not Xrecord record) return null;
        var values = record.Data?.AsArray();
        return values is { Length: 3 }
            ? new RollbackStamp((string)values[0].Value, (string)values[1].Value, (string)values[2].Value)
            : null;
    }

    internal static void Write(Database db, Transaction tr, RollbackStamp stamp)
    {
        var dictionary = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
        Xrecord record;
        if (dictionary.Contains(Entry))
        {
            record = (Xrecord)tr.GetObject(dictionary.GetAt(Entry), OpenMode.ForWrite);
        }
        else
        {
            record = new Xrecord();
            dictionary.SetAt(Entry, record);
            tr.AddNewlyCreatedDBObject(record, true);
        }
        var text = (int)DxfCode.Text;
        record.Data = new ResultBuffer(
            new TypedValue(text, stamp.DrawingKey),
            new TypedValue(text, stamp.ApplyId),
            new TypedValue(text, stamp.PathHash));
    }

    internal static void Remove(Database db, Transaction tr)
    {
        var dictionary = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
        if (!dictionary.Contains(Entry)) return;
        // Out of the dictionary first: erasing can take the entry with it.
        var id = dictionary.GetAt(Entry);
        dictionary.Remove(Entry);
        tr.GetObject(id, OpenMode.ForWrite).Erase();
    }
}
