using Market.API.Domain.Permissions;
using Market.API.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Market.API.Persistence.Configurations;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("tbl_RolePermissions", "core", table => table.UseSqlOutputClause(false));
        builder.HasKey(x => new { x.RoleId, x.PermissionId });
        builder.HasOne<ApplicationRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PlatformPermissionSeedConfiguration : IEntityTypeConfiguration<PlatformPermissionSeed>
{
    public void Configure(EntityTypeBuilder<PlatformPermissionSeed> builder)
    {
        builder.ToTable("tbl_PlatformPermissionSeeds", "core");
        builder.HasKey(x => x.RoleName);
        builder.Property(x => x.RoleName).HasMaxLength(256);
    }
}
