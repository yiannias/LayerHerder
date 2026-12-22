using System.Text.Json;

namespace AcLayerStandardizer.Data;

/// <summary>
/// What a drawing carries about its last Apply. It is stored inside the drawing, so it
/// follows Save As, copy, and move, and is undone by AutoCAD's undo along with the Apply.
/// </summary>
public sealed record RollbackStamp(string DrawingKey, string ApplyId, string PathHash)
{
    /// <summary>
    /// The stamp for a new Apply. A drawing keeps its key, and so its one file, until it
    /// is applied to under another path (Save As or a copy), which must not overwrite
    /// the original's record.
    /// </summary>
    public static RollbackStamp Next(RollbackStamp? previous, string path)
    {
        var hash = Core.PathHash.Of(path);
        var key = previous is not null && previous.PathHash == hash
            ? previous.DrawingKey
            : Guid.NewGuid().ToString("N");
        return new RollbackStamp(key, Guid.NewGuid().ToString("N"), hash);
    }
}

/// <summary>One rollback file per drawing.</summary>
public sealed class RollbackStore(string directory)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public void Save(RollbackSnapshot snapshot)
    {
        var path = FileFor(snapshot.DrawingKey)
            ?? throw new InvalidOperationException("The rollback record has no drawing key.");
        System.IO.Directory.CreateDirectory(directory);
        snapshot.Timestamp = DateTime.UtcNow;
        System.IO.File.WriteAllText(path, JsonSerializer.Serialize(snapshot, JsonOptions));
    }

    public RollbackSnapshot? Load(string drawingKey)
    {
        var path = FileFor(drawingKey);
        if (path is null || !System.IO.File.Exists(path)) return null;
        return JsonSerializer.Deserialize<RollbackSnapshot>(System.IO.File.ReadAllText(path));
    }

    // The key is read from a drawing, so only our own 32 hex digits may name a file.
    private string? FileFor(string drawingKey) =>
        Guid.TryParseExact(drawingKey, "N", out _)
            ? System.IO.Path.Combine(directory, drawingKey + ".json")
            : null;

    /// <summary>Why a rollback must not run in this drawing, or null when it may.</summary>
    public static string? Refusal(RollbackStamp? stamp, RollbackSnapshot? record, bool legacyFileExists)
    {
        if (stamp is null)
        {
            var message = "There is nothing to roll back in this drawing.";
            if (legacyFileExists)
                message += " A save file from an earlier version exists, but it does not say which "
                    + "drawing it belongs to, so it is not used.";
            return message;
        }
        if (record is null)
            return "The rollback file for this drawing was not found. It may have been made on another computer.";
        if (record.DrawingKey != stamp.DrawingKey || record.ApplyId != stamp.ApplyId)
            return "The rollback file was replaced by a later Apply (perhaps in a copy of this drawing), "
                + "so it does not match this drawing.";
        return null;
    }
}
