namespace Market.API.Domain.Stores
{
    public class StoreRole
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();
        public Guid StoreId { get; set; }
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public Store Store { get; set; } = default!;
        public ICollection<StoreMemberRole> Members { get; set; } = new List<StoreMemberRole>();
        public ICollection<StoreRolePermission> Permissions { get; set; } = new List<StoreRolePermission>();
    }
}
