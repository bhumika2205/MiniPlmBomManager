using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Domain.Entities;

/// <summary>
/// Engineering Change Request (ECR) governing controlled modifications
/// to released or in-review parts.
/// </summary>
public class ChangeRequest
{
    public int Id { get; set; }

    /// <summary>Structured code such as ECR-2026-001.</summary>
    public string EcrNumber { get; set; } = string.Empty;

    public int PartId { get; set; }
    public Part Part { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public string RequestedBy { get; set; } = string.Empty;

    public ChangePriority Priority { get; set; } = ChangePriority.Medium;

    public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.Pending;

    // Proposed updates applied atomically on approval
    public string? ProposedName { get; set; }
    public string? ProposedDescription { get; set; }
    public decimal? ProposedUnitCost { get; set; }
    public decimal? ProposedWeightKg { get; set; }

    public string? Reviewer { get; set; }
    public string? ReviewNotes { get; set; }
    public string? ResultingRevision { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAtUtc { get; set; }
}
