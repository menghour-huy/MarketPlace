namespace Market.API.Domain.Permissions
{
    public class Permission
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();
        public string Code { get; set; } = default!;
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        public string Module { get; set; } = default!;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
