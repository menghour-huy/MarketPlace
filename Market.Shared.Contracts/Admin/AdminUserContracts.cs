namespace Market.Shared.Contracts.Admin;

public sealed record AdminUserDto(Guid Id, string FullName, string? Email, string? UserName,
    IReadOnlyList<string> Roles, bool IsActive, DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record AdminUserPage(IReadOnlyList<AdminUserDto> Items, int TotalCount, int Page, int PageSize);

public sealed record UpdateAdminUserProfileRequest(string FullName, string Email, string UserName);

public sealed record UpdateAdminUserStatusRequest(bool? IsActive);
