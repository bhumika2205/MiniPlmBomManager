namespace MiniPlm.Api.Domain.Entities;

/// <summary>
/// Append-only audit entry forming the Digital Thread across parts, BOM links, and ECRs.
/// </summary>
public class AuditLog
{
    public int Id { get; set; }

    public string EntityType { get; set; } = string.Empty;

    public int EntityId { get; set; }

    public string EntityCode { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;

    public string PerformedBy { get; set; } = "System";

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
