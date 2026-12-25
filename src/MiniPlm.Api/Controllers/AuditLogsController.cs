using Microsoft.AspNetCore.Mvc;
using MiniPlm.Api.Domain.Entities;
using MiniPlm.Api.Services;

namespace MiniPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly IPlmRepository _repo;

    public AuditLogsController(IPlmRepository repo)
    {
        _repo = repo;
    }

    /// <summary>Returns the append-only Digital Thread audit trail.</summary>
    [HttpGet]
    public async Task<ActionResult<List<AuditLog>>> GetLogs([FromQuery] int take = 100, CancellationToken ct = default) =>
        Ok(await _repo.GetAuditLogsAsync(take, ct));
}
