using Market.Client.API.Admin;

namespace Market.Client.Models.Admin;

public sealed class PermissionRolesViewModel
{
    public List<PermissionRole> Roles { get; set; } = [];
    public string? Error { get; set; }
    public string? Notice { get; set; }
}

public sealed class EditPermissionsViewModel
{
    public PermissionRole? Role { get; set; }
    public List<PermissionItem> Catalog { get; set; } = [];
    public HashSet<Guid> Selected { get; set; } = [];
    public string? Error { get; set; }
    public bool CanSubmit { get; set; }
}
