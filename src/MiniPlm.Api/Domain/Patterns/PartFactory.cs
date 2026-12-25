using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Domain.Patterns;

/// <summary>
/// Factory Pattern: constructs standardized Parts with structured part numbers
/// and sensible engineering defaults based on PartType.
/// </summary>
public static class PartFactory
{
    public static string GetPrefix(PartType type) => type switch
    {
        PartType.Assembly => "ASM",
        PartType.Component => "CMP",
        PartType.RawMaterial => "RAW",
        _ => "PRT"
    };

    public static string DefaultUnitOfMeasure(PartType type) => type switch
    {
        PartType.Assembly => "unit",
        PartType.Component => "pcs",
        PartType.RawMaterial => "kg",
        _ => "pcs"
    };

    public static Part Create(
        string name,
        string description,
        PartType type,
        decimal unitCost,
        decimal weightKg,
        int sequenceNumber,
        string? customPartNumber = null,
        string? unitOfMeasure = null)
    {
        var partNumber = string.IsNullOrWhiteSpace(customPartNumber)
            ? $"{GetPrefix(type)}-{1000 + sequenceNumber}"
            : customPartNumber.Trim().ToUpperInvariant();

        var now = DateTime.UtcNow;

        var part = new Part
        {
            PartNumber = partNumber,
            Name = name.Trim(),
            Description = description.Trim(),
            Type = type,
            CurrentRevision = "v1.0",
            Status = LifecycleStatus.InDesign,
            UnitCost = Math.Round(unitCost, 2),
            WeightKg = Math.Round(weightKg, 4),
            UnitOfMeasure = string.IsNullOrWhiteSpace(unitOfMeasure)
                ? DefaultUnitOfMeasure(type)
                : unitOfMeasure.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        part.Revisions.Add(new PartRevision
        {
            RevisionCode = "v1.0",
            NameSnapshot = part.Name,
            DescriptionSnapshot = part.Description,
            UnitCostSnapshot = part.UnitCost,
            WeightKgSnapshot = part.WeightKg,
            ChangeSummary = "Initial part creation",
            Author = "Engineering",
            CreatedAtUtc = now
        });

        return part;
    }
}
