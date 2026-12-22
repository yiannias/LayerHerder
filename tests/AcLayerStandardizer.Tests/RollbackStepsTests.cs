using Xunit;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Tests;

public class RollbackStepsTests
{
    private sealed class FakeDrawing : IRollbackDrawing
    {
        public readonly Dictionary<long, string> Objects = new();
        public readonly HashSet<string> Layers = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Locked = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<long> Refusing = new();
        public readonly List<string> Calls = new();

        public bool TryGetLayer(long handle, out string layer) => Objects.TryGetValue(handle, out layer!);
        public bool IsLocked(string layer) => Locked.Contains(layer);
        public bool LayerExists(string name) => Layers.Contains(name);

        public void RenameLayer(string from, string to)
        {
            Calls.Add($"rename {from} {to}");
            Layers.Remove(from);
            Layers.Add(to);
        }

        public bool LayerTableIsWritable { get; private set; }

        // As AutoCAD: upgrading a table that is already open for writing is an error.
        public void OpenLayerTableForWrite()
        {
            if (LayerTableIsWritable) throw new InvalidOperationException("eWasOpenForWrite");
            LayerTableIsWritable = true;
        }

        public void CreateLayer(string name)
        {
            if (!LayerTableIsWritable) throw new InvalidOperationException("eNotOpenForWrite");
            Calls.Add($"create {name}");
            Layers.Add(name);
        }

        public void RestoreObject(EntityState state)
        {
            if (Refusing.Contains(state.Handle)) throw new InvalidOperationException("refused");
            Calls.Add($"object {state.Handle}");
        }

        public IEnumerable<string> RestoreLayer(LayerState state)
        {
            Calls.Add($"layer {state.Name}");
            return Array.Empty<string>();
        }

        public void RemoveStamp() => Calls.Add("stamp");
    }

    // A was renamed to X, then B was merged into X and erased.
    private static RollbackSnapshot Record() => new()
    {
        Renames = { new RenameRecord("A", "X") },
        Layers = { new LayerState { Name = "A" }, new LayerState { Name = "B" } },
        Entities =
        {
            new EntityState { Handle = 1, Layer = "B", NewLayer = "X", IsVertex = true },
            new EntityState { Handle = 2, Layer = "B", NewLayer = "X" },
        },
    };

    private static FakeDrawing Applied() => new()
    {
        Layers = { "X" },
        Objects = { [1] = "X", [2] = "X" },
    };

    [Fact]
    public void Names_then_layers_then_objects_then_settings_then_the_stamp()
    {
        var drawing = Applied();

        RollbackSteps.Run(drawing, Record());

        Assert.Equal(
            new[] { "rename X A", "create B", "object 2", "object 1", "layer A", "layer B", "stamp" },
            drawing.Calls);
    }

    [Fact]
    public void Two_merged_layers_are_both_recreated()
    {
        var drawing = new FakeDrawing { Layers = { "STD" } };
        var record = new RollbackSnapshot
        {
            Layers = { new LayerState { Name = "OLD-A" }, new LayerState { Name = "OLD-B" } },
        };

        RollbackSteps.Run(drawing, record);

        Assert.Contains("create OLD-A", drawing.Calls);
        Assert.Contains("create OLD-B", drawing.Calls);
    }

    [Fact]
    public void A_locked_layer_stops_it_before_anything_changes()
    {
        var drawing = Applied();
        drawing.Locked.Add("X");

        var error = Assert.Throws<InvalidOperationException>(() => RollbackSteps.Run(drawing, Record()));

        Assert.Contains("X", error.Message);
        Assert.Empty(drawing.Calls);
    }

    [Fact]
    public void Later_work_is_left_alone_and_counted()
    {
        var drawing = Applied();
        drawing.Objects[2] = "MOVED-LATER";
        drawing.Objects.Remove(1);

        var report = RollbackSteps.Run(drawing, Record());

        Assert.Equal((1, 1), (report.Missing, report.ChangedSince));
        Assert.DoesNotContain(drawing.Calls, call => call.StartsWith("object"));
    }

    [Fact]
    public void An_object_that_refuses_is_counted_and_the_rest_goes_on()
    {
        var drawing = Applied();
        drawing.Refusing.Add(2);

        var report = RollbackSteps.Run(drawing, Record());

        Assert.Equal(1, report.Refused);
        Assert.Contains("object 1", drawing.Calls);
        Assert.Equal("stamp", drawing.Calls[drawing.Calls.Count - 1]);
    }
}
