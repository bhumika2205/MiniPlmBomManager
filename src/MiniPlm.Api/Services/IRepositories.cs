using Microsoft.EntityFrameworkCore;
using MiniPlm.Api.Data;
using MiniPlm.Api.Domain.Entities;

namespace MiniPlm.Api.Services;

/// <summary>
/// Repository Pattern interface abstracting EF Core persistence for clean unit testing and SOLID compliance.
/// </summary>
public interface IPlmRepository
{
    Task<List<Part>> GetAllPartsAsync(CancellationToken ct = default);
    Task<Part?> GetPartByIdAsync(int id, bool includeRevisions = false, CancellationToken ct = default);
    Task<bool> PartNumberExistsAsync(string partNumber, CancellationToken ct = default);
    Task<int> GetNextPartSequenceAsync(CancellationToken ct = default);
    Task<List<BomEdge>> GetAllBomEdgesAsync(CancellationToken ct = default);
    Task<BomEdge?> GetBomEdgeAsync(int parentId, int childId, CancellationToken ct = default);
    Task<BomEdge?> GetBomEdgeByIdAsync(int edgeId, CancellationToken ct = default);
    Task AddPartAsync(Part part, CancellationToken ct = default);
    void RemovePart(Part part);
    Task AddBomEdgeAsync(BomEdge edge, CancellationToken ct = default);
    void RemoveBomEdge(BomEdge edge);
    Task<List<ChangeRequest>> GetAllChangeRequestsAsync(CancellationToken ct = default);
    Task<ChangeRequest?> GetChangeRequestByIdAsync(int id, CancellationToken ct = default);
    Task<int> GetNextEcrSequenceAsync(CancellationToken ct = default);
    Task AddChangeRequestAsync(ChangeRequest ecr, CancellationToken ct = default);
    Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default);
    Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public sealed class EfPlmRepository : IPlmRepository
{
    private readonly PlmDbContext _db;

    public EfPlmRepository(PlmDbContext db)
    {
        _db = db;
    }

    public Task<List<Part>> GetAllPartsAsync(CancellationToken ct = default) =>
        _db.Parts.AsNoTracking().OrderBy(p => p.PartNumber).ToListAsync(ct);

    public Task<Part?> GetPartByIdAsync(int id, bool includeRevisions = false, CancellationToken ct = default)
    {
        var query = _db.Parts.AsQueryable();
        if (includeRevisions)
        {
            query = query
                .Include(p => p.Revisions.OrderByDescending(r => r.CreatedAtUtc))
                .Include(p => p.ChildLinks)
                .Include(p => p.ParentLinks);
        }
        return query.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public Task<bool> PartNumberExistsAsync(string partNumber, CancellationToken ct = default) =>
        _db.Parts.AnyAsync(p => p.PartNumber == partNumber, ct);

    public async Task<int> GetNextPartSequenceAsync(CancellationToken ct = default) =>
        (await _db.Parts.CountAsync(ct)) + 1;

    public Task<List<BomEdge>> GetAllBomEdgesAsync(CancellationToken ct = default) =>
        _db.BomEdges.AsNoTracking().ToListAsync(ct);

    public Task<BomEdge?> GetBomEdgeAsync(int parentId, int childId, CancellationToken ct = default) =>
        _db.BomEdges.FirstOrDefaultAsync(e => e.ParentPartId == parentId && e.ChildPartId == childId, ct);

    public Task<BomEdge?> GetBomEdgeByIdAsync(int edgeId, CancellationToken ct = default) =>
        _db.BomEdges.FirstOrDefaultAsync(e => e.Id == edgeId, ct);

    public Task AddPartAsync(Part part, CancellationToken ct = default) =>
        _db.Parts.AddAsync(part, ct).AsTask();

    public void RemovePart(Part part) => _db.Parts.Remove(part);

    public Task AddBomEdgeAsync(BomEdge edge, CancellationToken ct = default) =>
        _db.BomEdges.AddAsync(edge, ct).AsTask();

    public void RemoveBomEdge(BomEdge edge) => _db.BomEdges.Remove(edge);

    public Task<List<ChangeRequest>> GetAllChangeRequestsAsync(CancellationToken ct = default) =>
        _db.ChangeRequests
            .AsNoTracking()
            .Include(c => c.Part)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<ChangeRequest?> GetChangeRequestByIdAsync(int id, CancellationToken ct = default) =>
        _db.ChangeRequests
            .Include(c => c.Part)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<int> GetNextEcrSequenceAsync(CancellationToken ct = default) =>
        (await _db.ChangeRequests.CountAsync(ct)) + 1;

    public Task AddChangeRequestAsync(ChangeRequest ecr, CancellationToken ct = default) =>
        _db.ChangeRequests.AddAsync(ecr, ct).AsTask();

    public Task AddAuditLogAsync(AuditLog log, CancellationToken ct = default) =>
        _db.AuditLogs.AddAsync(log, ct).AsTask();

    public Task<List<AuditLog>> GetAuditLogsAsync(int take = 100, CancellationToken ct = default) =>
        _db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}
