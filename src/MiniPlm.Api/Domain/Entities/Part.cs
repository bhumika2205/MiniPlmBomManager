using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Domain.Entities;

/// <summary>
/// Represents an engineering item (Assembly, Component, or Raw Material)
/// managed across the product lifecycle.
/// </summary>
public class Part
{
    public int Id { get; set; }

    /// <summary>Unique structured identifier (e.g., ASM-1001, CMP-2004).</summary>
    public string PartNumber { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public PartType Type { get; set; } = PartType.Component;

    /// <summary>Current major.minor revision tag (e.g., v1.0, v1.1).</summary>
    public string CurrentRevision { get; set; } = "v1.0";

    public LifecycleStatus Status { get; set; } = LifecycleStatus.InDesign;

    /// <summary>Direct manufacturing/procurement unit cost (excludes child BOM cost for assemblies).</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Direct unit weight in kilograms.</summary>
    public decimal WeightKg { get; set; }

    public string UnitOfMeasure { get; set; } = "pcs";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ICollection<PartRevision> Revisions { get; set; } = new List<PartRevision>();
    public ICollection<BomEdge> ChildLinks { get; set; } = new List<BomEdge>();
    public ICollection<BomEdge> ParentLinks { get; set; } = new List<BomEdge>();
    public ICollection<ChangeRequest> ChangeRequests { get; set; } = new List<ChangeRequest>();
}
