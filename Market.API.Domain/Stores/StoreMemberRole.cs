namespace Market.API.Domain.Stores
{
    public class StoreMemberRole
    {
        public Guid StoreMemberId { get; set; }
        public Guid StoreRoleId { get; set; }
        public Guid StoreId { get; set; }
        public StoreMember StoreMember { get; set; } = default!;
        public StoreRole StoreRole { get; set; } = default!;
    }
}
