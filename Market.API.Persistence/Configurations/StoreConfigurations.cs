using Market.API.Domain.Permissions;
using Market.API.Domain.Stores;
using Market.API.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Market.API.Persistence.Configurations
{
    public class StoreConfiguration : IEntityTypeConfiguration<Store>
    {
        public void Configure(EntityTypeBuilder<Store> builder)
        {
            builder.ToTable("tbl_Stores", "core");
            builder.HasKey(s => s.Id);
        }
    }

    public class StoreMemberConfiguration : IEntityTypeConfiguration<StoreMember>
    {
        public void Configure(EntityTypeBuilder<StoreMember> builder)
        {
            builder.ToTable("tbl_StoreMembers", "core");
            builder.HasKey(m => m.Id);
            builder.HasAlternateKey(m => new { m.Id, m.StoreId });
            builder.HasIndex(m => new { m.StoreId, m.UserId }).IsUnique();
            builder.HasIndex(m => m.UserId);
            builder.Property(m => m.Status).HasMaxLength(32).IsRequired();
            builder.Property(m => m.JoinedAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.Property(m => m.CreatedAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.Property(m => m.UpdatedAt).HasConversion(UtcDateTimeConverter.Instance);
            builder.HasOne(m => m.Store).WithMany(s => s.Members)
                .HasForeignKey(m => m.StoreId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class StoreRoleConfiguration : IEntityTypeConfiguration<StoreRole>
    {
        public void Configure(EntityTypeBuilder<StoreRole> builder)
        {
            builder.ToTable("tbl_StoreRoles", "core");
            builder.HasKey(r => r.Id);
            builder.HasAlternateKey(r => new { r.Id, r.StoreId });
            builder.HasIndex(r => new { r.StoreId, r.Name }).IsUnique();
            builder.Property(r => r.Name).HasMaxLength(200).IsRequired();
            builder.Property(r => r.Description).HasMaxLength(1000);
            builder.Property(r => r.CreatedAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.Property(r => r.UpdatedAt).HasConversion(UtcDateTimeConverter.Instance);
            builder.HasOne(r => r.Store).WithMany(s => s.Roles)
                .HasForeignKey(r => r.StoreId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class StoreMemberRoleConfiguration : IEntityTypeConfiguration<StoreMemberRole>
    {
        public void Configure(EntityTypeBuilder<StoreMemberRole> builder)
        {
            builder.ToTable("tbl_StoreMemberRoles", "core");
            builder.HasKey(r => new { r.StoreMemberId, r.StoreRoleId });
            builder.HasOne(r => r.StoreMember).WithMany(m => m.Roles)
                .HasForeignKey(r => new { r.StoreMemberId, r.StoreId })
                .HasPrincipalKey(m => new { m.Id, m.StoreId })
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(r => r.StoreRole).WithMany(r => r.Members)
                .HasForeignKey(r => new { r.StoreRoleId, r.StoreId })
                .HasPrincipalKey(r => new { r.Id, r.StoreId })
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class StoreRolePermissionConfiguration : IEntityTypeConfiguration<StoreRolePermission>
    {
        public void Configure(EntityTypeBuilder<StoreRolePermission> builder)
        {
            builder.ToTable("tbl_StoreRolePermissions", "core");
            builder.HasKey(p => new { p.StoreRoleId, p.PermissionId });
            builder.HasOne(p => p.StoreRole).WithMany(r => r.Permissions)
                .HasForeignKey(p => p.StoreRoleId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(p => p.Permission).WithMany()
                .HasForeignKey(p => p.PermissionId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class StoreInvitationConfiguration : IEntityTypeConfiguration<StoreInvitation>
    {
        public void Configure(EntityTypeBuilder<StoreInvitation> builder)
        {
            builder.ToTable("tbl_StoreInvitations", "core");
            builder.HasKey(i => i.Id);
            builder.Property(i => i.Email).HasMaxLength(256).IsRequired();
            builder.Property(i => i.TokenHash).HasMaxLength(128).IsRequired();
            builder.Property(i => i.Status).HasMaxLength(32).IsRequired();
            builder.Property(i => i.ExpiresAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.Property(i => i.CreatedAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.Property(i => i.AcceptedAt).HasConversion(UtcDateTimeConverter.Instance);
            builder.HasIndex(i => i.TokenHash).IsUnique();
            builder.HasIndex(i => new { i.StoreId, i.Email });
            builder.HasIndex(i => new { i.Status, i.ExpiresAt });
            builder.HasOne(i => i.Store).WithMany(s => s.Invitations)
                .HasForeignKey(i => i.StoreId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(i => i.InvitedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(i => i.AcceptedByUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
