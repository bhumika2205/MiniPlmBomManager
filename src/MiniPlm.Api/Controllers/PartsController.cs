using Microsoft.AspNetCore.Mvc;
using MiniPlm.Api.Algorithms;
using MiniPlm.Api.Domain.Enums;
using MiniPlm.Api.Services;

namespace MiniPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PartsController : ControllerBase
{
    private readonly PartService _parts;

    public PartsController(PartService parts)
    {
        _parts = parts;
    }

    /// <summary>Returns aggregate KPI stats for the PLM dashboard.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsDto>> GetStats(CancellationToken ct) =>
        Ok(await _parts.GetDashboardStatsAsync(ct));

    /// <summary>Lists all parts with optional search, lifecycle status, and type filters.</summary>
    [HttpGet]
    public async Task<ActionResult<List<PartSummaryDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] LifecycleStatus? status,
        [FromQuery] PartType? type,
        CancellationToken ct) =>
        Ok(await _parts.GetAllAsync(search, status, type, ct));

    /// <summary>Gets a part with full immutable revision history.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PartDetailDto>> GetById(int id, CancellationToken ct) =>
        Ok(await _parts.GetByIdAsync(id, ct));

    /// <summary>Creates a new part using the PartFactory pattern.</summary>
    [HttpPost]
    public async Task<ActionResult<PartSummaryDto>> Create([FromBody] CreatePartRequest req, CancellationToken ct)
    {
        var created = await _parts.CreateAsync(req, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an InDesign part. Released parts are protected by the State Pattern.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<PartSummaryDto>> Update(
        int id,
        [FromBody] UpdatePartRequest req,
        CancellationToken ct) =>
        Ok(await _parts.UpdateAsync(id, req, ct));

    /// <summary>Transitions a part lifecycle state (InDesign → InReview → Released → Obsolete).</summary>
    [HttpPost("{id:int}/transition")]
    public async Task<ActionResult<PartSummaryDto>> Transition(
        int id,
        [FromBody] TransitionLifecycleRequest req,
        CancellationToken ct) =>
        Ok(await _parts.TransitionLifecycleAsync(id, req, ct));

    /// <summary>Deletes an unlinked InDesign part.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _parts.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Runs reverse-adjacency BFS Where-Used traceability and Change Impact Risk Score.</summary>
    [HttpGet("{id:int}/impact")]
    public async Task<ActionResult<BomGraphEngine.ChangeImpactReport>> GetImpact(int id, CancellationToken ct) =>
        Ok(await _parts.GetChangeImpactAsync(id, ct));

    /// <summary>Runs a parameterized SQL Recursive CTE query for Where-Used lookup.</summary>
    [HttpGet("{id:int}/where-used-sql")]
    public async Task<ActionResult<List<SqlWhereUsedRow>>> GetWhereUsedSql(int id, CancellationToken ct) =>
        Ok(await _parts.GetWhereUsedRecursiveSqlAsync(id, ct));
}
