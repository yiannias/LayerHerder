using Xunit;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Tests;

public sealed class RollbackStoreTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "lh-rollback-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private static RollbackSnapshot Record(RollbackStamp stamp) =>
        new() { DrawingKey = stamp.DrawingKey, ApplyId = stamp.ApplyId };

    private static readonly string KeyA = new('a', 32);
    private static readonly string KeyB = new('b', 32);

    [Fact]
    public void Each_drawing_has_its_own_file()
    {
        var store = new RollbackStore(_directory);
        store.Save(Record(new RollbackStamp(KeyA, "one", "a.dwg")));
        store.Save(Record(new RollbackStamp(KeyB, "two", "b.dwg")));

        Assert.Equal("one", store.Load(KeyA)!.ApplyId);
        Assert.Equal("two", store.Load(KeyB)!.ApplyId);
    }

    [Fact]
    public void A_record_keeps_layer_and_object_state()
    {
        var store = new RollbackStore(_directory);
        var record = Record(new RollbackStamp(KeyA, "one", "a.dwg"));
        record.Renames.Add(new RenameRecord("OLD", "NEW"));
        record.Layers.Add(new LayerState
        {
            Name = "OLD",
            Color = new ColorState { Method = "ByColor", Red = 10, Green = 20, Blue = 30, BookName = "BOOK", ColorName = "Name" },
            IsOff = true,
            IsFrozen = true,
            IsLocked = true,
            TransparencyAlpha = 128,
        });
        record.Entities.Add(new EntityState { Handle = 42, Layer = "OLD" });
        store.Save(record);

        var loaded = store.Load(KeyA)!;

        Assert.Equal("NEW", loaded.Renames[0].To);
        var layer = loaded.Layers[0];
        Assert.Equal("ByColor", layer.Color.Method);
        Assert.Equal(30, layer.Color.Blue);
        Assert.Equal("BOOK", layer.Color.BookName);
        Assert.True(layer.IsOff && layer.IsFrozen && layer.IsLocked);
        Assert.Equal((byte)128, layer.TransparencyAlpha);
        Assert.Equal(42, loaded.Entities[0].Handle);
    }

    [Fact]
    public void Rollback_is_refused_in_a_drawing_that_was_never_applied_to()
    {
        var refusal = RollbackStore.Refusal(stamp: null, record: null, legacyFileExists: false);

        Assert.Contains("nothing to roll back in this drawing", refusal);
    }

    [Fact]
    public void An_old_save_file_that_names_no_drawing_is_refused_and_said_so()
    {
        var refusal = RollbackStore.Refusal(stamp: null, record: null, legacyFileExists: true);

        Assert.Contains("does not say which drawing", refusal);
    }

    [Fact]
    public void Rollback_is_refused_when_the_record_belongs_to_a_later_apply()
    {
        var stamp = new RollbackStamp(KeyA, "mine", "a.dwg");
        var newer = Record(new RollbackStamp(KeyA, "newer", "a.dwg"));

        Assert.Contains("later Apply", RollbackStore.Refusal(stamp, newer, legacyFileExists: false));
    }

    [Fact]
    public void Rollback_is_refused_when_the_file_is_gone()
    {
        var stamp = new RollbackStamp(KeyA, "mine", "a.dwg");

        Assert.Contains("not found", RollbackStore.Refusal(stamp, record: null, legacyFileExists: false));
    }

    [Fact]
    public void The_matching_record_is_allowed()
    {
        var stamp = new RollbackStamp(KeyA, "mine", "a.dwg");

        Assert.Null(RollbackStore.Refusal(stamp, Record(stamp), legacyFileExists: true));
    }

    [Fact]
    public void A_drawing_keeps_its_key_until_it_is_saved_elsewhere()
    {
        var first = RollbackStamp.Next(previous: null, path: @"C:\p\a.dwg");
        var again = RollbackStamp.Next(first, @"c:\P\A.DWG");
        var savedAs = RollbackStamp.Next(first, @"C:\p\b.dwg");

        Assert.Equal(first.DrawingKey, again.DrawingKey);
        Assert.NotEqual(first.ApplyId, again.ApplyId);
        Assert.NotEqual(first.DrawingKey, savedAs.DrawingKey);
    }

    [Theory]
    [InlineData("..\\..\\evil")]
    [InlineData("")]
    public void A_key_that_is_not_one_of_ours_reads_nothing(string key)
    {
        Assert.Null(new RollbackStore(_directory).Load(key));
    }
}
