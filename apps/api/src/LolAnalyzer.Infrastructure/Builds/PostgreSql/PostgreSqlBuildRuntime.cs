using Npgsql;

namespace LolAnalyzer.Infrastructure.Builds;

public static class PostgreSqlBuildRuntime
{
    public static NpgsqlDataSource CreateDataSource(PostgreSqlBuildOptions options)
    {
        options.Validate();
        var builder = new NpgsqlConnectionStringBuilder(options.ConnectionString);
        if (options.ReadOnly) builder.Options = $"{builder.Options} -c default_transaction_read_only=on".Trim();
        if (!string.IsNullOrWhiteSpace(options.PasswordFile))
        {
            var password = File.ReadAllText(options.PasswordFile).Trim();
            if (password.Length < 16) throw new InvalidOperationException("PostgreSQL password file is invalid.");
            builder.Password = password;
        }
        return NpgsqlDataSource.Create(builder.ConnectionString);
    }
}

public sealed class PostgreSqlBuildMigrationService(NpgsqlDataSource dataSource)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(hashtext('build-intelligence-migrations'))", connection))
            await acquire.ExecuteNonQueryAsync(cancellationToken);
        try
        {
            await using (var setup = new NpgsqlCommand("CREATE SCHEMA IF NOT EXISTS build_intelligence; CREATE TABLE IF NOT EXISTS build_intelligence.schema_migrations(version integer PRIMARY KEY, applied_at timestamptz NOT NULL DEFAULT now());", connection))
                await setup.ExecuteNonQueryAsync(cancellationToken);
            var assembly = typeof(PostgreSqlBuildMigrationService).Assembly;
            foreach (var name in assembly.GetManifestResourceNames().Where(x => x.Contains("PostgreSql.Migrations", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
            {
                var version = int.Parse(name.Split('.')[^2].Split('_')[0], System.Globalization.CultureInfo.InvariantCulture);
                await using var check = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM build_intelligence.schema_migrations WHERE version=@v)", connection);
                check.Parameters.AddWithValue("v", version);
                if ((bool)(await check.ExecuteScalarAsync(cancellationToken) ?? false)) continue;
                await using var stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                var sql = await reader.ReadToEndAsync(cancellationToken);
                await using var tx = await connection.BeginTransactionAsync(cancellationToken);
                await using (var migration = new NpgsqlCommand(sql, connection, tx)) await migration.ExecuteNonQueryAsync(cancellationToken);
                await using (var record = new NpgsqlCommand("INSERT INTO build_intelligence.schema_migrations(version) VALUES(@v)", connection, tx))
                { record.Parameters.AddWithValue("v", version); await record.ExecuteNonQueryAsync(cancellationToken); }
                await tx.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(hashtext('build-intelligence-migrations'))", connection);
            await release.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }
}
