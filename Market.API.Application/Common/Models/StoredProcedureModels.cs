using System.Data;

namespace Market.API.Application.Common.Models
{
    /// <summary>
    /// A stored procedure parameter. For output parameters set <see cref="Direction"/> and
    /// <see cref="DbType"/> (and <see cref="Size"/> for strings).
    /// </summary>
    public record StoredProcedureParameter(
        string Name,
        object? Value = null,
        ParameterDirection Direction = ParameterDirection.Input,
        DbType? DbType = null,
        int? Size = null);

    public class StoredProcedureResult
    {
        public int RowsAffected { get; init; }

        /// <summary>Output / return-value parameters keyed by name (without '@').</summary>
        public IReadOnlyDictionary<string, object?> Outputs { get; init; } =
            new Dictionary<string, object?>();
    }
}
