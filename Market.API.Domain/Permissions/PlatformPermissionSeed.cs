namespace Market.API.Domain.Permissions;

public sealed class PlatformPermissionSeed
{
    public string RoleName { get; set; } = default!;
    public DateTime SeededAt { get; set; }
}
