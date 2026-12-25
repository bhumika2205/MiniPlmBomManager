using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Algorithms;

/// <summary>
/// Pure Data Structures &amp; Algorithms (DSA) engine for Bill of Materials (BOM) DAG operations.
/// Kept free of EF Core / HTTP concerns so it is deterministic and easily unit-tested.
/// </summary>
public static class BomGraphEngine
{
    public sealed record BomTreeNode(
        int PartId,
        string PartNumber,
        string Name,
        PartType Type,
        string Revision,
        LifecycleStatus Status,
        int QuantityPerParent,
        int CumulativeQuantity,
        int Level,
        decimal DirectUnitCost,
        decimal RollupUnitCost,
        decimal ExtendedCost,
        decimal DirectWeightKg,
        decimal RollupWeightKg,
        string ReferenceNote,
        List<BomTreeNode> Children);

    public sealed record RollupResult(
        decimal TotalUnitCost,
        decimal TotalWeightKg,
        int UniqueComponentCount,
        int TotalLineItems,
        int MaxDepth);

    public sealed record WhereUsedEntry(
        int AssemblyPartId,
        string PartNumber,
        string Name,
        PartType Type,
        LifecycleStatus Status,
        int DistanceLevel,
        int CumulativeQuantityNeeded);

    public sealed record ChangeImpactReport(
        int PartId,
        string PartNumber,
        string Name,
        int DirectParentsCount,
        int TotalAffectedAssemblies,
        int AffectedReleasedCount,
        decimal AffectedCostExposure,
        int RiskScore,
        string RiskLevel,
        IReadOnlyList<WhereUsedEntry> AffectedAssemblies,
        string Summary);

    private enum VisitColor { Unvisited = 0, Visiting = 1, Visited = 2 }

    /// <summary>
    /// Detects whether adding edge (parentId -> childId) introduces a cycle in the BOM DAG.
    /// Time: O(V + E), Space: O(V).
    /// Returns (HasCycle, CyclePathOfPartIds).
    /// </summary>
    public static (bool HasCycle, List<int> CyclePath) WouldCreateCycle(
        IReadOnlyCollection<BomEdge> existingEdges,
        int parentId,
        int childId)
    {
        if (parentId == childId)
        {
            return (true, new List<int> { parentId, childId });
        }

        // Build adjacency list including the proposed edge
        var adjacency = BuildAdjacencyList(existingEdges);
        if (!adjacency.TryGetValue(parentId, out var list))
        {
            list = new List<(int ChildId, int Quantity, string Note)>();
            adjacency[parentId] = list;
        }
        list.Add((childId, 1, string.Empty));

        // 3-Color DFS starting from childId looking for any path back to parentId
        var color = new Dictionary<int, VisitColor>();
        var stack = new List<int> { parentId };

        bool Dfs(int current)
        {
            color[current] = VisitColor.Visiting;
            stack.Add(current);

            if (adjacency.TryGetValue(current, out var children))
            {
                foreach (var (next, _, _) in children)
                {
                    if (next == parentId)
                    {
                        stack.Add(parentId);
                        return true;
                    }

                    var nextColor = color.GetValueOrDefault(next, VisitColor.Unvisited);
                    if (nextColor == VisitColor.Unvisited && Dfs(next))
                    {
                        return true;
                    }
                }
            }

            stack.RemoveAt(stack.Count - 1);
            color[current] = VisitColor.Visited;
            return false;
        }

        return Dfs(childId)
            ? (true, stack)
            : (false, new List<int>());
    }

    /// <summary>
    /// Memoized DFS (Dynamic Programming) computing rolled-up cost and weight for a part.
    /// Properly handles Diamond DAGs (shared sub-assemblies) in O(V + E) time.
    /// </summary>
    public static RollupResult ComputeRollup(
        int rootPartId,
        IReadOnlyDictionary<int, Part> partsById,
        IReadOnlyCollection<BomEdge> edges)
    {
        var adjacency = BuildAdjacencyList(edges);
        var costMemo = new Dictionary<int, decimal>();
        var weightMemo = new Dictionary<int, decimal>();
        var uniqueDescendants = new HashSet<int>();
        var totalLineItems = 0;
        var maxDepth = 0;

        (decimal Cost, decimal Weight) Dfs(int partId, int depth, HashSet<int> pathGuard)
        {
            if (depth > maxDepth) maxDepth = depth;
            if (!partsById.TryGetValue(partId, out var part))
                return (0m, 0m);

            if (!pathGuard.Add(partId))
                throw new InvalidOperationException($"Existing BOM data contains a cycle involving part ID {partId}.");

            if (costMemo.TryGetValue(partId, out var cachedCost) &&
                weightMemo.TryGetValue(partId, out var cachedWeight))
            {
                pathGuard.Remove(partId);
                return (cachedCost, cachedWeight);
            }

            decimal totalCost = part.UnitCost;
            decimal totalWeight = part.WeightKg;

            if (adjacency.TryGetValue(partId, out var children))
            {
                foreach (var (childId, qty, _) in children)
                {
                    uniqueDescendants.Add(childId);
                    totalLineItems++;
                    var childRollup = Dfs(childId, depth + 1, pathGuard);
                    totalCost += childRollup.Cost * qty;
                    totalWeight += childRollup.Weight * qty;
                }
            }

            pathGuard.Remove(partId);
            costMemo[partId] = Math.Round(totalCost, 2);
            weightMemo[partId] = Math.Round(totalWeight, 4);
            return (costMemo[partId], weightMemo[partId]);
        }

        // Also count total line items on full traversal for accurate summary
        var rootResult = Dfs(rootPartId, 0, new HashSet<int>());

        return new RollupResult(
            TotalUnitCost: rootResult.Cost,
            TotalWeightKg: rootResult.Weight,
            UniqueComponentCount: uniqueDescendants.Count,
            TotalLineItems: totalLineItems,
            MaxDepth: maxDepth);
    }

    /// <summary>
    /// Builds the full exploded multi-level BOM tree for visualization and export.
    /// Uses memoized roll-up values per node.
    /// </summary>
    public static BomTreeNode BuildBomTree(
        int rootPartId,
        IReadOnlyDictionary<int, Part> partsById,
        IReadOnlyCollection<BomEdge> edges)
    {
        var adjacency = BuildAdjacencyList(edges);
        var costMemo = new Dictionary<int, decimal>();
        var weightMemo = new Dictionary<int, decimal>();

        (decimal Cost, decimal Weight) GetRollup(int id)
        {
            if (costMemo.TryGetValue(id, out var c) && weightMemo.TryGetValue(id, out var w))
                return (c, w);

            var part = partsById[id];
            decimal cost = part.UnitCost;
            decimal weight = part.WeightKg;

            if (adjacency.TryGetValue(id, out var children))
            {
                foreach (var (childId, qty, _) in children)
                {
                    if (!partsById.ContainsKey(childId)) continue;
                    var childVal = GetRollup(childId);
                    cost += childVal.Cost * qty;
                    weight += childVal.Weight * qty;
                }
            }

            costMemo[id] = Math.Round(cost, 2);
            weightMemo[id] = Math.Round(weight, 4);
            return (costMemo[id], weightMemo[id]);
        }

        BomTreeNode BuildNode(int partId, int qtyPerParent, int cumulativeQty, int level, string note, HashSet<int> path)
        {
            var part = partsById[partId];
            var (rollupCost, rollupWeight) = GetRollup(partId);
            var childNodes = new List<BomTreeNode>();

            if (path.Add(partId))
            {
                if (adjacency.TryGetValue(partId, out var children))
                {
                    foreach (var (childId, qty, refNote) in children.OrderBy(c => partsById.GetValueOrDefault(c.ChildId)?.PartNumber))
                    {
                        if (!partsById.ContainsKey(childId)) continue;
                        childNodes.Add(BuildNode(
                            childId,
                            qty,
                            cumulativeQty * qty,
                            level + 1,
                            refNote,
                            path));
                    }
                }
                path.Remove(partId);
            }

            return new BomTreeNode(
                PartId: part.Id,
                PartNumber: part.PartNumber,
                Name: part.Name,
                Type: part.Type,
                Revision: part.CurrentRevision,
                Status: part.Status,
                QuantityPerParent: qtyPerParent,
                CumulativeQuantity: cumulativeQty,
                Level: level,
                DirectUnitCost: part.UnitCost,
                RollupUnitCost: rollupCost,
                ExtendedCost: Math.Round(rollupCost * qtyPerParent, 2),
                DirectWeightKg: part.WeightKg,
                RollupWeightKg: rollupWeight,
                ReferenceNote: note,
                Children: childNodes);
        }

        return BuildNode(rootPartId, 1, 1, 0, "Root Assembly", new HashSet<int>());
    }

    /// <summary>
    /// Reverse-adjacency BFS implementing "Where-Used" traceability.
    /// Finds every ancestor assembly that directly or indirectly depends on childPartId.
    /// Time: O(V + E).
    /// </summary>
    public static List<WhereUsedEntry> FindWhereUsed(
        int targetPartId,
        IReadOnlyDictionary<int, Part> partsById,
        IReadOnlyCollection<BomEdge> edges)
    {
        var reverseAdj = new Dictionary<int, List<(int ParentId, int Quantity)>>();
        foreach (var edge in edges)
        {
            if (!reverseAdj.TryGetValue(edge.ChildPartId, out var parents))
            {
                parents = new List<(int, int)>();
                reverseAdj[edge.ChildPartId] = parents;
            }
            parents.Add((edge.ParentPartId, edge.Quantity));
        }

        var bestLevel = new Dictionary<int, int>();
        var queue = new Queue<(int PartId, int Level)>();
        queue.Enqueue((targetPartId, 0));

        // 1. Reverse-adjacency BFS to find all reachable ancestor assemblies & shortest depth
        while (queue.Count > 0)
        {
            var (currentId, level) = queue.Dequeue();
            if (!reverseAdj.TryGetValue(currentId, out var parents)) continue;

            foreach (var (parentId, _) in parents)
            {
                if (parentId == targetPartId) continue;
                if (!bestLevel.ContainsKey(parentId))
                {
                    bestLevel[parentId] = level + 1;
                    queue.Enqueue((parentId, level + 1));
                }
            }
        }

        // 2. Memoized forward count: exact total units of targetPartId required per ancestor
        var forwardAdj = BuildAdjacencyList(edges);
        var qtyMemo = new Dictionary<int, int>();
        int CountUnitsNeeded(int ancestorId, HashSet<int> guard)
        {
            if (ancestorId == targetPartId) return 1;
            if (qtyMemo.TryGetValue(ancestorId, out var cached)) return cached;
            if (!guard.Add(ancestorId)) return 0;

            int sum = 0;
            if (forwardAdj.TryGetValue(ancestorId, out var children))
            {
                foreach (var (childId, qty, _) in children)
                {
                    sum += qty * CountUnitsNeeded(childId, guard);
                }
            }

            guard.Remove(ancestorId);
            qtyMemo[ancestorId] = sum;
            return sum;
        }

        return bestLevel
            .Where(kv => partsById.ContainsKey(kv.Key))
            .Select(kv =>
            {
                var p = partsById[kv.Key];
                return new WhereUsedEntry(
                    AssemblyPartId: p.Id,
                    PartNumber: p.PartNumber,
                    Name: p.Name,
                    Type: p.Type,
                    Status: p.Status,
                    DistanceLevel: kv.Value,
                    CumulativeQuantityNeeded: CountUnitsNeeded(kv.Key, new HashSet<int>()));
            })
            .OrderBy(x => x.DistanceLevel)
            .ThenBy(x => x.PartNumber)
            .ToList();
    }

    /// <summary>
    /// Computes an engineering Change Impact Risk Score (0-100) using downstream traceability,
    /// released-state sensitivity, and rolled-up cost exposure.
    /// </summary>
    public static ChangeImpactReport AnalyzeChangeImpact(
        int targetPartId,
        IReadOnlyDictionary<int, Part> partsById,
        IReadOnlyCollection<BomEdge> edges)
    {
        var part = partsById[targetPartId];
        var whereUsed = FindWhereUsed(targetPartId, partsById, edges);
        var directParents = whereUsed.Count(w => w.DistanceLevel == 1);
        var releasedAffected = whereUsed.Count(w => w.Status == LifecycleStatus.Released);

        // Estimate affected value based on top-level/parent assembly rolled-up cost
        decimal costExposure = 0m;
        foreach (var entry in whereUsed)
        {
            var rollup = ComputeRollup(entry.AssemblyPartId, partsById, edges);
            costExposure += rollup.TotalUnitCost;
        }
        costExposure = Math.Round(costExposure, 2);

        // Weighted heuristic score capped at 100
        int score = 0;
        if (part.Status == LifecycleStatus.Released) score += 25;
        else if (part.Status == LifecycleStatus.InReview) score += 12;

        score += Math.Min(30, whereUsed.Count * 10);
        score += Math.Min(25, releasedAffected * 12);
        score += costExposure switch
        {
            >= 50000m => 20,
            >= 15000m => 14,
            >= 5000m => 8,
            > 0m => 4,
            _ => 0
        };
        score = Math.Clamp(score, 0, 100);

        var riskLevel = score switch
        {
            >= 70 => "Critical",
            >= 45 => "High",
            >= 20 => "Medium",
            _ => "Low"
        };

        var summary = whereUsed.Count == 0
            ? $"Standalone part ({part.Status}). Modifying it does not cascade into parent assemblies."
            : $"Modifying {part.PartNumber} impacts {whereUsed.Count} parent assembly(ies) ({releasedAffected} Released) with total value exposure of ₹{costExposure:N2}.";

        return new ChangeImpactReport(
            PartId: part.Id,
            PartNumber: part.PartNumber,
            Name: part.Name,
            DirectParentsCount: directParents,
            TotalAffectedAssemblies: whereUsed.Count,
            AffectedReleasedCount: releasedAffected,
            AffectedCostExposure: costExposure,
            RiskScore: score,
            RiskLevel: riskLevel,
            AffectedAssemblies: whereUsed,
            Summary: summary);
    }

    private static Dictionary<int, List<(int ChildId, int Quantity, string Note)>> BuildAdjacencyList(
        IReadOnlyCollection<BomEdge> edges)
    {
        var adj = new Dictionary<int, List<(int, int, string)>>();
        foreach (var edge in edges)
        {
            if (!adj.TryGetValue(edge.ParentPartId, out var list))
            {
                list = new List<(int, int, string)>();
                adj[edge.ParentPartId] = list;
            }
            list.Add((edge.ChildPartId, edge.Quantity, edge.ReferenceNote));
        }
        return adj;
    }
}
