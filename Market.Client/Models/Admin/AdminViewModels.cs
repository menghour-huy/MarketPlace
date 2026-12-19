using System.ComponentModel.DataAnnotations;
using Market.Client.API.Admin;

namespace Market.Client.Models.Admin;

public static class AdminRoles
{
    public static readonly string[] All = ["SuperAdmin", "PlatformAdmin", "PlatformSupport", "Customer"];
}

public sealed class UserListViewModel
{
    public AdminUserQuery Query { get; set; } = new(1, 20, null, null, null, "Name", false);
    public AdminUserPage? Page { get; set; }
    public string? Error { get; set; }
    public bool SupportOnly { get; set; }
}

public sealed class ProfileInput
{
    [Required, StringLength(200)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, StringLength(256)] public string UserName { get; set; } = "";
}

public sealed class UserDetailsViewModel
{
    public AdminUser? User { get; set; }
    public CurrentPermissions? Permissions { get; set; }
    public ProfileInput Profile { get; set; } = new();
    public string? Error { get; set; }
    public string? Notice { get; set; }
}
