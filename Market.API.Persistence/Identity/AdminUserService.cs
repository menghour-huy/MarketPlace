using System.Data;
using System.Security.Claims;
using FluentValidation;
using Market.API.Application.Admin.Users;
using Market.API.Application.Common.Authorization;
using Market.API.Application.Common.Interfaces;
using Market.Shared.Contracts.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Market.API.Persistence.Identity;

public sealed class AdminUserService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<ApplicationRole> roles,
    IValidator<ListAdminUsers> listValidator,
    IValidator<UpdateAdminUserProfileRequest> profileValidator,
    IHttpContextAccessor httpContextAccessor,
    IPermissionService permissions) : IAdminUserService
{
    public async Task<AdminResult> CheckAccessAsync(CheckAdminAccess request, CancellationToken cancellationToken)
    {
        if (!IsAuthenticatedActor(request.ActorId))
            return AdminResult.Error(403, "An authenticated platform administrator is required.");
        var superAdmin = roles.NormalizeKey(PlatformRoles.SuperAdmin);
        var isSuperAdmin = await db.Users.AsNoTracking().AnyAsync(u => u.Id == request.ActorId && u.IsActive &&
            db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == superAdmin)), cancellationToken);
        if (!isSuperAdmin && (await permissions.GetUserPermissionsAsync(request.ActorId, cancellationToken)).Count == 0)
            return AdminResult.Error(403, "An active platform administrator with permissions is required.");
        return AdminResult.Ok(new { allowed = true });
    }

    public Task<AdminResult> ListAsync(ListAdminUsers request, CancellationToken cancellationToken) =>
        ExecuteReadAsync(request.ActorId, PlatformPermissionCodes.UsersView, async (_, ct) =>
        {
            var validation = await listValidator.ValidateAsync(request, ct);
            if (!validation.IsValid) return ValidationError(validation.Errors.Select(e => e.ErrorMessage));
            var role = CanonicalRole(request.Role);
            if (!string.IsNullOrEmpty(request.Role) && role is null)
                return AdminResult.Error(400, "Unknown role.");

            var query = db.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.Trim();
                query = query.Where(u => u.FullName.Contains(search) ||
                    (u.Email != null && u.Email.Contains(search)) ||
                    (u.UserName != null && u.UserName.Contains(search)));
            }
            if (request.Status is "Active") query = query.Where(u => u.IsActive);
            if (request.Status is "Inactive") query = query.Where(u => !u.IsActive);
            if (role is not null)
            {
                var normalizedRole = roles.NormalizeKey(role);
                query = query.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id &&
                    db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == normalizedRole)));
            }

            var count = await query.CountAsync(ct);
            var byDate = request.SortBy == "CreatedAt";
            var ordered = byDate
                ? (request.Descending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt))
                : (request.Descending ? query.OrderByDescending(u => u.FullName) : query.OrderBy(u => u.FullName));
            var page = await ordered.ThenBy(u => u.Id).Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize).ToListAsync(ct);
            var ids = page.Select(u => u.Id).ToArray();
            var userRoles = await (from ur in db.UserRoles.AsNoTracking()
                                   join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                   where ids.Contains(ur.UserId)
                                   select new { ur.UserId, r.Name }).ToListAsync(ct);
            var items = page.Select(u => ToDto(u, userRoles.Where(r => r.UserId == u.Id)
                .Select(r => r.Name!).Where(n => n != null).OrderBy(n => n).ToArray())).ToArray();
            return AdminResult.Ok(new AdminUserPage(items, count, request.Page, request.PageSize));
        }, cancellationToken);

    public Task<AdminResult> GetAsync(GetAdminUser request, CancellationToken cancellationToken) =>
        ExecuteReadAsync(request.ActorId, PlatformPermissionCodes.UsersView, async (_, ct) =>
        {
            var target = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == request.UserId, ct);
            return target is null ? AdminResult.Error(404, "User not found.") : AdminResult.Ok(await ToDtoAsync(target));
        }, cancellationToken);

    public Task<AdminResult> UpdateProfileAsync(UpdateAdminUserProfile request, CancellationToken cancellationToken) =>
        ExecuteAsync(request.ActorId, PlatformPermissionCodes.UsersUpdate, async (actor, ct) =>
        {
            var target = await db.Users.SingleOrDefaultAsync(u => u.Id == request.UserId, ct);
            if (target is null) return AdminResult.Error(404, "User not found.");
            if (!await CanModifyAsync(actor, target)) return AdminResult.Error(403, "Only a SuperAdmin can modify a privileged administrator account.");
            if (request.Profile is null) return AdminResult.Error(400, "Profile is required.");
            var validation = await profileValidator.ValidateAsync(request.Profile, ct);
            if (!validation.IsValid) return ValidationError(validation.Errors.Select(e => e.ErrorMessage));
            var email = request.Profile.Email.Trim();
            if (!string.Equals(target.Email, email, StringComparison.Ordinal))
            {
                var emailResult = await users.SetEmailAsync(target, email);
                if (!emailResult.Succeeded) return IdentityError(emailResult);
            }
            target.FullName = request.Profile.FullName.Trim();
            target.UserName = request.Profile.UserName.Trim();
            target.UpdatedAt = DateTime.UtcNow;
            var result = await users.UpdateAsync(target);
            return result.Succeeded ? AdminResult.Ok(await ToDtoAsync(target)) : IdentityError(result);
        }, cancellationToken);

    public Task<AdminResult> UpdateStatusAsync(UpdateAdminUserStatus request, CancellationToken cancellationToken) =>
        ExecuteAsync(request.ActorId, PlatformPermissionCodes.UsersDeactivate, async (actor, ct) =>
        {
            var target = await db.Users.SingleOrDefaultAsync(u => u.Id == request.UserId, ct);
            if (target is null) return AdminResult.Error(404, "User not found.");
            if (!await CanModifyAsync(actor, target)) return AdminResult.Error(403, "Only a SuperAdmin can modify a privileged administrator account.");
            if (request.Status?.IsActive is null) return AdminResult.Error(400, "IsActive is required.");
            if (target.IsActive && !request.Status.IsActive.Value && await users.IsInRoleAsync(target, PlatformRoles.SuperAdmin)
                && await ActiveSuperAdminCountAsync(ct) <= 1)
                return AdminResult.Error(409, "The last active SuperAdmin cannot be deactivated.");
            target.IsActive = request.Status.IsActive.Value;
            target.UpdatedAt = DateTime.UtcNow;
            var result = await users.UpdateAsync(target);
            return result.Succeeded ? AdminResult.Ok(await ToDtoAsync(target)) : IdentityError(result);
        }, cancellationToken);

    public Task<AdminResult> ChangeRoleAsync(ChangeAdminUserRole request, CancellationToken cancellationToken) =>
        ExecuteAsync(request.ActorId, PlatformPermissionCodes.RolesAssign, async (actor, ct) =>
        {
            var role = CanonicalRole(request.Role);
            if (role is null) return AdminResult.Error(400, "Unknown role.");
            var target = await db.Users.SingleOrDefaultAsync(u => u.Id == request.UserId, ct);
            if (target is null) return AdminResult.Error(404, "User not found.");
            if (!await CanModifyAsync(actor, target)) return AdminResult.Error(403, "Only a SuperAdmin can modify a privileged administrator account.");
            var actorIsSuperAdmin = await users.IsInRoleAsync(actor, PlatformRoles.SuperAdmin);
            if (role != PlatformRoles.Customer && !actorIsSuperAdmin)
                return AdminResult.Error(403, "Only a SuperAdmin can change privileged roles.");
            if (actor.Id == target.Id && (role == PlatformRoles.SuperAdmin || role == PlatformRoles.PlatformAdmin || role == PlatformRoles.PlatformSupport))
                return AdminResult.Error(403, "You cannot change your own privileged roles.");
            if (!await roles.RoleExistsAsync(role)) return AdminResult.Error(409, "The requested role is not configured.");
            var hasRole = await users.IsInRoleAsync(target, role);
            if (hasRole == request.Assign) return AdminResult.Ok(await ToDtoAsync(target));
            if (!request.Assign && role == PlatformRoles.SuperAdmin && target.IsActive && await ActiveSuperAdminCountAsync(ct) <= 1)
                return AdminResult.Error(409, "The last active SuperAdmin cannot be removed.");
            target.UpdatedAt = DateTime.UtcNow;
            var result = request.Assign ? await users.AddToRoleAsync(target, role) : await users.RemoveFromRoleAsync(target, role);
            return result.Succeeded ? AdminResult.Ok(await ToDtoAsync(target)) : IdentityError(result);
        }, cancellationToken);

    private async Task<AdminResult> ExecuteReadAsync(Guid actorId, string permission, Func<ApplicationUser, CancellationToken, Task<AdminResult>> operation, CancellationToken ct)
    {
        if (!IsAuthenticatedActor(actorId) || !await permissions.HasPermissionAsync(actorId, permission, ct))
            return AdminResult.Error(403, "An active platform administrator with permission is required.");
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actorId && u.IsActive, ct);
        return actor is null ? AdminResult.Error(403, "An active platform administrator is required.") : await operation(actor, ct);
    }

    private bool IsAuthenticatedActor(Guid actorId)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        var subject = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
        return principal?.Identity?.IsAuthenticated == true && Guid.TryParse(subject, out var currentId) && currentId == actorId;
    }

    private async Task<AdminResult> ExecuteAsync(Guid actorId, string permission, Func<ApplicationUser, CancellationToken, Task<AdminResult>> operation, CancellationToken ct)
    {
        if (!IsAuthenticatedActor(actorId))
            return AdminResult.Error(403, "An authenticated platform administrator is required.");
        // This guarantee requires SQL Server's transaction-scoped locks; never silently weaken it for another provider.
        if (!db.Database.IsSqlServer()) throw new NotSupportedException("Admin user management requires SQL Server.");
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            // Serialize administrators first, then hold update locks against writers that do not use this service.
            await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = N'Market.AdminUsers', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; IF @result < 0 THROW 51000, 'Could not acquire admin user lock.', 1;", ct);
            await db.Database.ExecuteSqlRawAsync("SELECT COUNT_BIG(*) FROM [core].[tbl_Users] WITH (TABLOCK, UPDLOCK, HOLDLOCK); SELECT COUNT_BIG(*) FROM [core].[tbl_UserRoles] WITH (TABLOCK, UPDLOCK, HOLDLOCK); SELECT COUNT_BIG(*) FROM [core].[tbl_Roles] WITH (TABLOCK, UPDLOCK, HOLDLOCK);", ct);
            var actor = await db.Users.SingleOrDefaultAsync(u => u.Id == actorId && u.IsActive, ct);
            if (actor is null || (!await users.IsInRoleAsync(actor, PlatformRoles.SuperAdmin) && !await users.IsInRoleAsync(actor, PlatformRoles.PlatformAdmin)))
                return AdminResult.Error(403, "An active platform administrator is required.");
            if (!await permissions.HasPermissionAsync(actorId, permission, ct))
                return AdminResult.Error(403, "The required permission is missing.");
            try
            {
                var result = await operation(actor, ct);
                if (result.StatusCode is >= 200 and < 300) await transaction.CommitAsync(ct);
                return result;
            }
            catch (DbUpdateConcurrencyException)
            {
                return AdminResult.Error(409, "The user was changed by another request.");
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return AdminResult.Error(409, "A user with that email or username already exists.");
            }
        });
    }

    private async Task<bool> CanModifyAsync(ApplicationUser actor, ApplicationUser target) =>
        await users.IsInRoleAsync(actor, PlatformRoles.SuperAdmin) ||
        (!await users.IsInRoleAsync(target, PlatformRoles.SuperAdmin) &&
         !await users.IsInRoleAsync(target, PlatformRoles.PlatformAdmin) &&
         !await users.IsInRoleAsync(target, PlatformRoles.PlatformSupport));

    private Task<int> ActiveSuperAdminCountAsync(CancellationToken ct)
    {
        var normalized = roles.NormalizeKey(PlatformRoles.SuperAdmin);
        return (from user in db.Users
                join ur in db.UserRoles on user.Id equals ur.UserId
                join role in db.Roles on ur.RoleId equals role.Id
                where user.IsActive && role.NormalizedName == normalized
                select user.Id).CountAsync(ct);
    }

    private async Task<AdminUserDto> ToDtoAsync(ApplicationUser user) =>
        ToDto(user, (await users.GetRolesAsync(user)).OrderBy(r => r).ToArray());

    private static AdminUserDto ToDto(ApplicationUser user, IReadOnlyList<string> userRoles) =>
        new(user.Id, user.FullName, user.Email, user.UserName, userRoles, user.IsActive,
            DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc),
            user.UpdatedAt is { } updated ? DateTime.SpecifyKind(updated, DateTimeKind.Utc) : null);

    private static string? CanonicalRole(string? role) => PlatformRoles.All.FirstOrDefault(r =>
        string.Equals(r, role, StringComparison.OrdinalIgnoreCase));

    private static AdminResult ValidationError(IEnumerable<string> errors) => new(400, null, errors.Distinct().ToArray());

    private static AdminResult IdentityError(IdentityResult result)
    {
        var errors = result.Errors.ToArray();
        var conflict = errors.Any(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal) || e.Code == "ConcurrencyFailure");
        return new AdminResult(conflict ? 409 : 400, null, errors.Select(e => e.Description).ToArray());
    }
}
