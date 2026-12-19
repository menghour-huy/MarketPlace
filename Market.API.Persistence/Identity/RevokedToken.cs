namespace Market.API.Persistence.Identity
{
    public class RevokedToken
    {
        public string Jti { get; set; } = default!;
        public Guid UserId { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime RevokedAt { get; set; }
    }
}
