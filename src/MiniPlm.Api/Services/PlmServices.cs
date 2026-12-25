using Microsoft.EntityFrameworkCore;
using MiniPlm.Api.Algorithms;
using MiniPlm.Api.Data;
using MiniPlm.Api.Domain;
using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Domain.Enums;
using MiniPlm.Api.Domain.Patterns;

namespace MiniPlm.Api.Services;

public sealed class PartService
{
    private readonly IPlmRepository _repo;
    private readonly PlmDbContext _db;

    public PartService(IPlmRepository repo, PlmDbContext db)
    {
        _repo = repo;
        _db = db;
    }

    public async Task<DashboardStatsDto> GetDashboardStatsAsync(CancellationToken ct = default)
    {
        var parts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        var ecrs = await _repo.GetAllChangeRequestsAsync(ct);
        var revCount = await _db.PartRevisions.CountAsync(ct);

        return new DashboardStatsDto(
            TotalParts: parts.Count,
            ReleasedParts: parts.Count(p => p.Status == LifecycleStatus.Released),
            InReviewParts: parts.Count(p => p.Status == LifecycleStatus.InReview),
            InDesignParts: parts.Count(p => p.Status == LifecycleStatus.InDesign),
            ObsoleteParts: parts.Count(p => p.Status == LifecycleStatus.Obsolete),
            TotalBomLinks: edges.Count,
            PendingEcrs: ecrs.Count(c => c.Status == ChangeRequestStatus.Pending),
            ApprovedEcrs: ecrs.Count(c => c.Status == ChangeRequestStatus.Approved),
            TotalRevisions: revCount);
    }

    public async Task<List<PartSummaryDto>> GetAllAsync(
        string? search = null,
        LifecycleStatus? status = null,
        PartType? type = null,
        CancellationToken ct = default)
    {
        var parts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        var partsById = parts.ToDictionary(p => p.Id);

        IEnumerable<Part> filtered = parts;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(p =>
                p.PartNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        if (status.HasValue)
            filtered = filtered.Where(p => p.Status == status.Value);
        if (type.HasValue)
            filtered = filtered.Where(p => p.Type == type.Value);

        return filtered.Select(p => MapSummary(p, partsById, edges)).ToList();
    }

    public async Task<PartDetailDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var part = await _repo.GetPartByIdAsync(id, includeRevisions: true, ct)
            ?? throw new NotFoundException($"Part with ID {id} was not found.");

        var allParts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        var partsById = allParts.ToDictionary(p => p.Id);

        var summary = MapSummary(part, partsById, edges);
        var revisions = part.Revisions
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new PartRevisionDto(
                r.Id, r.RevisionCode, r.NameSnapshot, r.DescriptionSnapshot,
                r.UnitCostSnapshot, r.WeightKgSnapshot, r.ChangeSummary,
                r.Author, r.CreatedAtUtc))
            .ToList();

        return new PartDetailDto(
            summary,
            revisions,
            part.ChildLinks.Count,
            part.ParentLinks.Count);
    }

    public async Task<PartSummaryDto> CreateAsync(CreatePartRequest req, CancellationToken ct = default)
    {
        var seq = await _repo.GetNextPartSequenceAsync(ct);
        var part = PartFactory.Create(
            name: req.Name,
            description: req.Description ?? string.Empty,
            type: req.Type,
            unitCost: req.UnitCost,
            weightKg: req.WeightKg,
            sequenceNumber: seq,
            customPartNumber: req.PartNumber,
            unitOfMeasure: req.UnitOfMeasure);

        // Ensure uniqueness even if rows were previously deleted
        if (string.IsNullOrWhiteSpace(req.PartNumber))
        {
            while (await _repo.PartNumberExistsAsync(part.PartNumber, ct))
            {
                seq++;
                part.PartNumber = $"{PartFactory.GetPrefix(req.Type)}-{1000 + seq}";
            }
        }
        else if (await _repo.PartNumberExistsAsync(part.PartNumber, ct))
        {
            throw new ConflictException($"Part number '{part.PartNumber}' already exists.");
        }

        await _repo.AddPartAsync(part, ct);
        await _repo.SaveChangesAsync(ct);

        var actor = string.IsNullOrWhiteSpace(req.PerformedBy) ? "Engineer" : req.PerformedBy.Trim();
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "Part",
            EntityId = part.Id,
            EntityCode = part.PartNumber,
            Action = "PART_CREATED",
            Details = $"Created {part.Type} '{part.Name}' ({part.CurrentRevision}, ₹{part.UnitCost:N2}).",
            PerformedBy = actor,
            TimestampUtc = DateTime.UtcNow
        }, ct);
        await _repo.SaveChangesAsync(ct);

        var parts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return MapSummary(part, parts.ToDictionary(p => p.Id), edges);
    }

    public async Task<PartSummaryDto> UpdateAsync(int id, UpdatePartRequest req, CancellationToken ct = default)
    {
        var part = await _repo.GetPartByIdAsync(id, ct: ct)
            ?? throw new NotFoundException($"Part with ID {id} was not found.");

        var state = PartLifecycleContext.GetState(part.Status);
        if (!state.CanEditDirectly)
        {
            throw new ConflictException(
                $"Part '{part.PartNumber}' is in '{part.Status}' state and cannot be edited directly. Submit an Engineering Change Request (ECR) to modify released parts.");
        }

        part.Name = req.Name.Trim();
        part.Description = (req.Description ?? string.Empty).Trim();
        part.UnitCost = Math.Round(req.UnitCost, 2);
        part.WeightKg = Math.Round(req.WeightKg, 4);
        if (!string.IsNullOrWhiteSpace(req.UnitOfMeasure))
            part.UnitOfMeasure = req.UnitOfMeasure.Trim();
        part.UpdatedAtUtc = DateTime.UtcNow;

        var actor = string.IsNullOrWhiteSpace(req.PerformedBy) ? "Engineer" : req.PerformedBy.Trim();
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "Part",
            EntityId = part.Id,
            EntityCode = part.PartNumber,
            Action = "PART_UPDATED",
            Details = $"Updated '{part.Name}' (Cost: ₹{part.UnitCost:N2}, Weight: {part.WeightKg} kg).",
            PerformedBy = actor,
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _repo.SaveChangesAsync(ct);

        var parts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return MapSummary(part, parts.ToDictionary(p => p.Id), edges);
    }

    public async Task<PartSummaryDto> TransitionLifecycleAsync(
        int id,
        TransitionLifecycleRequest req,
        CancellationToken ct = default)
    {
        var part = await _repo.GetPartByIdAsync(id, ct: ct)
            ?? throw new NotFoundException($"Part with ID {id} was not found.");

        var previous = part.Status;
        var state = PartLifecycleContext.GetState(previous);
        state.EnsureCanTransitionTo(req.TargetStatus);

        part.Status = req.TargetStatus;
        part.UpdatedAtUtc = DateTime.UtcNow;

        var actor = string.IsNullOrWhiteSpace(req.PerformedBy) ? "Lead Engineer" : req.PerformedBy.Trim();
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "Part",
            EntityId = part.Id,
            EntityCode = part.PartNumber,
            Action = "LIFECYCLE_TRANSITION",
            Details = $"Lifecycle changed: {previous} → {req.TargetStatus} (Revision {part.CurrentRevision}).",
            PerformedBy = actor,
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _repo.SaveChangesAsync(ct);

        var parts = await _repo.GetAllPartsAsync(ct);
        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return MapSummary(part, parts.ToDictionary(p => p.Id), edges);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var part = await _repo.GetPartByIdAsync(id, includeRevisions: true, ct)
            ?? throw new NotFoundException($"Part with ID {id} was not found.");

        var state = PartLifecycleContext.GetState(part.Status);
        if (!state.CanDelete)
        {
            throw new ConflictException(
                $"Part '{part.PartNumber}' is '{part.Status}' and cannot be deleted. Only InDesign parts may be removed.");
        }

        if (part.ChildLinks.Count > 0 || part.ParentLinks.Count > 0)
        {
            throw new ConflictException(
                $"Part '{part.PartNumber}' is referenced in BOM relationships. Remove its BOM edges first.");
        }

        var code = part.PartNumber;
        _repo.RemovePart(part);
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "Part",
            EntityId = id,
            EntityCode = code,
            Action = "PART_DELETED",
            Details = $"Deleted InDesign part '{part.Name}'.",
            PerformedBy = "Engineer",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _repo.SaveChangesAsync(ct);
    }

    public async Task<BomGraphEngine.ChangeImpactReport> GetChangeImpactAsync(int id, CancellationToken ct = default)
    {
        var parts = await _repo.GetAllPartsAsync(ct);
        var partsById = parts.ToDictionary(p => p.Id);
        if (!partsById.ContainsKey(id))
            throw new NotFoundException($"Part with ID {id} was not found.");

        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return BomGraphEngine.AnalyzeChangeImpact(id, partsById, edges);
    }

    /// <summary>
    /// Parameterized SQL Recursive CTE demonstrating relational DB fluency for Where-Used queries.
    /// </summary>
    public async Task<List<SqlWhereUsedRow>> GetWhereUsedRecursiveSqlAsync(int partId, CancellationToken ct = default)
    {
        var exists = await _db.Parts.AnyAsync(p => p.Id == partId, ct);
        if (!exists)
            throw new NotFoundException($"Part with ID {partId} was not found.");

        const string sql = """
            WITH RECURSIVE WhereUsedCte(ParentPartId, Depth, PathQty) AS (
                SELECT b.ParentPartId, 1, b.Quantity
                FROM BomEdges b
                WHERE b.ChildPartId = {0}
                UNION ALL
                SELECT b.ParentPartId, w.Depth + 1, w.PathQty * b.Quantity
                FROM BomEdges b
                INNER JOIN WhereUsedCte w ON b.ChildPartId = w.ParentPartId
                WHERE w.Depth < 15
            )
            SELECT
                p.Id AS AssemblyPartId,
                p.PartNumber AS PartNumber,
                p.Name AS Name,
                MIN(w.Depth) AS Depth,
                SUM(w.PathQty) AS PathQty
            FROM WhereUsedCte w
            INNER JOIN Parts p ON p.Id = w.ParentPartId
            GROUP BY p.Id, p.PartNumber, p.Name
            ORDER BY Depth, p.PartNumber
            """;

        return await _db.Database
            .SqlQueryRaw<SqlWhereUsedRow>(sql, partId)
            .ToListAsync(ct);
    }

    private static PartSummaryDto MapSummary(
        Part p,
        IReadOnlyDictionary<int, Part> partsById,
        IReadOnlyCollection<BomEdge> edges)
    {
        var state = PartLifecycleContext.GetState(p.Status);
        var rollup = BomGraphEngine.ComputeRollup(p.Id, partsById, edges);

        return new PartSummaryDto(
            Id: p.Id,
            PartNumber: p.PartNumber,
            Name: p.Name,
            Description: p.Description,
            Type: p.Type,
            CurrentRevision: p.CurrentRevision,
            Status: p.Status,
            DirectUnitCost: p.UnitCost,
            RollupUnitCost: rollup.TotalUnitCost,
            DirectWeightKg: p.WeightKg,
            RollupWeightKg: rollup.TotalWeightKg,
            UnitOfMeasure: p.UnitOfMeasure,
            CanEditDirectly: state.CanEditDirectly,
            CanModifyBom: state.CanModifyBom,
            CanDelete: state.CanDelete,
            AllowedTransitions: state.AllowedTransitions,
            UpdatedAtUtc: p.UpdatedAtUtc);
    }
}

public sealed class BomService
{
    private readonly IPlmRepository _repo;

    public BomService(IPlmRepository repo)
    {
        _repo = repo;
    }

    public async Task<List<BomEdgeDto>> GetAllEdgesAsync(CancellationToken ct = default)
    {
        var parts = (await _repo.GetAllPartsAsync(ct)).ToDictionary(p => p.Id);
        var edges = await _repo.GetAllBomEdgesAsync(ct);

        return edges
            .Select(e => new BomEdgeDto(
                e.Id,
                e.ParentPartId,
                parts.GetValueOrDefault(e.ParentPartId)?.PartNumber ?? "?",
                e.ChildPartId,
                parts.GetValueOrDefault(e.ChildPartId)?.PartNumber ?? "?",
                parts.GetValueOrDefault(e.ChildPartId)?.Name ?? "?",
                e.Quantity,
                e.ReferenceNote))
            .OrderBy(e => e.ParentPartNumber)
            .ThenBy(e => e.ChildPartNumber)
            .ToList();
    }

    public async Task<BomGraphEngine.BomTreeNode> GetBomTreeAsync(int rootPartId, CancellationToken ct = default)
    {
        var partsById = (await _repo.GetAllPartsAsync(ct)).ToDictionary(p => p.Id);
        if (!partsById.ContainsKey(rootPartId))
            throw new NotFoundException($"Root part ID {rootPartId} was not found.");

        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return BomGraphEngine.BuildBomTree(rootPartId, partsById, edges);
    }

    public async Task<BomGraphEngine.RollupResult> GetRollupAsync(int rootPartId, CancellationToken ct = default)
    {
        var partsById = (await _repo.GetAllPartsAsync(ct)).ToDictionary(p => p.Id);
        if (!partsById.ContainsKey(rootPartId))
            throw new NotFoundException($"Part ID {rootPartId} was not found.");

        var edges = await _repo.GetAllBomEdgesAsync(ct);
        return BomGraphEngine.ComputeRollup(rootPartId, partsById, edges);
    }

    public async Task<BomEdgeDto> AddEdgeAsync(AddBomEdgeRequest req, CancellationToken ct = default)
    {
        var parent = await _repo.GetPartByIdAsync(req.ParentPartId, ct: ct)
            ?? throw new NotFoundException($"Parent part ID {req.ParentPartId} was not found.");
        var child = await _repo.GetPartByIdAsync(req.ChildPartId, ct: ct)
            ?? throw new NotFoundException($"Child part ID {req.ChildPartId} was not found.");

        if (parent.Status == LifecycleStatus.Obsolete || child.Status == LifecycleStatus.Obsolete)
        {
            throw new ConflictException("Obsolete parts cannot be linked into an active BOM.");
        }

        var existing = await _repo.GetBomEdgeAsync(req.ParentPartId, req.ChildPartId, ct);
        if (existing != null)
        {
            throw new ConflictException(
                $"BOM link '{parent.PartNumber} → {child.PartNumber}' already exists (Qty: {existing.Quantity}).");
        }

        // Core DSA Highlight: 3-Color DFS Cycle Detection
        var allEdges = await _repo.GetAllBomEdgesAsync(ct);
        var (hasCycle, cyclePath) = BomGraphEngine.WouldCreateCycle(allEdges, req.ParentPartId, req.ChildPartId);
        if (hasCycle)
        {
            var partsMap = (await _repo.GetAllPartsAsync(ct)).ToDictionary(p => p.Id);
            var readablePath = string.Join(" → ", cyclePath.Select(id =>
                partsMap.TryGetValue(id, out var p) ? p.PartNumber : $"#{id}"));

            throw new CycleDetectedException(
                $"Circular BOM dependency blocked! Adding {parent.PartNumber} → {child.PartNumber} would create a cycle: {readablePath}",
                cyclePath);
        }

        var edge = new BomEdge
        {
            ParentPartId = req.ParentPartId,
            ChildPartId = req.ChildPartId,
            Quantity = req.Quantity,
            ReferenceNote = (req.ReferenceNote ?? string.Empty).Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        await _repo.AddBomEdgeAsync(edge, ct);
        await _repo.SaveChangesAsync(ct);

        var actor = string.IsNullOrWhiteSpace(req.PerformedBy) ? "Engineer" : req.PerformedBy.Trim();
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "BOM",
            EntityId = edge.Id,
            EntityCode = $"{parent.PartNumber}->{child.PartNumber}",
            Action = "BOM_LINK_ADDED",
            Details = $"Linked {child.PartNumber} (x{req.Quantity}) under {parent.PartNumber}. Cycle check passed (DAG valid).",
            PerformedBy = actor,
            TimestampUtc = DateTime.UtcNow
        }, ct);
        await _repo.SaveChangesAsync(ct);

        return new BomEdgeDto(edge.Id, parent.Id, parent.PartNumber, child.Id, child.PartNumber,
            child.Name, edge.Quantity, edge.ReferenceNote);
    }

    public async Task RemoveEdgeAsync(int edgeId, CancellationToken ct = default)
    {
        var edge = await _repo.GetBomEdgeByIdAsync(edgeId, ct)
            ?? throw new NotFoundException($"BOM link ID {edgeId} was not found.");

        var parts = (await _repo.GetAllPartsAsync(ct)).ToDictionary(p => p.Id);
        var pCode = parts.GetValueOrDefault(edge.ParentPartId)?.PartNumber ?? $"#{edge.ParentPartId}";
        var cCode = parts.GetValueOrDefault(edge.ChildPartId)?.PartNumber ?? $"#{edge.ChildPartId}";

        _repo.RemoveBomEdge(edge);
        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "BOM",
            EntityId = edgeId,
            EntityCode = $"{pCode}->{cCode}",
            Action = "BOM_LINK_REMOVED",
            Details = $"Removed BOM link {pCode} → {cCode} (was Qty {edge.Quantity}).",
            PerformedBy = "Engineer",
            TimestampUtc = DateTime.UtcNow
        }, ct);

        await _repo.SaveChangesAsync(ct);
    }
}

public sealed class ChangeRequestService
{
    private readonly IPlmRepository _repo;
    private readonly PlmDbContext _db;

    public ChangeRequestService(IPlmRepository repo, PlmDbContext db)
    {
        _repo = repo;
        _db = db;
    }

    public async Task<List<ChangeRequestResponseDto>> GetAllAsync(CancellationToken ct = default)
    {
        var items = await _repo.GetAllChangeRequestsAsync(ct);
        return items.Select(MapDto).ToList();
    }

    public async Task<ChangeRequestResponseDto> CreateAsync(CreateChangeRequestDto req, CancellationToken ct = default)
    {
        var part = await _repo.GetPartByIdAsync(req.PartId, ct: ct)
            ?? throw new NotFoundException($"Part with ID {req.PartId} was not found.");

        if (part.Status == LifecycleStatus.Obsolete)
            throw new ConflictException($"Cannot open an ECR against Obsolete part '{part.PartNumber}'.");

        var seq = await _repo.GetNextEcrSequenceAsync(ct);
        var ecr = new ChangeRequest
        {
            EcrNumber = $"ECR-{DateTime.UtcNow.Year}-{seq:D3}",
            PartId = part.Id,
            Part = part,
            Title = req.Title.Trim(),
            Reason = req.Reason.Trim(),
            RequestedBy = req.RequestedBy.Trim(),
            Priority = req.Priority,
            Status = ChangeRequestStatus.Pending,
            ProposedName = string.IsNullOrWhiteSpace(req.ProposedName) ? null : req.ProposedName.Trim(),
            ProposedDescription = string.IsNullOrWhiteSpace(req.ProposedDescription) ? null : req.ProposedDescription.Trim(),
            ProposedUnitCost = req.ProposedUnitCost.HasValue ? Math.Round(req.ProposedUnitCost.Value, 2) : null,
            ProposedWeightKg = req.ProposedWeightKg.HasValue ? Math.Round(req.ProposedWeightKg.Value, 4) : null,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _repo.AddChangeRequestAsync(ecr, ct);
        await _repo.SaveChangesAsync(ct);

        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "ECR",
            EntityId = ecr.Id,
            EntityCode = ecr.EcrNumber,
            Action = "ECR_SUBMITTED",
            Details = $"Submitted {ecr.Priority} ECR on {part.PartNumber} ({part.CurrentRevision}): {ecr.Title}.",
            PerformedBy = ecr.RequestedBy,
            TimestampUtc = DateTime.UtcNow
        }, ct);
        await _repo.SaveChangesAsync(ct);

        return MapDto(ecr);
    }

    /// <summary>
    /// Approves an ECR inside an ACID database transaction (on relational DBs):
    /// updates ECR state, applies proposed changes, bumps Part revision (v1.0 -> v1.1),
    /// writes immutable PartRevision snapshot, and appends AuditLog entry.
    /// </summary>
    public async Task<ChangeRequestResponseDto> ApproveAsync(
        int ecrId,
        ReviewChangeRequestDto req,
        CancellationToken ct = default)
    {
        var ecr = await _repo.GetChangeRequestByIdAsync(ecrId, ct)
            ?? throw new NotFoundException($"Change Request ID {ecrId} was not found.");

        if (ecr.Status != ChangeRequestStatus.Pending)
            throw new ConflictException($"ECR '{ecr.EcrNumber}' is already '{ecr.Status}' and cannot be approved again.");

        var part = ecr.Part;
        var nextRev = PartLifecycleContext.BumpRevision(part.CurrentRevision);
        var now = DateTime.UtcNow;

        await using var tx = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(ct)
            : null;

        try
        {
            if (ecr.ProposedName != null) part.Name = ecr.ProposedName;
            if (ecr.ProposedDescription != null) part.Description = ecr.ProposedDescription;
            if (ecr.ProposedUnitCost.HasValue) part.UnitCost = ecr.ProposedUnitCost.Value;
            if (ecr.ProposedWeightKg.HasValue) part.WeightKg = ecr.ProposedWeightKg.Value;

            part.CurrentRevision = nextRev;
            part.UpdatedAtUtc = now;

            _db.PartRevisions.Add(new PartRevision
            {
                PartId = part.Id,
                RevisionCode = nextRev,
                NameSnapshot = part.Name,
                DescriptionSnapshot = part.Description,
                UnitCostSnapshot = part.UnitCost,
                WeightKgSnapshot = part.WeightKg,
                ChangeSummary = $"{ecr.EcrNumber}: {ecr.Title}",
                Author = req.Reviewer.Trim(),
                CreatedAtUtc = now
            });

            ecr.Status = ChangeRequestStatus.Approved;
            ecr.Reviewer = req.Reviewer.Trim();
            ecr.ReviewNotes = (req.ReviewNotes ?? "Approved for release").Trim();
            ecr.ResultingRevision = nextRev;
            ecr.ReviewedAtUtc = now;

            await _repo.AddAuditLogAsync(new AuditLog
            {
                EntityType = "ECR",
                EntityId = ecr.Id,
                EntityCode = ecr.EcrNumber,
                Action = "ECR_APPROVED",
                Details = $"Approved {ecr.EcrNumber} → bumped {part.PartNumber} to {nextRev} (New cost: ₹{part.UnitCost:N2}).",
                PerformedBy = ecr.Reviewer,
                TimestampUtc = now
            }, ct);

            await _repo.SaveChangesAsync(ct);

            if (tx != null)
                await tx.CommitAsync(ct);
        }
        catch
        {
            if (tx != null)
                await tx.RollbackAsync(ct);
            throw;
        }

        return MapDto(ecr);
    }

    public async Task<ChangeRequestResponseDto> RejectAsync(
        int ecrId,
        ReviewChangeRequestDto req,
        CancellationToken ct = default)
    {
        var ecr = await _repo.GetChangeRequestByIdAsync(ecrId, ct)
            ?? throw new NotFoundException($"Change Request ID {ecrId} was not found.");

        if (ecr.Status != ChangeRequestStatus.Pending)
            throw new ConflictException($"ECR '{ecr.EcrNumber}' is already '{ecr.Status}'.");

        var now = DateTime.UtcNow;
        ecr.Status = ChangeRequestStatus.Rejected;
        ecr.Reviewer = req.Reviewer.Trim();
        ecr.ReviewNotes = (req.ReviewNotes ?? "Rejected during engineering review").Trim();
        ecr.ReviewedAtUtc = now;

        await _repo.AddAuditLogAsync(new AuditLog
        {
            EntityType = "ECR",
            EntityId = ecr.Id,
            EntityCode = ecr.EcrNumber,
            Action = "ECR_REJECTED",
            Details = $"Rejected {ecr.EcrNumber} on {ecr.Part.PartNumber}. Reason: {ecr.ReviewNotes}",
            PerformedBy = ecr.Reviewer,
            TimestampUtc = now
        }, ct);

        await _repo.SaveChangesAsync(ct);
        return MapDto(ecr);
    }

    private static ChangeRequestResponseDto MapDto(ChangeRequest c) => new(
        c.Id,
        c.EcrNumber,
        c.PartId,
        c.Part.PartNumber,
        c.Part.Name,
        c.Part.CurrentRevision,
        c.Part.Status,
        c.Title,
        c.Reason,
        c.RequestedBy,
        c.Priority,
        c.Status,
        c.ProposedName,
        c.ProposedDescription,
        c.ProposedUnitCost,
        c.ProposedWeightKg,
        c.Reviewer,
        c.ReviewNotes,
        c.ResultingRevision,
        c.CreatedAtUtc,
        c.ReviewedAtUtc);
}
