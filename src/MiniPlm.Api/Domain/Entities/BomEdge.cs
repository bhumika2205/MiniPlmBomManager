namespace MiniPlm.Api.Domain.Entities;

/// <summary>
/// Directed edge in the Bill of Materials (BOM) DAG.
/// Represents "ParentPart uses Quantity units of ChildPart".
/// </summary>
public class BomEdge
{
    public int Id { get; set; }

    public int ParentPartId { get; set; }
    public Part ParentPart { get; set; } = null!;

    public int ChildPartId { get; set; }
    public Part ChildPart { get; set; } = null!;

    public int Quantity { get; set; } = 1;

    /// <summary>Optional designator/note (e.g., "Front Axle", "Left Side").</summary>
    public string ReferenceNote { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
