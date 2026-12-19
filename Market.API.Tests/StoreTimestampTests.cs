using Market.API.Domain.Permissions;
using Market.API.Domain.Stores;
using Market.API.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Market.API.Tests;

public class StoreTimestampTests
{
    [Fact]
    public void TimestampMappings_RequireUtcAndRestoreUtcOnRead()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=MigrationTest;Integrated Security=True;TrustServerCertificate=True")
            .Options);
        var timestamps = new (Type Entity, string Property)[]
        {
            (typeof(Permission), nameof(Permission.CreatedAt)),
            (typeof(StoreMember), nameof(StoreMember.JoinedAt)),
            (typeof(StoreMember), nameof(StoreMember.CreatedAt)),
            (typeof(StoreMember), nameof(StoreMember.UpdatedAt)),
            (typeof(StoreRole), nameof(StoreRole.CreatedAt)),
            (typeof(StoreRole), nameof(StoreRole.UpdatedAt)),
            (typeof(StoreInvitation), nameof(StoreInvitation.ExpiresAt)),
            (typeof(StoreInvitation), nameof(StoreInvitation.CreatedAt)),
            (typeof(StoreInvitation), nameof(StoreInvitation.AcceptedAt))
        };
        var utc = new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);
        foreach (var (entity, property) in timestamps)
        {
            var converter = db.Model.FindEntityType(entity)!.FindProperty(property)!.GetValueConverter();
            Assert.NotNull(converter);
            Assert.Equal(utc, converter.ConvertToProvider(utc));
            Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified)));
            Assert.Throws<ArgumentException>(() => converter.ConvertToProvider(DateTime.SpecifyKind(utc, DateTimeKind.Local)));
            var restored = Assert.IsType<DateTime>(converter.ConvertFromProvider(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified)));
            Assert.Equal(utc, restored);
            Assert.Equal(DateTimeKind.Utc, restored.Kind);
        }
    }
}
