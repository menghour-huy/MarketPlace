using System.Linq.Expressions;
using Market.API.Application.Common.Models;

namespace Market.API.Application.Common.Interfaces
{
    /// <summary>
    /// Single entry point for data access: ORM insert/update/delete/query, pagination and stored procedures.
    /// </summary>
    public interface IDataService
    {
        // ---------- ORM: read ----------
        Task<T?> GetByIdAsync<T>(object id, CancellationToken ct = default) where T : class;
        Task<T?> GetByIdAsync<T>(object[] keyValues, CancellationToken ct = default) where T : class;

        Task<T?> FirstOrDefaultAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct = default) where T : class;

        Task<List<T>> GetListAsync<T>(
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken ct = default) where T : class;

        Task<bool> AnyAsync<T>(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) where T : class;
        Task<int> CountAsync<T>(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) where T : class;

        /// <summary>Paged ORM query. Falls back to ordering by primary key when <paramref name="orderBy"/> is null.</summary>
        Task<PagedResult<T>> GetPagedAsync<T>(
            PagedRequest request,
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken ct = default) where T : class;

        // ---------- ORM: write (each call saves immediately) ----------
        Task<T> InsertAsync<T>(T entity, CancellationToken ct = default) where T : class;
        Task InsertRangeAsync<T>(IEnumerable<T> entities, CancellationToken ct = default) where T : class;

        Task<T> UpdateAsync<T>(T entity, CancellationToken ct = default) where T : class;
        Task UpdateRangeAsync<T>(IEnumerable<T> entities, CancellationToken ct = default) where T : class;

        Task DeleteAsync<T>(T entity, CancellationToken ct = default) where T : class;

        /// <returns>true when a row was found and deleted.</returns>
        Task<bool> DeleteByIdAsync<T>(object id, CancellationToken ct = default) where T : class;

        /// <summary>Set-based delete (single SQL statement, nothing is loaded). Returns rows deleted.</summary>
        Task<int> DeleteWhereAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct = default) where T : class;

        // ---------- Stored procedures ----------
        /// <summary>Executes a procedure that returns no result set (INSERT/UPDATE/DELETE...).</summary>
        Task<StoredProcedureResult> ExecuteStoredProcedureAsync(
            string procedureName,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default);

        /// <summary>Executes a procedure and maps the result set to <typeparamref name="T"/> (any class with matching column names).</summary>
        Task<List<T>> QueryStoredProcedureAsync<T>(
            string procedureName,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default);

        /// <summary>
        /// Paged stored procedure. The procedure must accept <c>@PageNumber</c>, <c>@PageSize</c> and
        /// <c>@TotalCount INT OUTPUT</c>, and return the rows of the requested page.
        /// </summary>
        Task<PagedResult<T>> QueryStoredProcedurePagedAsync<T>(
            string procedureName,
            PagedRequest request,
            IEnumerable<StoredProcedureParameter>? parameters = null,
            CancellationToken ct = default);

        // ---------- Transaction ----------
        /// <summary>Runs <paramref name="action"/> in one transaction (retry-strategy safe). Commits on success, rolls back on exception.</summary>
        Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
    }
}
