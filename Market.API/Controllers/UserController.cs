using Market.API.Application.Common.Interfaces;
using Market.API.Application.Common.Authorization;
using Market.Shared.Contracts.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Diagnostics;
using System.Security.Claims;

namespace Market.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UserController : ControllerBase
    {
        private readonly IIdentityService _identityService;
        private readonly ILogger<UserController> _logger;
        private readonly IPermissionService _permissions;

        public UserController(IIdentityService identityService, ILogger<UserController> logger, IPermissionService permissions)
        {
            _identityService = identityService;
            _logger = logger;
            _permissions = permissions;
        }

        [HttpGet("{userId:guid}")]
        public async Task<IActionResult> GetProfile(Guid userId)
        {
            var caller = GetCallerId();
            if (caller != userId && (User.Identity?.IsAuthenticated != true || caller is null ||
                !await _permissions.HasPermissionAsync(caller.Value, PlatformPermissionCodes.UsersView, HttpContext.RequestAborted)))
            {
                _logger.LogWarning("GetProfile forbidden: caller {CallerId} requested userId {UserId}", GetCallerId(), userId);
                return Forbid();
            }

            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation("GetProfile request received for userId: {UserId}", userId);

            var (succeeded, profile, error) = await _identityService.GetUserProfileAsync(userId);

            stopwatch.Stop();

            if (stopwatch.ElapsedMilliseconds > 1000)
            {
                _logger.LogWarning(
                    "Slow GetProfile for userId {UserId}. Total request time {ElapsedMs}ms.",
                    userId,
                    stopwatch.ElapsedMilliseconds);
            }

            if (!succeeded || profile is null)
            {
                _logger.LogWarning("GetProfile failed for userId {UserId}: {Error}", userId, error);
                return NotFound(new { message = error ?? "User not found." });
            }

            _logger.LogInformation("GetProfile succeeded for userId {UserId} in {ElapsedMs}ms", userId, stopwatch.ElapsedMilliseconds);
            return Ok(profile);
        }

        [HttpPut("{userId:guid}")]
        public async Task<IActionResult> UpdateProfile(Guid userId, [FromBody] UpdateUserProfileRequest request)
        {
            if (GetCallerId() != userId)
            {
                _logger.LogWarning("UpdateProfile forbidden: caller {CallerId} targeted userId {UserId}", GetCallerId(), userId);
                return Forbid();
            }

            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation("UpdateProfile request received for userId: {UserId}", userId);

            var (succeeded, profile, error) = await _identityService.UpdateUserProfileAsync(userId, request);

            stopwatch.Stop();

            if (stopwatch.ElapsedMilliseconds > 1000)
            {
                _logger.LogWarning(
                    "Slow UpdateProfile for userId {UserId}. Total request time {ElapsedMs}ms.",
                    userId,
                    stopwatch.ElapsedMilliseconds);
            }

            if (!succeeded || profile is null)
            {
                _logger.LogWarning("UpdateProfile failed for userId {UserId}: {Error}", userId, error);
                return BadRequest(new { message = error ?? "Failed to update profile." });
            }

            _logger.LogInformation("UpdateProfile succeeded for userId {UserId} in {ElapsedMs}ms", userId, stopwatch.ElapsedMilliseconds);
            return Ok(profile);
        }

        private Guid? GetCallerId()
        {
            var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return Guid.TryParse(value, out var id) ? id : null;
        }

    }
}
