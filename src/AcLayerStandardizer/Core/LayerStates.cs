using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using AcLayerStandardizer.Data;

namespace AcLayerStandardizer.Core;

/// <summary>Reads and writes the parts of layers and objects that an Apply can change.</summary>
internal static class LayerStates
{
    internal static ColorState Capture(Color color) => new()
    {
        Method = color.ColorMethod.ToString(),
        Index = color.ColorIndex,
        Red = color.Red,
        Green = color.Green,
        Blue = color.Blue,
        BookName = color.HasBookName ? color.BookName : null,
        ColorName = color.HasColorName ? color.ColorName : null,
    };

    internal static Color ToColor(ColorState state)
    {
        if (state.BookName is not null && state.ColorName is not null)
            return Color.FromNames(state.ColorName, state.BookName);
        var method = (ColorMethod)Enum.Parse(typeof(ColorMethod), state.Method);
        return method == ColorMethod.ByColor
            ? Color.FromRgb(state.Red, state.Green, state.Blue)
            : Color.FromColorIndex(method, state.Index);
    }

    internal static LayerState Capture(Database db, Transaction tr, LayerTableRecord layer) => new()
    {
        Name = layer.Name,
        Color = Capture(layer.Color),
        Linetype = LayerApplier.GetLinetypeName(tr, layer),
        LineWeight = layer.LineWeight.ToString(),
        IsPlottable = layer.IsPlottable,
        Description = layer.Description,
        TransparencyAlpha = layer.Transparency.IsByAlpha ? layer.Transparency.Alpha : null,
        IsOff = layer.IsOff,
        IsFrozen = layer.IsFrozen,
        IsLocked = layer.IsLocked,
        IsHidden = layer.IsHidden,
        ViewportVisibilityDefault = layer.ViewportVisibilityDefault,
        // Named plot styles only: a color-dependent drawing has none to set.
        PlotStyleName = db.PlotStyleMode ? null : layer.PlotStyleName,
    };

    /// <summary>Puts back everything captured. Returns what AutoCAD refused.</summary>
    internal static List<string> Restore(Database db, Transaction tr, LayerTableRecord layer, LayerState state)
    {
        var failed = new List<string>();
        void Set(string what, Action change)
        {
            try { change(); }
            catch (System.Exception) { failed.Add($"{state.Name}: {what}"); }
        }

        Set("color", () => layer.Color = ToColor(state.Color));
        Set("linetype", () => layer.LinetypeObjectId = LayerApplier.GetLinetypeId(db, tr, state.Linetype));
        Set("lineweight", () => layer.LineWeight = LayerApplier.ParseLineWeight(state.LineWeight));
        Set("plot setting", () => layer.IsPlottable = state.IsPlottable);
        Set("description", () => layer.Description = state.Description);
        if (state.TransparencyAlpha is { } alpha)
            Set("transparency", () => layer.Transparency = new Transparency(alpha));
        if (layer.IsOff != state.IsOff) Set("off", () => layer.IsOff = state.IsOff);
        if (layer.IsFrozen != state.IsFrozen) Set("frozen", () => layer.IsFrozen = state.IsFrozen);
        if (layer.IsHidden != state.IsHidden) Set("hidden", () => layer.IsHidden = state.IsHidden);
        if (layer.ViewportVisibilityDefault != state.ViewportVisibilityDefault)
            Set("new viewport freeze", () => layer.ViewportVisibilityDefault = state.ViewportVisibilityDefault);
        if (state.PlotStyleName is { } plotStyle && !db.PlotStyleMode)
            Set("plot style", () => layer.PlotStyleName = plotStyle);
        if (layer.IsLocked != state.IsLocked) Set("locked", () => layer.IsLocked = state.IsLocked);
        return failed;
    }

    /// <summary>Records the properties "make ByLayer" is about to replace.</summary>
    internal static void CaptureOverrides(Entity entity, EntityState state)
    {
        state.Color = Capture(entity.Color);
        state.Linetype = entity.Linetype;
        state.LineWeight = entity.LineWeight.ToString();
        var transparency = entity.Transparency;
        state.TransparencyMethod = transparency.IsByAlpha ? "ByAlpha"
            : transparency.IsByBlock ? "ByBlock" : "ByLayer";
        state.TransparencyAlpha = transparency.IsByAlpha ? transparency.Alpha : (byte)255;
    }

    internal static void RestoreOverrides(Entity entity, EntityState state)
    {
        // Only what is still ByLayer: anything set since the Apply is later work.
        if (state.Color is not null && entity.Color.IsByLayer) entity.Color = ToColor(state.Color);
        if (state.Linetype is not null && entity.Linetype.Equals("ByLayer", StringComparison.OrdinalIgnoreCase))
            entity.Linetype = state.Linetype;
        if (state.LineWeight is not null && entity.LineWeight == LineWeight.ByLayer)
            entity.LineWeight = LayerApplier.ParseLineWeight(state.LineWeight);
        if (state.TransparencyMethod is not null && entity.Transparency.IsByLayer)
            entity.Transparency = state.TransparencyMethod switch
            {
                "ByAlpha" => new Transparency(state.TransparencyAlpha),
                "ByBlock" => new Transparency(TransparencyMethod.ByBlock),
                _ => new Transparency(TransparencyMethod.ByLayer),
            };
    }
}
