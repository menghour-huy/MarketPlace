namespace Market.API.Domain.Stores
{
    public class StoreMember
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();
        public Guid StoreId { get; set; }
        public Guid UserId { get; set; }
        public string Status { get; set; } = "Active";
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public Store Store { get; set; } = default!;
        public ICollection<StoreMemberRole> Roles { get; set; } = new List<StoreMemberRole>();
    }
}
