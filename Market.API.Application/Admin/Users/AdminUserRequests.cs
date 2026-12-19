using FluentValidation;
using Market.Shared.Contracts.Admin;
using MediatR;

namespace Market.API.Application.Admin.Users;

public sealed record AdminResult(int StatusCode, object? Data = null, IReadOnlyList<string>? Errors = null)
{
    public static AdminResult Ok(object data) => new(200, data);
    public static AdminResult Error(int status, params string[] errors) => new(status, null, errors);
}

public sealed record ListAdminUsers(Guid ActorId, int Page, int PageSize, string? Search, string? Role,
    string? Status, string? SortBy, bool Descending) : IRequest<AdminResult>;
public sealed record GetAdminUser(Guid ActorId, Guid UserId) : IRequest<AdminResult>;
public sealed record CheckAdminAccess(Guid ActorId) : IRequest<AdminResult>;
public sealed record UpdateAdminUserProfile(Guid ActorId, Guid UserId, UpdateAdminUserProfileRequest Profile) : IRequest<AdminResult>;
public sealed record UpdateAdminUserStatus(Guid ActorId, Guid UserId, UpdateAdminUserStatusRequest Status) : IRequest<AdminResult>;
public sealed record ChangeAdminUserRole(Guid ActorId, Guid UserId, string Role, bool Assign) : IRequest<AdminResult>;

public interface IAdminUserService
{
    Task<AdminResult> ListAsync(ListAdminUsers request, CancellationToken cancellationToken);
    Task<AdminResult> GetAsync(GetAdminUser request, CancellationToken cancellationToken);
    Task<AdminResult> CheckAccessAsync(CheckAdminAccess request, CancellationToken cancellationToken);
    Task<AdminResult> UpdateProfileAsync(UpdateAdminUserProfile request, CancellationToken cancellationToken);
    Task<AdminResult> UpdateStatusAsync(UpdateAdminUserStatus request, CancellationToken cancellationToken);
    Task<AdminResult> ChangeRoleAsync(ChangeAdminUserRole request, CancellationToken cancellationToken);
}

public sealed class ListAdminUsersValidator : AbstractValidator<ListAdminUsers>
{
    public ListAdminUsersValidator()
    {
        RuleFor(x => x.Page).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x).Must(x => ((long)x.Page - 1) * x.PageSize <= int.MaxValue)
            .WithMessage("Requested page is too large.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(x => string.IsNullOrEmpty(x) || x == "Active" || x == "Inactive")
            .WithMessage("Status must be Active or Inactive.");
        RuleFor(x => x.SortBy).Must(x => string.IsNullOrEmpty(x) || x == "Name" || x == "CreatedAt")
            .WithMessage("SortBy must be Name or CreatedAt.");
    }
}

public sealed class AdminUserProfileValidator : AbstractValidator<UpdateAdminUserProfileRequest>
{
    public AdminUserProfileValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.UserName).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x)).MinimumLength(3).MaximumLength(50);
    }
}

public sealed class AdminUserHandler(IAdminUserService service) :
    IRequestHandler<ListAdminUsers, AdminResult>, IRequestHandler<GetAdminUser, AdminResult>,
    IRequestHandler<CheckAdminAccess, AdminResult>, IRequestHandler<UpdateAdminUserProfile, AdminResult>,
    IRequestHandler<UpdateAdminUserStatus, AdminResult>, IRequestHandler<ChangeAdminUserRole, AdminResult>
{
    public Task<AdminResult> Handle(ListAdminUsers request, CancellationToken ct) => service.ListAsync(request, ct);
    public Task<AdminResult> Handle(GetAdminUser request, CancellationToken ct) => service.GetAsync(request, ct);
    public Task<AdminResult> Handle(CheckAdminAccess request, CancellationToken ct) => service.CheckAccessAsync(request, ct);
    public Task<AdminResult> Handle(UpdateAdminUserProfile request, CancellationToken ct) => service.UpdateProfileAsync(request, ct);
    public Task<AdminResult> Handle(UpdateAdminUserStatus request, CancellationToken ct) => service.UpdateStatusAsync(request, ct);
    public Task<AdminResult> Handle(ChangeAdminUserRole request, CancellationToken ct) => service.ChangeRoleAsync(request, ct);
}
