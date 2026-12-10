using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Analysis;
using Erp.BuildingBlocks.Traceability;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Erp.Infrastructure.Persistence.Migrations;

/// <summary>
/// Runner migration SQL-first (BLUEPRINT §6): script nhúng <c>Erp.Migrations.V####__*.sql</c>, chạy tuần tự dưới advisory lock,
/// mỗi script một transaction, checksum chống sửa script đã áp dụng. Script không có header <c>-- run-as: bootstrap</c>
/// chạy dưới <c>SET LOCAL ROLE erp_owner</c> để object thuộc owner (không phải login triển khai).
/// Chỉ gọi từ lệnh <c>Erp.Worker migrate</c> với connection string migration riêng; app runtime không tự migrate.
/// </summary>
[Capability("OPS-01")]
public sealed partial class SqlMigrationRunner(ILogger<SqlMigrationRunner> logger)
{
    private const string ResourcePrefix = "Erp.Migrations.";
    private const long AdvisoryLockKey = 0x4552_504D_4947; // "ERPMIG"

    public sealed record MigrationScript(string Version, string Name, string Sql, string Checksum, bool RunAsBootstrap);

    public static IReadOnlyList<MigrationScript> LoadScripts()
    {
        var assembly = typeof(SqlMigrationRunner).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix + "V", StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => Load(assembly, n))
            .ToList();
    }

    [AllowlistedBypass("Migration runner thực thi script SQL nhúng trong assembly (nguồn kiểm soát bởi repo + harness check-migrations).")]
    public async Task<int> RunAsync(string connectionString, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var scripts = LoadScripts();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await ExecuteAsync(connection, null, "SELECT pg_advisory_lock(" + AdvisoryLockKey + ")", cancellationToken).ConfigureAwait(false);
        try
        {
            await ExecuteAsync(
                connection,
                null,
                "CREATE SCHEMA IF NOT EXISTS erp_migration; "
                + "CREATE TABLE IF NOT EXISTS erp_migration.applied (version text PRIMARY KEY, name text NOT NULL, checksum text NOT NULL, "
                + "applied_at timestamptz NOT NULL DEFAULT now())",
                cancellationToken).ConfigureAwait(false);
            var applied = await LoadAppliedAsync(connection, cancellationToken).ConfigureAwait(false);

            var count = 0;
            foreach (var script in scripts)
            {
                if (applied.TryGetValue(script.Version, out var checksum))
                {
                    if (!string.Equals(checksum, script.Checksum, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"Migration {script.Version} đã áp dụng nhưng checksum khác (script bị sửa sau khi phát hành).");
                    }

                    continue;
                }

                await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                if (!script.RunAsBootstrap)
                {
                    await ExecuteAsync(connection, transaction, "SET LOCAL ROLE erp_owner", cancellationToken).ConfigureAwait(false);
                }

                await ExecuteAsync(connection, transaction, script.Sql, cancellationToken).ConfigureAwait(false);
                await ExecuteAsync(connection, transaction, "RESET ROLE", cancellationToken).ConfigureAwait(false);
                await using (var record = new NpgsqlCommand(
                    "INSERT INTO erp_migration.applied (version, name, checksum) VALUES (@version, @name, @checksum)", connection, transaction))
                {
                    record.Parameters.AddWithValue("version", script.Version);
                    record.Parameters.AddWithValue("name", script.Name);
                    record.Parameters.AddWithValue("checksum", script.Checksum);
                    await record.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                LogApplied(logger, script.Version, script.Name);
                count++;
            }

            return count;
        }
        finally
        {
            await ExecuteAsync(connection, null, "SELECT pg_advisory_unlock(" + AdvisoryLockKey + ")", CancellationToken.None).ConfigureAwait(false);
        }
    }

    [AllowlistedBypass("Thực thi script migration nhúng; không nhận input người dùng.")]
    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 0 };
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Dictionary<string, string>> LoadAppliedAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        var applied = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand("SELECT version, checksum FROM erp_migration.applied", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            applied[reader.GetString(0)] = reader.GetString(1);
        }

        return applied;
    }

    private static MigrationScript Load(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Không đọc được resource {resourceName}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var sql = reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
        var fileName = resourceName[ResourcePrefix.Length..^".sql".Length];
        var separator = fileName.IndexOf("__", StringComparison.Ordinal);
        if (separator <= 1)
        {
            throw new InvalidOperationException($"Tên migration sai quy ước V####__name.sql: {resourceName}.");
        }

        var header = sql.Split('\n').TakeWhile(l => l.StartsWith("--", StringComparison.Ordinal));
        var runAsBootstrap = header.Any(l => l.Trim().Equals("-- run-as: bootstrap", StringComparison.Ordinal));
        var checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql)));
        return new MigrationScript(fileName[..separator], fileName[(separator + 2)..], sql, checksum, runAsBootstrap);
    }

    [LoggerMessage(EventId = 9001, Level = LogLevel.Information, Message = "Applied migration {Version} ({Name})")]
    private static partial void LogApplied(ILogger logger, string version, string name);
}
