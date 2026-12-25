using Microsoft.AspNetCore.Mvc;
using MiniPlm.Api.Services;

namespace MiniPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ChangeRequestsController : ControllerBase
{
    private readonly ChangeRequestService _ecrService;

    public ChangeRequestsController(ChangeRequestService ecrService)
    {
        _ecrService = ecrService;
    }

    /// <summary>Lists all Engineering Change Requests (ECRs).</summary>
    [HttpGet]
    public async Task<ActionResult<List<ChangeRequestResponseDto>>> GetAll(CancellationToken ct) =>
        Ok(await _ecrService.GetAllAsync(ct));

    /// <summary>Submits a new Engineering Change Request for a part.</summary>
    [HttpPost]
    public async Task<ActionResult<ChangeRequestResponseDto>> Create(
        [FromBody] CreateChangeRequestDto req,
        CancellationToken ct)
    {
        var created = await _ecrService.CreateAsync(req, ct);
        return Created($"/api/changerequests/{created.Id}", created);
    }

    /// <summary>Atomically approves an ECR, bumps part revision (v1.0 → v1.1), and logs the Digital Thread event.</summary>
    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<ChangeRequestResponseDto>> Approve(
        int id,
        [FromBody] ReviewChangeRequestDto req,
        CancellationToken ct) =>
        Ok(await _ecrService.ApproveAsync(id, req, ct));

    /// <summary>Rejects a pending ECR with reviewer notes.</summary>
    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<ChangeRequestResponseDto>> Reject(
        int id,
        [FromBody] ReviewChangeRequestDto req,
        CancellationToken ct) =>
        Ok(await _ecrService.RejectAsync(id, req, ct));
}
