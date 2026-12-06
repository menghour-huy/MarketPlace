namespace Market.API.Application.Common.Authorization
{
    public static class PlatformRoles
    {
        public const string SuperAdmin = "SuperAdmin";
        public const string PlatformAdmin = "PlatformAdmin";
        public const string PlatformSupport = "PlatformSupport";
        public const string Customer = "Customer";

        public static readonly string[] All =
        {
            SuperAdmin,
            PlatformAdmin,
            PlatformSupport,
            Customer
        };
    }
}
