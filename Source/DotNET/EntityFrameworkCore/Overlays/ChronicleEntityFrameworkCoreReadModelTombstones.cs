// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Represents an implementation of <see cref="IEntityFrameworkCoreReadModelTombstones"/> that reads the tombstones Chronicle
/// keeps in its <c>BranchTombstones</c> table.
/// </summary>
/// <param name="options">The <see cref="EntityFrameworkCoreOptions"/> holding <see cref="EntityFrameworkCoreOptions.ReadModelTombstonesConnectionString"/>.</param>
/// <param name="tenants">The <see cref="ITenantIdAccessor"/> giving the tenant, and with it the namespace.</param>
/// <param name="chronicle">The <see cref="ChronicleStorageConfiguration"/>, when the application uses Chronicle.</param>
/// <remarks>
/// Chronicle keeps the tombstones with the event store data of a rehearsal or branch, not in the read model database; see
/// <see cref="ChronicleTombstoneLocation"/>. The connection string of a namespace's event store database is
/// <see cref="EntityFrameworkCoreOptions.ReadModelTombstonesConnectionString"/>, where <c>{namespace}</c> stands for the
/// namespace: the tenant, or <c>Default</c>. Without it, it is derived from Chronicle's storage configuration when the
/// application has it (<see cref="ChronicleTombstoneLocation.TemplateFrom"/>). Without either, no instance is hidden.
/// Chronicle creates the database and table of a rehearsal or branch when it is registered or started; until then nothing
/// has been removed.
/// </remarks>
[IgnoreConvention]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The SQL is constant apart from the quoting of the provider and the table name derived from the branch suffix; the values are parameters.")]
public class ChronicleEntityFrameworkCoreReadModelTombstones(IOptionsMonitor<EntityFrameworkCoreOptions> options, ITenantIdAccessor tenants, ChronicleStorageConfiguration? chronicle = null) : IEntityFrameworkCoreReadModelTombstones
{
    /// <summary>
    /// The name of the table Chronicle keeps the tombstones in.
    /// </summary>
    public const string TableName = ChronicleTombstoneLocation.TableName;

    /// <summary>
    /// The placeholder for the namespace in the connection string.
    /// </summary>
    public const string NamespacePlaceholder = ChronicleTombstoneLocation.NamespacePlaceholder;

    const string PostgreSqlUnknownDatabase = "3D000";
    const string PostgreSqlUnknownTable = "42P01";
    const int SqlServerCannotOpenDatabase = 4060;
    const int SqlServerUnknownObject = 208;
    const int SqliteError = 1;

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> GetRemoved(DbConnection readModels, ReadModelOverlayLayer layer, string table, CancellationToken cancellationToken = default)
    {
        var template = options.CurrentValue.ReadModelTombstonesConnectionString;
        if (string.IsNullOrWhiteSpace(template))
        {
            template = ChronicleTombstoneLocation.TemplateFrom(chronicle?.ConnectionDetails, chronicle?.EventStore);
        }

        if (string.IsNullOrWhiteSpace(template))
        {
            return [];
        }

        try
        {
            return await Read(readModels, template, layer, table, cancellationToken);
        }
        catch (DbException exception) when (IsMissing(exception))
        {
            return [];
        }
    }

    static bool IsMissing(DbException exception) => exception switch
    {
        PostgresException postgres => string.Equals(postgres.SqlState, PostgreSqlUnknownDatabase, StringComparison.Ordinal) ||
                                      string.Equals(postgres.SqlState, PostgreSqlUnknownTable, StringComparison.Ordinal),
        SqlException sql => sql.Errors.Cast<SqlError>().Any(_ => _.Number is SqlServerCannotOpenDatabase or SqlServerUnknownObject),
        SqliteException sqlite => sqlite.SqliteErrorCode == SqliteError && sqlite.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    async Task<IReadOnlyCollection<string>> Read(DbConnection readModels, string template, ReadModelOverlayLayer layer, string table, CancellationToken cancellationToken)
    {
        var tenant = tenants.Current;
        var connectionString = ChronicleTombstoneLocation.ConnectionStringFor(template, tenant.IsDefault ? "Default" : tenant.Value, layer);
        var databaseType = connectionString.GetDatabaseType();
        await using var connection = DbProviderFactories.GetFactory(readModels)?.CreateConnection() ?? throw new UnsupportedDatabaseType();
        connection.ConnectionString = connectionString;
        await connection.OpenAsync(cancellationToken);

        var (open, close) = databaseType == DatabaseType.SqlServer ? ('[', ']') : ('"', '"');
        var tombstones = ChronicleTombstoneLocation.TableFor(layer, databaseType);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {open}Key{close} FROM {open}{tombstones}{close} WHERE {open}Suffix{close} = @suffix AND {open}Container{close} = @container";
        AddParameter(command, "@suffix", layer.Suffix);
        AddParameter(command, "@container", table);

        var keys = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            keys.Add(reader.GetString(0));
        }

        return keys;
    }
}
