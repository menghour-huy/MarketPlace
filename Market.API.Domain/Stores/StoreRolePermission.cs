using Market.API.Domain.Permissions;

namespace Market.API.Domain.Stores
{
    public class StoreRolePermission
    {
        public Guid StoreRoleId { get; set; }
        public Guid PermissionId { get; set; }
        public StoreRole StoreRole { get; set; } = default!;
        public Permission Permission { get; set; } = default!;
    }
}
