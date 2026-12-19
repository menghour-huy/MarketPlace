namespace Market.API.Domain.Stores
{
    public class Store
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();
        public ICollection<StoreMember> Members { get; set; } = new List<StoreMember>();
        public ICollection<StoreRole> Roles { get; set; } = new List<StoreRole>();
        public ICollection<StoreInvitation> Invitations { get; set; } = new List<StoreInvitation>();
    }
}
