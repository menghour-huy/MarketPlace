namespace Market.Client.API.Admin;

public sealed class CurrentPermissions
{
    public bool? IsSuperAdmin { get; set; }
    public List<string>? PermissionCodes { get; set; }

    public bool Has(string code) => IsSuperAdmin == true || PermissionCodes?.Contains(code, StringComparer.OrdinalIgnoreCase) == true;
}

public sealed class PermissionRole
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class PermissionItem
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Module { get; set; } = "";
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class RolePermissions
{
    public PermissionRole? Role { get; set; }
    public List<PermissionItem>? Permissions { get; set; }
}
