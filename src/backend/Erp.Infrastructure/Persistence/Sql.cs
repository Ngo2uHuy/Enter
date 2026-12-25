using System.Data.Common;
using Erp.BuildingBlocks.Analysis;
using Erp.BuildingBlocks.Paging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace Erp.Infrastructure.Persistence;

/// <summary>Tham số SQL; kiểu tường minh bắt buộc khi giá trị có thể null hoặc là jsonb/mảng.</summary>
public readonly record struct SqlParam(string Name, object? Value, NpgsqlDbType? Type = null)
{
    public static SqlParam Json(string name, string? json) => new(name, json, NpgsqlDbType.Jsonb);

    public static SqlParam Text(string name, string? value) => new(name, value, NpgsqlDbType.Text);

    public static SqlParam Uuid(string name, Guid? value) => new(name, value, NpgsqlDbType.Uuid);

    public static SqlParam Date(string name, DateOnly? value) => new(name, value, NpgsqlDbType.Date);

    public static SqlParam Timestamp(string name, DateTimeOffset? value) => new(name, value?.ToUniversalTime(), NpgsqlDbType.TimestampTz);
}

/// <summary>
/// ADO helper trên connection/transaction hiện hành của ErpDbContext: SQL hằng (ERP0004 kiểm call site qua [ConstantSql])
/// + parameter; từ chối chạy khi không có transaction tường minh.
/// </summary>
public static class Sql
{
    [AllowlistedBypass("Helper trung tâm: call site bị analyzer ERP0004 buộc truyền SQL hằng qua [ConstantSql].")]
    public static DbCommand Command(this ErpDbContext db, [ConstantSql] string sql, params SqlParam[] parameters)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(parameters);
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("SQL ngoài transaction tường minh bị chặn (tenant context fail-closed).");

        var command = (NpgsqlCommand)db.Database.GetDbConnection().CreateCommand();
        command.Transaction = (NpgsqlTransaction)transaction.GetDbTransaction();
        command.CommandText = sql;
        foreach (var p in parameters)
        {
            var parameter = p.Type is { } type ? new NpgsqlParameter(p.Name, type) : new NpgsqlParameter { ParameterName = p.Name };
            parameter.Value = p.Value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    public static async Task<int> ExecuteAsync(this ErpDbContext db, [ConstantSql] string sql, CancellationToken cancellationToken, params SqlParam[] parameters)
    {
        await using var command = db.Command(sql, parameters);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<List<T>> QueryAsync<T>(this ErpDbContext db, [ConstantSql] string sql, Func<DbDataReader, T> map, CancellationToken cancellationToken, params SqlParam[] parameters)
    {
        ArgumentNullException.ThrowIfNull(map);
        await using var command = db.Command(sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var list = new List<T>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(map(reader));
        }

        return list;
    }

    /// <summary>
    /// Truy vấn một trang keyset: SQL MUST có <c>LIMIT @lim</c>; helper tự truyền Limit + 1 và dựng nextCursor từ dòng cuối.
    /// </summary>
    public static async Task<PagedResult<T>> QueryPageAsync<T>(this ErpDbContext db, [ConstantSql] string sql, Func<DbDataReader, (T Item, string Cursor)> map, PageRequest page, CancellationToken cancellationToken, params SqlParam[] parameters)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(parameters);
        var all = new SqlParam[parameters.Length + 1];
        parameters.CopyTo(all, 0);
        all[^1] = new SqlParam("lim", page.FetchLimit);
        var rows = await db.QueryAsync(sql, map, cancellationToken, all).ConfigureAwait(false);
        return PageBuilder.Build(rows, page, r => r.Item, r => r.Cursor);
    }

    public static async Task<T?> QuerySingleOrDefaultAsync<T>(this ErpDbContext db, [ConstantSql] string sql, Func<DbDataReader, T> map, CancellationToken cancellationToken, params SqlParam[] parameters)
    {
        var rows = await db.QueryAsync(sql, map, cancellationToken, parameters).ConfigureAwait(false);
        return rows.Count switch
        {
            0 => default,
            1 => rows[0],
            _ => throw new InvalidOperationException("Truy vấn trả nhiều hơn một dòng."),
        };
    }

    public static Guid? GetNullableGuid(this DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetGuid(ordinal);
    }

    public static string? GetNullableString(this DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    public static DateTimeOffset? GetNullableTimestamp(this DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateTimeOffset>(ordinal);
    }

    public static DateOnly? GetNullableDate(this DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateOnly>(ordinal);
    }
}
