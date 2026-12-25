using Microsoft.AspNetCore.Mvc;
using MiniPlm.Api.Algorithms;
using MiniPlm.Api.Services;

namespace MiniPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class BomController : ControllerBase
{
    private readonly BomService _bom;

    public BomController(BomService bom)
    {
        _bom = bom;
    }

    /// <summary>Lists all direct parent → child BOM links.</summary>
    [HttpGet("edges")]
    public async Task<ActionResult<List<BomEdgeDto>>> GetEdges(CancellationToken ct) =>
        Ok(await _bom.GetAllEdgesAsync(ct));

    /// <summary>Explodes the full multi-level BOM tree for a given root assembly.</summary>
    [HttpGet("tree/{rootPartId:int}")]
    public async Task<ActionResult<BomGraphEngine.BomTreeNode>> GetTree(int rootPartId, CancellationToken ct) =>
        Ok(await _bom.GetBomTreeAsync(rootPartId, ct));

    /// <summary>Computes memoized cost and weight roll-up across the entire sub-assembly DAG.</summary>
    [HttpGet("rollup/{rootPartId:int}")]
    public async Task<ActionResult<BomGraphEngine.RollupResult>> GetRollup(int rootPartId, CancellationToken ct) =>
        Ok(await _bom.GetRollupAsync(rootPartId, ct));

    /// <summary>Adds a parent → child BOM edge after running 3-Color DFS cycle detection.</summary>
    [HttpPost("edges")]
    public async Task<ActionResult<BomEdgeDto>> AddEdge([FromBody] AddBomEdgeRequest req, CancellationToken ct)
    {
        var edge = await _bom.AddEdgeAsync(req, ct);
        return Created($"/api/bom/edges/{edge.Id}", edge);
    }

    /// <summary>Removes a BOM edge by ID.</summary>
    [HttpDelete("edges/{edgeId:int}")]
    public async Task<IActionResult> RemoveEdge(int edgeId, CancellationToken ct)
    {
        await _bom.RemoveEdgeAsync(edgeId, ct);
        return NoContent();
    }
}
