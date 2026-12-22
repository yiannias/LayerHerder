namespace AcLayerStandardizer.Data;

/// <summary>Everything one Apply changed, as it was before. Plain data, no AutoCAD types.</summary>
public sealed class RollbackSnapshot
{
    public string DrawingKey { get; set; } = "";
    public string ApplyId { get; set; } = "";
    public DateTime Timestamp { get; set; }

    /// <summary>Renames in the order they happened.</summary>
    public List<RenameRecord> Renames { get; set; } = [];

    /// <summary>Each changed layer as it was before, under its original name.</summary>
    public List<LayerState> Layers { get; set; } = [];

    /// <summary>Each changed object as it was before.</summary>
    public List<EntityState> Entities { get; set; } = [];
}

public sealed record RenameRecord(string From, string To);

public sealed class ColorState
{
    public string Method { get; set; } = "ByAci";
    public short Index { get; set; }
    public byte Red { get; set; }
    public byte Green { get; set; }
    public byte Blue { get; set; }
    public string? BookName { get; set; }
    public string? ColorName { get; set; }
}

public sealed class LayerState
{
    public string Name { get; set; } = "";
    public ColorState Color { get; set; } = new();
    public string Linetype { get; set; } = "";
    public string LineWeight { get; set; } = "";
    public bool IsPlottable { get; set; }
    public string Description { get; set; } = "";
    public byte? TransparencyAlpha { get; set; }
    public bool IsOff { get; set; }
    public bool IsFrozen { get; set; }
    public bool IsLocked { get; set; }
    public bool IsHidden { get; set; }
    public bool ViewportVisibilityDefault { get; set; }
    public string? PlotStyleName { get; set; }
}

public sealed class EntityState
{
    public long Handle { get; set; }
    public string Layer { get; set; } = "";

    /// <summary>The layer the Apply left it on.</summary>
    public string NewLayer { get; set; } = "";
    public bool IsVertex { get; set; }

    /// <summary>Set only when "make ByLayer" changed the object's own properties.</summary>
    public ColorState? Color { get; set; }
    public string? Linetype { get; set; }
    public string? LineWeight { get; set; }
    public string? TransparencyMethod { get; set; }
    public byte TransparencyAlpha { get; set; }
}
