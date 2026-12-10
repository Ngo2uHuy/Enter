using System.Data.Common;
using Erp.BuildingBlocks.Scope;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// Set tenant context transaction-local bằng <c>set_config(..., true)</c> ngay sau BEGIN (ARCH §3.5, BLUEPRINT §6):
/// tương thích PgBouncer transaction pooling, tự reset khi commit/rollback. Thiếu scope → ném lỗi (fail-closed).
/// </summary>
public sealed class TenantContextInterceptor : DbTransactionInterceptor
{
    public static readonly TenantContextInterceptor Instance = new();

    private const string SetContextSql =
        "SELECT set_config('erp.tenant_id', @tenant, true), set_config('erp.company_ids', @companies, true), "
        + "set_config('erp.principal', @principal, true), set_config('erp.correlation_id', @correlation, true), set_config('erp.cell_id', @cell, true)";

    private const string SetContextReadOnlySql =
        "SET TRANSACTION READ ONLY; SELECT set_config('erp.tenant_id', @tenant, true), set_config('erp.company_ids', @companies, true), "
        + "set_config('erp.principal', @principal, true), set_config('erp.correlation_id', @correlation, true), set_config('erp.cell_id', @cell, true)";

    private TenantContextInterceptor()
    {
    }

    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        using var command = CreateCommand(connection, result, eventData.Context);
        command.ExecuteNonQuery();
        return result;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        await using var command = CreateCommand(connection, result, eventData.Context);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction transaction, Microsoft.EntityFrameworkCore.DbContext? context)
    {
        var erp = context as ErpDbContext ?? throw new InvalidOperationException("Interceptor chỉ dùng cho ErpDbContext.");
        var scope = erp.EffectiveScope ?? throw new InvalidOperationException("Không có execution scope: từ chối mở transaction (fail-closed).");

        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = erp.ReadOnlyTransaction ? SetContextReadOnlySql : SetContextSql;
        Add(command, "tenant", scope.Tenant?.ToString() ?? string.Empty);
        Add(command, "companies", scope.Company?.ToString() ?? string.Empty);
        Add(command, "principal", scope.User?.ToString() ?? scope.ClientId ?? string.Empty);
        Add(command, "correlation", scope.CorrelationId);
        Add(command, "cell", scope.CellId ?? string.Empty);
        return command;
    }

    private static void Add(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

/// <summary>Chặn mọi command EF chạy ngoài transaction tường minh (không có đường đọc né RLS context).</summary>
public sealed class ExplicitTransactionGuardInterceptor : DbCommandInterceptor
{
    public static readonly ExplicitTransactionGuardInterceptor Instance = new();

    private ExplicitTransactionGuardInterceptor()
    {
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Ensure(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Ensure(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Ensure(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Ensure(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Ensure(command);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Ensure(command);
        return ValueTask.FromResult(result);
    }

    private static void Ensure(DbCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Transaction is null)
        {
            throw new InvalidOperationException("Truy vấn ngoài transaction tường minh bị chặn (tenant context fail-closed).");
        }
    }
}
