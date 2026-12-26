using Xunit;
using AcLayerStandardizer.Core;

namespace AcLayerStandardizer.Tests;

public class LayerSafetyTests
{
    // AutoCAD's ObjectIdCollection(ids) reads ids[0] without looking at the length.
    private static HashSet<int> LikeAutoCad(int[] ids) => new() { ids[0] };

    [Fact]
    public void AutoCad_is_not_asked_about_an_empty_list()
    {
        Assert.Empty(LayerSafety.AskAbout(System.Array.Empty<int>(), LikeAutoCad));
    }

    [Fact]
    public void AutoCad_is_asked_when_there_is_something_to_ask()
    {
        Assert.Equal(new[] { 7 }, LayerSafety.AskAbout(new[] { 7, 8 }, LikeAutoCad));
    }

    [Fact]
    public void A_layer_counted_empty_but_still_used_is_not_empty()
    {
        var empty = LayerSafety.TrulyEmpty(
            countedEmpty: new[] { "A", "ONLY-ATTR" },
            unreferenced: new[] { "a", "OTHER" });

        Assert.Equal(new[] { "A" }, empty);
    }

    [Fact]
    public void A_plain_rename_edits_no_objects()
    {
        var edited = LayerSafety.LayersWhoseObjectsChange(
            new[] { ("OLD", "NEW") }, existingLayers: new[] { "OLD" }, makeByLayer: false);

        Assert.Empty(edited);
    }

    [Fact]
    public void A_merge_into_an_existing_layer_moves_the_source_objects()
    {
        var edited = LayerSafety.LayersWhoseObjectsChange(
            new[] { ("OLD", "std") }, existingLayers: new[] { "OLD", "STD" }, makeByLayer: false);

        Assert.Equal(new[] { "OLD" }, edited);
    }

    [Fact]
    public void Two_sources_with_one_new_target_merge_the_second()
    {
        var edited = LayerSafety.LayersWhoseObjectsChange(
            new[] { ("A", "NEW"), ("B", "NEW") }, existingLayers: new[] { "A", "B" }, makeByLayer: false);

        Assert.Equal(new[] { "B" }, edited);
    }

    [Fact]
    public void Make_by_layer_edits_objects_on_renamed_layers_too()
    {
        var edited = LayerSafety.LayersWhoseObjectsChange(
            new[] { ("OLD", "NEW") }, existingLayers: new[] { "OLD" }, makeByLayer: true);

        Assert.Equal(new[] { "OLD" }, edited);
    }

    [Fact]
    public void A_mapping_to_itself_or_from_a_missing_layer_changes_nothing()
    {
        var edited = LayerSafety.LayersWhoseObjectsChange(
            new[] { ("A", "a"), ("GONE", "STD") }, existingLayers: new[] { "A", "STD" }, makeByLayer: true);

        Assert.Empty(edited);
    }

    [Fact]
    public void The_locked_layer_message_names_them_and_says_nothing_changed()
    {
        var message = LayerSafety.LockedMessage(new[] { "B-LOCK", "A-LOCK" });

        Assert.Contains("A-LOCK, B-LOCK", message);
        Assert.Contains("Unlock", message);
        Assert.Contains("No changes were made", message);
    }
}
