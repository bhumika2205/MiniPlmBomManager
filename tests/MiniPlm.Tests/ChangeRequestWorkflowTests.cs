using Microsoft.EntityFrameworkCore;
using MiniPlm.Api.Data;
using MiniPlm.Api.Domain;
using MiniPlm.Api.Domain.Enums;
using MiniPlm.Api.Domain.Patterns;
using MiniPlm.Api.Services;
using Xunit;

namespace MiniPlm.Tests;

public class ChangeRequestWorkflowTests
{
    private static (PlmDbContext Db, IPlmRepository Repo, PartService Parts, ChangeRequestService Ecrs, BomService Bom)
        CreateTestStack()
    {
        var options = new DbContextOptionsBuilder<PlmDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var db = new PlmDbContext(options);
        var repo = new EfPlmRepository(db);
        return (db, repo, new PartService(repo, db), new ChangeRequestService(repo, db), new BomService(repo));
    }

    [Fact]
    public async Task ApproveEcr_BumpsRevision_UpdatesCost_CreatesSnapshot_AndLogsAudit()
    {
        var (db, _, parts, ecrs, _) = CreateTestStack();
        await using var _ = db;

        var created = await parts.CreateAsync(new CreatePartRequest(
            Name: "BMS Controller",
            Description: "Original BMS",
            Type: PartType.Component,
            UnitCost: 7500m,
            WeightKg: 0.8m));

        // Transition InDesign -> InReview -> Released
        await parts.TransitionLifecycleAsync(created.Id, new TransitionLifecycleRequest(LifecycleStatus.InReview));
        await parts.TransitionLifecycleAsync(created.Id, new TransitionLifecycleRequest(LifecycleStatus.Released));

        // Direct edit must be blocked on Released part
        await Assert.ThrowsAsync<ConflictException>(() => parts.UpdateAsync(created.Id, new UpdatePartRequest(
            Name: "Hacked Name", Description: "Bypass", UnitCost: 100m, WeightKg: 0.1m)));

        // Submit ECR & approve
        var ecr = await ecrs.CreateAsync(new CreateChangeRequestDto(
            PartId: created.Id,
            Title: "Add thermal protection IC",
            Reason: "Higher ambient temperature margin",
            RequestedBy: "Bhumika",
            Priority: ChangePriority.High,
            ProposedUnitCost: 7950m));

        var approved = await ecrs.ApproveAsync(ecr.Id, new ReviewChangeRequestDto("Tech Lead", "Looks solid"));

        Assert.Equal(ChangeRequestStatus.Approved, approved.Status);
        Assert.Equal("v1.1", approved.ResultingRevision);

        var updatedDetail = await parts.GetByIdAsync(created.Id);
        Assert.Equal("v1.1", updatedDetail.Part.CurrentRevision);
        Assert.Equal(7950m, updatedDetail.Part.DirectUnitCost);
        Assert.Equal(2, updatedDetail.Revisions.Count); // v1.0 + v1.1 snapshots

        var audit = await db.AuditLogs.ToListAsync();
        Assert.Contains(audit, a => a.Action == "ECR_APPROVED" && a.EntityCode == ecr.EcrNumber);
    }

    [Fact]
    public async Task AddBomEdge_BlocksCycleWithCycleDetectedException()
    {
        var (db, _, parts, _, bom) = CreateTestStack();
        await using var _ = db;

        var a = await parts.CreateAsync(new CreatePartRequest("Assembly A", "", PartType.Assembly, 100m, 1m));
        var b = await parts.CreateAsync(new CreatePartRequest("Assembly B", "", PartType.Assembly, 50m, 0.5m));

        await bom.AddEdgeAsync(new AddBomEdgeRequest(a.Id, b.Id, 2));

        await Assert.ThrowsAsync<CycleDetectedException>(() =>
            bom.AddEdgeAsync(new AddBomEdgeRequest(b.Id, a.Id, 1)));
    }

    [Fact]
    public void PartFactory_AssignsExpectedPrefixByType()
    {
        var asm = PartFactory.Create("Gearbox", "", PartType.Assembly, 1000m, 10m, 1);
        var cmp = PartFactory.Create("Sensor", "", PartType.Component, 200m, 0.1m, 2);
        var raw = PartFactory.Create("Aluminum Sheet", "", PartType.RawMaterial, 50m, 5m, 3);

        Assert.StartsWith("ASM-", asm.PartNumber);
        Assert.StartsWith("CMP-", cmp.PartNumber);
        Assert.StartsWith("RAW-", raw.PartNumber);
    }
}
