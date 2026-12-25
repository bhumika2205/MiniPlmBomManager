namespace MiniPlm.Api.Domain.Entities;

/// <summary>
/// Immutable snapshot of a part at a specific revision (Digital Thread history).
/// </summary>
public class PartRevision
{
    public int Id { get; set; }

    public int PartId { get; set; }
    public Part Part { get; set; } = null!;

    public string RevisionCode { get; set; } = "v1.0";

    public string NameSnapshot { get; set; } = string.Empty;

    public string DescriptionSnapshot { get; set; } = string.Empty;

    public decimal UnitCostSnapshot { get; set; }

    public decimal WeightKgSnapshot { get; set; }

    public string ChangeSummary { get; set; } = "Initial release";

    public string Author { get; set; } = "System";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
