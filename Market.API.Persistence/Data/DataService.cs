using System.Data;
using System.Linq.Expressions;
using System.Text;
using System.Text.RegularExpressions;
using Market.API.Application.Common.Interfaces;
using Market.API.Application.Common.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Market.API.Persistence.Data
{
    public sealed partial class DataService : IDataService
    {
        private readonly AppDbContext _db;

        public DataService(AppDbContext db) => _db = db;

        // ---------- ORM: read ----------
        public async Task<T?> GetByIdAsync<T>(object id, CancellationToken ct = default) where T : class
            => await _db.Set<T>().FindAsync(new[] { id }, ct);

        public async Task<T?> GetByIdAsync<T>(object[] keyValues, CancellationToken ct = default) where T : class
            => await _db.Set<T>().FindAsync(keyValues, ct);

        public Task<T?> FirstOrDefaultAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct = default) where T : class
            => _db.Set<T>().AsNoTracking().FirstOrDefaultAsync(predicate, ct);

        public Task<List<T>> GetListAsync<T>(
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken ct = default) where T : class
        {
            IQueryable<T> query = _db.Set<T>().AsNoTracking();
            if (predicate is not null) query = query.Where(predicate);
            if (orderBy is not null) query = orderBy(query);
            return query.ToListAsync(ct);
        }

        public Task<bool> AnyAsync<T>(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) where T : class
            => predicate is null ? _db.Set<T>().AnyAsync(ct) : _db.Set<T>().AnyAsync(predicate, ct);

        public Task<int> CountAsync<T>(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) where T : class
            => predicate is null ? _db.Set<T>().CountAsync(ct) : _db.Set<T>().CountAsync(predicate, ct);

        public async Task<PagedResult<T>> GetPagedAsync<T>(
            PagedRequest request,
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(request);

            IQueryable<T> query = _db.Set<T>().AsNoTracking();
            if (predicate is not null) query = query.Where(predicate);

            var total = await query.CountAsync(ct);
            var items = total == 0
                ? new List<T>()
                : await ApplyOrder(query, orderBy)
                    .Skip((request.PageNumber - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToListAsync(ct);

            return new PagedResult<T>
            {
                Items = items,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalCount = total
            };
        }

        // ---------- ORM: write ----------
        public async Task<T> InsertAsync<T>(T entity, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(entity);
            await _db.Set<T>().AddAsync(entity, ct);
            await _db.SaveChangesAsync(ct);
            return entity;
        }

        public async Task InsertRangeAsync<T>(IEnumerable<T> entities, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(entities);
            await _db.Set<T>().AddRangeAsync(entities, ct);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<T> UpdateAsync<T>(T entity, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(entity);
            _db.Set<T>().Update(entity);
            await _db.SaveChangesAsync(ct);
            return entity;
        }

        public async Task UpdateRangeAsync<T>(IEnumerable<T> entities, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(entities);
            _db.Set<T>().UpdateRange(entities);
            await _db.SaveChangesAsync(ct);
        }

        public async Task DeleteAsync<T>(T entity, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(entity);
            _db.Set<T>().Remove(entity);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<bool> DeleteByIdAsync<T>(object id, CancellationToken ct = default) where T : class
        {
            var entity = await _db.Set<T>().FindAsync(new[] { id }, ct);
            if (entity is null) return false;

            _db.Set<T>().Remove(entity);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public Task<int> DeleteWhereAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return _db.Set<T>().Where(predicate).ExecuteDeleteAsync(ct);
        }

        // ---------- Stored procedures ----------
        public async Task<StoredProcedureResult> ExecuteStoredProcedureAsync(
            string procedureName,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default)
        {
            var sqlParams = BuildParameters(parameters);
            var rows = await _db.Database.ExecuteSqlRawAsync(BuildExecSql(procedureName, sqlParams), sqlParams, ct);
            return new StoredProcedureResult { RowsAffected = rows, Outputs = ReadOutputs(sqlParams) };
        }

        public async Task<List<T>> QueryStoredProcedureAsync<T>(
            string procedureName,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default)
        {
            var sqlParams = BuildParameters(parameters);
            return await _db.Database
                .SqlQueryRaw<T>(BuildExecSql(procedureName, sqlParams), sqlParams)
                .ToListAsync(ct);
        }

        public async Task<PagedResult<T>> QueryStoredProcedurePagedAsync<T>(
            string procedureName,
            PagedRequest request,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var all = (parameters ?? Enumerable.Empty<StoredProcedureParameter>()).Concat(new[]
            {
                new StoredProcedureParameter("PageNumber", request.PageNumber),
                new StoredProcedureParameter("PageSize", request.PageSize),
                new StoredProcedureParameter("TotalCount", null, ParameterDirection.Output, DbType.Int32)
            });

            var sqlParams = BuildParameters(all);
            var items = await _db.Database
                .SqlQueryRaw<T>(BuildExecSql(procedureName, sqlParams), sqlParams)
                .ToListAsync(ct);

            // Output values are only populated after the result set has been fully read.
            var total = ReadOutputs(sqlParams)["TotalCount"];

            return new PagedResult<T>
            {
                Items = items,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalCount = total is int i ? i : 0
            };
        }

        // ---------- Transaction ----------
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(action);

            // The SQL Server retry strategy requires user transactions to run inside the strategy.
            var strategy = _db.Database.CreateExecutionStrategy();
            return strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                await action(ct);
                await tx.CommitAsync(ct);
            });
        }

        // ---------- Helpers ----------
        private IQueryable<T> ApplyOrder<T>(IQueryable<T> query, Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy) where T : class
        {
            if (orderBy is not null) return orderBy(query);

            var key = _db.Model.FindEntityType(typeof(T))?.FindPrimaryKey()
                ?? throw new InvalidOperationException(
                    $"'{typeof(T).Name}' has no primary key; supply an orderBy to page it.");

            IOrderedQueryable<T>? ordered = null;
            foreach (var property in key.Properties)
            {
                var name = property.Name;
                ordered = ordered is null
                    ? query.OrderBy(e => EF.Property<object>(e, name))
                    : ordered.ThenBy(e => EF.Property<object>(e, name));
            }
            return ordered!;
        }

        private static SqlParameter[] BuildParameters(IEnumerable<StoredProcedureParameter>? parameters)
        {
            if (parameters is null) return Array.Empty<SqlParameter>();

            return parameters.Select(p =>
            {
                var name = p.Name.TrimStart('@');
                if (!IdentifierRegex.IsMatch(name))
                    throw new ArgumentException($"Invalid parameter name '{p.Name}'.", nameof(parameters));

                var sqlParam = new SqlParameter("@" + name, p.Value ?? DBNull.Value) { Direction = p.Direction };
                if (p.DbType is { } dbType) sqlParam.DbType = dbType;
                if (p.Size is { } size) sqlParam.Size = size;
                return sqlParam;
            }).ToArray();
        }

        private static string BuildExecSql(string procedureName, SqlParameter[] parameters)
        {
            if (string.IsNullOrWhiteSpace(procedureName) || !ProcedureNameRegex.IsMatch(procedureName))
                throw new ArgumentException($"Invalid stored procedure name '{procedureName}'.", nameof(procedureName));

            // Procedure name can't be parameterized, so it is validated above and bracket-quoted here.
            var sb = new StringBuilder("EXEC ")
                .Append(string.Join('.', procedureName.Split('.').Select(part => $"[{part}]")));

            for (var i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                sb.Append(i == 0 ? " " : ", ").Append(p.ParameterName).Append(" = ").Append(p.ParameterName);
                if (p.Direction != ParameterDirection.Input) sb.Append(" OUTPUT");
            }
            return sb.ToString();
        }

        private static Dictionary<string, object?> ReadOutputs(SqlParameter[] parameters)
            => parameters
                .Where(p => p.Direction != ParameterDirection.Input)
                .ToDictionary(p => p.ParameterName.TrimStart('@'), p => p.Value is DBNull ? null : p.Value);

        private static readonly Regex IdentifierRegex =
            new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        private static readonly Regex ProcedureNameRegex =
            new(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*){0,2}$", RegexOptions.CultureInvariant);
    }
}
