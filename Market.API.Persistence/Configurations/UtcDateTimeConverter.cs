using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Market.API.Persistence.Configurations
{
    public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public static UtcDateTimeConverter Instance { get; } = new();

        private UtcDateTimeConverter() : base(
            value => RequireUtc(value),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
        {
        }

        private static DateTime RequireUtc(DateTime value)
        {
            if (value.Kind != DateTimeKind.Utc)
                throw new ArgumentException("Timestamp must be UTC.", nameof(value));
            return value;
        }
    }
}
