using Market.API.Domain.Permissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Market.API.Persistence.Configurations
{
    public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
    {
        public void Configure(EntityTypeBuilder<Permission> builder)
        {
            builder.ToTable("tbl_Permissions", "core", table => table.UseSqlOutputClause(false));
            builder.HasKey(p => p.Id);
            builder.Property(p => p.IsActive).HasDefaultValue(true);
            builder.Property(p => p.Code).HasMaxLength(100).IsRequired();
            builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Description).HasMaxLength(1000);
            builder.Property(p => p.Module).HasMaxLength(100).IsRequired();
            builder.Property(p => p.CreatedAt).HasConversion(UtcDateTimeConverter.Instance).IsRequired();
            builder.HasIndex(p => p.Code).IsUnique();

            var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            builder.HasData(
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000001"), Code = "products.view", Name = "View products", Module = "products", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000002"), Code = "products.create", Name = "Create products", Module = "products", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000003"), Code = "products.update", Name = "Update products", Module = "products", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000004"), Code = "products.delete", Name = "Delete products", Module = "products", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000005"), Code = "orders.view", Name = "View orders", Module = "orders", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000006"), Code = "orders.update", Name = "Update orders", Module = "orders", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000007"), Code = "staff.view", Name = "View staff", Module = "staff", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000008"), Code = "staff.invite", Name = "Invite staff", Module = "staff", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000009"), Code = "staff.manage", Name = "Manage staff", Module = "staff", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000000a"), Code = "roles.view", Name = "View roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000000b"), Code = "roles.manage", Name = "Manage roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000000c"), Code = "settings.manage", Name = "Manage settings", Module = "settings", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000101"), Code = "users.view", Name = "View users", Module = "users", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000102"), Code = "users.update", Name = "Update users", Module = "users", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000103"), Code = "users.deactivate", Name = "Change user status", Module = "users", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000104"), Code = "roles.assign", Name = "Assign roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000105"), Code = "dashboard.view", Name = "View dashboard", Module = "dashboard", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000106"), Code = "users.create", Name = "Create users", Module = "users", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000107"), Code = "roles.create", Name = "Create roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000108"), Code = "roles.update", Name = "Update roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000109"), Code = "roles.delete", Name = "Delete roles", Module = "roles", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010a"), Code = "stores.view", Name = "View stores", Module = "stores", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010b"), Code = "stores.create", Name = "Create stores", Module = "stores", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010c"), Code = "stores.update", Name = "Update stores", Module = "stores", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010d"), Code = "stores.delete", Name = "Delete stores", Module = "stores", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010e"), Code = "products.manage", Name = "Manage products", Module = "products", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010f"), Code = "orders.manage", Name = "Manage orders", Module = "orders", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000110"), Code = "support.view", Name = "View support", Module = "support", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000111"), Code = "support.manage", Name = "Manage support", Module = "support", CreatedAt = createdAt },
                new Permission { Id = Guid.Parse("d802b78f-0c1e-4d90-901f-000000000112"), Code = "settings.view", Name = "View settings", Module = "settings", CreatedAt = createdAt });
        }
    }
}
