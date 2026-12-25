using System.ComponentModel.DataAnnotations;
using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Services;

// ---------- Part DTOs ----------
public sealed record CreatePartRequest(
    [Required, StringLength(150, MinimumLength = 2)] string Name,
    [StringLength(1000)] string Description,
    PartType Type,
    [Range(0, 100000000)] decimal UnitCost,
    [Range(0, 100000)] decimal WeightKg,
    [StringLength(40)] string? PartNumber = null,
    [StringLength(20)] string? UnitOfMeasure = null,
    string? PerformedBy = null);

public sealed record UpdatePartRequest(
    [Required, StringLength(150, MinimumLength = 2)] string Name,
    [StringLength(1000)] string Description,
    [Range(0, 100000000)] decimal UnitCost,
    [Range(0, 100000)] decimal WeightKg,
    [StringLength(20)] string? UnitOfMeasure = null,
    string? PerformedBy = null);

public sealed record TransitionLifecycleRequest(
    LifecycleStatus TargetStatus,
    string? PerformedBy = null);

public sealed record PartSummaryDto(
    int Id,
    string PartNumber,
    string Name,
    string Description,
    PartType Type,
    string CurrentRevision,
    LifecycleStatus Status,
    decimal DirectUnitCost,
    decimal RollupUnitCost,
    decimal DirectWeightKg,
    decimal RollupWeightKg,
    string UnitOfMeasure,
    bool CanEditDirectly,
    bool CanModifyBom,
    bool CanDelete,
    IReadOnlyCollection<LifecycleStatus> AllowedTransitions,
    DateTime UpdatedAtUtc);

public sealed record PartRevisionDto(
    int Id,
    string RevisionCode,
    string NameSnapshot,
    string DescriptionSnapshot,
    decimal UnitCostSnapshot,
    decimal WeightKgSnapshot,
    string ChangeSummary,
    string Author,
    DateTime CreatedAtUtc);

public sealed record PartDetailDto(
    PartSummaryDto Part,
    IReadOnlyList<PartRevisionDto> Revisions,
    int DirectChildCount,
    int DirectParentCount);

// ---------- BOM DTOs ----------
public sealed record AddBomEdgeRequest(
    [Range(1, int.MaxValue)] int ParentPartId,
    [Range(1, int.MaxValue)] int ChildPartId,
    [Range(1, 100000)] int Quantity,
    [StringLength(200)] string? ReferenceNote = null,
    string? PerformedBy = null);

public sealed record BomEdgeDto(
    int Id,
    int ParentPartId,
    string ParentPartNumber,
    int ChildPartId,
    string ChildPartNumber,
    string ChildName,
    int Quantity,
    string ReferenceNote);

public sealed record SqlWhereUsedRow(
    int AssemblyPartId,
    string PartNumber,
    string Name,
    int Depth,
    int PathQty);

// ---------- ECR DTOs ----------
public sealed record CreateChangeRequestDto(
    [Range(1, int.MaxValue)] int PartId,
    [Required, StringLength(200, MinimumLength = 4)] string Title,
    [Required, StringLength(1000, MinimumLength = 4)] string Reason,
    [Required, StringLength(100)] string RequestedBy,
    ChangePriority Priority,
    string? ProposedName = null,
    string? ProposedDescription = null,
    [Range(0, 100000000)] decimal? ProposedUnitCost = null,
    [Range(0, 100000)] decimal? ProposedWeightKg = null);

public sealed record ReviewChangeRequestDto(
    [Required, StringLength(100)] string Reviewer,
    [StringLength(500)] string? ReviewNotes = null);

public sealed record ChangeRequestResponseDto(
    int Id,
    string EcrNumber,
    int PartId,
    string PartNumber,
    string PartName,
    string CurrentRevision,
    LifecycleStatus PartStatus,
    string Title,
    string Reason,
    string RequestedBy,
    ChangePriority Priority,
    ChangeRequestStatus Status,
    string? ProposedName,
    string? ProposedDescription,
    decimal? ProposedUnitCost,
    decimal? ProposedWeightKg,
    string? Reviewer,
    string? ReviewNotes,
    string? ResultingRevision,
    DateTime CreatedAtUtc,
    DateTime? ReviewedAtUtc);

// ---------- Dashboard Summary ----------
public sealed record DashboardStatsDto(
    int TotalParts,
    int ReleasedParts,
    int InReviewParts,
    int InDesignParts,
    int ObsoleteParts,
    int TotalBomLinks,
    int PendingEcrs,
    int ApprovedEcrs,
    int TotalRevisions);
