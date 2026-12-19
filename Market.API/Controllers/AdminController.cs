using System.Security.Claims;
using Market.API.Application.Admin.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Market.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminController(IMediator mediator) : ControllerBase
{
    [HttpGet("access")]
    public async Task<IActionResult> GetAccess(CancellationToken ct)
    {
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var actorId = Guid.TryParse(subject, out var id) ? id : Guid.Empty;
        var result = await mediator.Send(new CheckAdminAccess(actorId), ct);
        return StatusCode(result.StatusCode, result.StatusCode is >= 200 and < 300 ? result.Data : result.Errors);
    }
}
