namespace Market.API.Domain.Stores
{
    public class StoreInvitation
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();
        public Guid StoreId { get; set; }
        public string Email { get; set; } = default!;
        public string TokenHash { get; set; } = default!;
        public string Status { get; set; } = "Pending";
        public DateTime ExpiresAt { get; set; }
        public Guid InvitedByUserId { get; set; }
        public Guid? AcceptedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? AcceptedAt { get; set; }
        public Store Store { get; set; } = default!;
    }
}
