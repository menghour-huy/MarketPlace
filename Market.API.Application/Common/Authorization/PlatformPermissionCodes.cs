namespace Market.API.Application.Common.Authorization;

public static class PlatformPermissionCodes
{
    public const string DashboardView = "dashboard.view";
    public const string UsersView = "users.view";
    public const string UsersCreate = "users.create";
    public const string UsersUpdate = "users.update";
    public const string UsersDeactivate = "users.deactivate";
    public const string RolesView = "roles.view";
    public const string RolesCreate = "roles.create";
    public const string RolesUpdate = "roles.update";
    public const string RolesDelete = "roles.delete";
    public const string RolesAssign = "roles.assign";
    public const string StoresView = "stores.view";
    public const string StoresCreate = "stores.create";
    public const string StoresUpdate = "stores.update";
    public const string StoresDelete = "stores.delete";
    public const string ProductsView = "products.view";
    public const string ProductsManage = "products.manage";
    public const string OrdersView = "orders.view";
    public const string OrdersManage = "orders.manage";
    public const string SupportView = "support.view";
    public const string SupportManage = "support.manage";
    public const string SettingsView = "settings.view";
    public const string SettingsManage = "settings.manage";
    public static readonly IReadOnlyDictionary<Guid, string> ById = new System.Collections.ObjectModel.ReadOnlyDictionary<Guid, string>(
        new Dictionary<Guid, string>
        {
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000105")] = DashboardView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000101")] = UsersView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000106")] = UsersCreate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000102")] = UsersUpdate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000103")] = UsersDeactivate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000000a")] = RolesView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000107")] = RolesCreate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000108")] = RolesUpdate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000109")] = RolesDelete,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000104")] = RolesAssign,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010a")] = StoresView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010b")] = StoresCreate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010c")] = StoresUpdate,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010d")] = StoresDelete,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000001")] = ProductsView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010e")] = ProductsManage,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000005")] = OrdersView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000010f")] = OrdersManage,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000110")] = SupportView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000111")] = SupportManage,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-000000000112")] = SettingsView,
            [Guid.Parse("d802b78f-0c1e-4d90-901f-00000000000c")] = SettingsManage
        });
}
