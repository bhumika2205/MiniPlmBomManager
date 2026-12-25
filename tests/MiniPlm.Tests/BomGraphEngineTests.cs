using MiniPlm.Api.Algorithms;
using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Domain.Enums;
using Xunit;

namespace MiniPlm.Tests;

public class BomGraphEngineTests
{
    private static Part MakePart(int id, string code, string name, decimal cost, decimal weight = 1m,
        LifecycleStatus status = LifecycleStatus.InDesign, PartType type = PartType.Component) =>
        new()
        {
            Id = id,
            PartNumber = code,
            Name = name,
            UnitCost = cost,
            WeightKg = weight,
            Status = status,
            Type = type
        };

    [Fact]
    public void WouldCreateCycle_SelfLoop_ReturnsTrue()
    {
        var edges = new List<BomEdge>();
        var (hasCycle, path) = BomGraphEngine.WouldCreateCycle(edges, parentId: 1, childId: 1);

        Assert.True(hasCycle);
        Assert.Equal(new[] { 1, 1 }, path);
    }

    [Fact]
    public void WouldCreateCycle_IndirectThreeNodeCycle_ReturnsTrueWithPath()
    {
        // 1 -> 2 -> 3 exists; adding 3 -> 1 must fail
        var edges = new List<BomEdge>
        {
            new() { ParentPartId = 1, ChildPartId = 2, Quantity = 1 },
            new() { ParentPartId = 2, ChildPartId = 3, Quantity = 1 }
        };

        var (hasCycle, path) = BomGraphEngine.WouldCreateCycle(edges, parentId: 3, childId: 1);

        Assert.True(hasCycle);
        Assert.Equal(3, path.First());
        Assert.Equal(3, path.Last());
        Assert.Contains(1, path);
        Assert.Contains(2, path);
    }

    [Fact]
    public void WouldCreateCycle_DiamondDag_IsAllowed()
    {
        // A -> B, A -> C, B -> Bolt; adding C -> Bolt forms a valid Diamond DAG, NOT a cycle
        var edges = new List<BomEdge>
        {
            new() { ParentPartId = 1, ChildPartId = 2, Quantity = 1 },
            new() { ParentPartId = 1, ChildPartId = 3, Quantity = 1 },
            new() { ParentPartId = 2, ChildPartId = 4, Quantity = 4 }
        };

        var (hasCycle, path) = BomGraphEngine.WouldCreateCycle(edges, parentId: 3, childId: 4);

        Assert.False(hasCycle);
        Assert.Empty(path);
    }

    [Fact]
    public void ComputeRollup_DiamondDag_CalculatesExactCostAndWeight()
    {
        // Root(100, 1kg) -> B(50, 2kg) x1 + C(30, 1kg) x2
        // B -> Bolt(10, 0.5kg) x4
        // C -> Bolt(10, 0.5kg) x3
        // Expected B = 50 + 40 = 90 cost, 2 + 2 = 4 kg
        // Expected C = 30 + 30 = 60 cost, 1 + 1.5 = 2.5 kg
        // Expected Root = 100 + 90 + (60 * 2) = 310 cost, 1 + 4 + (2.5 * 2) = 10 kg
        var parts = new[]
        {
            MakePart(1, "ASM-1", "Root", 100m, 1m, type: PartType.Assembly),
            MakePart(2, "ASM-2", "Sub B", 50m, 2m, type: PartType.Assembly),
            MakePart(3, "ASM-3", "Sub C", 30m, 1m, type: PartType.Assembly),
            MakePart(4, "CMP-4", "Shared Bolt", 10m, 0.5m)
        }.ToDictionary(p => p.Id);

        var edges = new List<BomEdge>
        {
            new() { ParentPartId = 1, ChildPartId = 2, Quantity = 1 },
            new() { ParentPartId = 1, ChildPartId = 3, Quantity = 2 },
            new() { ParentPartId = 2, ChildPartId = 4, Quantity = 4 },
            new() { ParentPartId = 3, ChildPartId = 4, Quantity = 3 }
        };

        var rollup = BomGraphEngine.ComputeRollup(1, parts, edges);

        Assert.Equal(310m, rollup.TotalUnitCost);
        Assert.Equal(10m, rollup.TotalWeightKg);
        Assert.Equal(3, rollup.UniqueComponentCount);
        Assert.Equal(2, rollup.MaxDepth);
    }

    [Fact]
    public void FindWhereUsed_DiamondDag_SumsExactCumulativeQuantities()
    {
        var parts = new[]
        {
            MakePart(1, "ASM-1", "Root", 100m, status: LifecycleStatus.Released, type: PartType.Assembly),
            MakePart(2, "ASM-2", "Sub B", 50m, status: LifecycleStatus.Released, type: PartType.Assembly),
            MakePart(3, "ASM-3", "Sub C", 30m, status: LifecycleStatus.InDesign, type: PartType.Assembly),
            MakePart(4, "CMP-4", "Shared Bolt", 10m, status: LifecycleStatus.Released)
        }.ToDictionary(p => p.Id);

        var edges = new List<BomEdge>
        {
            new() { ParentPartId = 1, ChildPartId = 2, Quantity = 1 },
            new() { ParentPartId = 1, ChildPartId = 3, Quantity = 2 },
            new() { ParentPartId = 2, ChildPartId = 4, Quantity = 4 },
            new() { ParentPartId = 3, ChildPartId = 4, Quantity = 3 }
        };

        var used = BomGraphEngine.FindWhereUsed(4, parts, edges);

        Assert.Equal(3, used.Count);
        Assert.Equal(4, used.Single(u => u.AssemblyPartId == 2).CumulativeQuantityNeeded);
        Assert.Equal(3, used.Single(u => u.AssemblyPartId == 3).CumulativeQuantityNeeded);
        // Root needs (1 * 4) + (2 * 3) = 10 bolts total
        Assert.Equal(10, used.Single(u => u.AssemblyPartId == 1).CumulativeQuantityNeeded);
    }

    [Fact]
    public void AnalyzeChangeImpact_ReleasedSharedPart_ReturnsHighOrCriticalRisk()
    {
        var parts = new[]
        {
            MakePart(1, "ASM-1", "EV Powertrain", 25000m, status: LifecycleStatus.Released, type: PartType.Assembly),
            MakePart(2, "ASM-2", "Battery Pack", 15000m, status: LifecycleStatus.Released, type: PartType.Assembly),
            MakePart(3, "CMP-3", "M8 Bolt", 200m, status: LifecycleStatus.Released)
        }.ToDictionary(p => p.Id);

        var edges = new List<BomEdge>
        {
            new() { ParentPartId = 1, ChildPartId = 2, Quantity = 1 },
            new() { ParentPartId = 2, ChildPartId = 3, Quantity = 10 }
        };

        var report = BomGraphEngine.AnalyzeChangeImpact(3, parts, edges);

        Assert.Equal(2, report.TotalAffectedAssemblies);
        Assert.Equal(2, report.AffectedReleasedCount);
        Assert.True(report.RiskScore >= 70, $"Expected Critical risk (>=70), got {report.RiskScore}");
        Assert.Equal("Critical", report.RiskLevel);
    }
}
