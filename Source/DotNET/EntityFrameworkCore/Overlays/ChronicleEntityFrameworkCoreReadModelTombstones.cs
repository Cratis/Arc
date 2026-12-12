// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Represents an implementation of <see cref="IEntityFrameworkCoreReadModelTombstones"/> that reads the tombstones Chronicle
/// keeps in its <c>BranchTombstones</c> table.
/// </summary>
/// <param name="options">The <see cref="EntityFrameworkCoreOptions"/> holding <see cref="EntityFrameworkCoreOptions.ReadModelTombstonesConnectionString"/>.</param>
/// <param name="tenants">The <see cref="ITenantIdAccessor"/> giving the tenant, and with it the namespace.</param>
/// <remarks>
/// Chronicle keeps the tombstones of a namespace in the database of the namespace, not in the read model database. Its
/// connection string is <see cref="EntityFrameworkCoreOptions.ReadModelTombstonesConnectionString"/>, where
/// <c>{namespace}</c> stands for the namespace: the tenant, or <c>Default</c>. Without it, no instance is hidden.
/// </remarks>
[IgnoreConvention]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The SQL is constant apart from the quoting of the provider; the values are parameters.")]
public class ChronicleEntityFrameworkCoreReadModelTombstones(IOptionsMonitor<EntityFrameworkCoreOptions> options, ITenantIdAccessor tenants) : IEntityFrameworkCoreReadModelTombstones
{
    /// <summary>
    /// The name of the table Chronicle keeps the tombstones in.
    /// </summary>
    public const string TableName = "BranchTombstones";

    /// <summary>
    /// The placeholder for the namespace in the connection string.
    /// </summary>
    public const string NamespacePlaceholder = "{namespace}";

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> GetRemoved(DbConnection readModels, string suffix, string table, CancellationToken cancellationToken = default)
    {
        var connectionString = options.CurrentValue.ReadModelTombstonesConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return [];
        }

        var tenant = tenants.Current;
        var @namespace = tenant.IsDefault ? "Default" : tenant.Value;
        await using var connection = (DbConnection)Activator.CreateInstance(readModels.GetType())!;
        connection.ConnectionString = connectionString.Replace(NamespacePlaceholder, @namespace, StringComparison.Ordinal);
        await connection.OpenAsync(cancellationToken);

        var (open, close) = connection.GetType().Name.StartsWith("Sql", StringComparison.Ordinal) && !connection.GetType().Name.StartsWith("Sqlite", StringComparison.Ordinal)
            ? ('[', ']')
            : ('"', '"');
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {open}Key{close} FROM {open}{TableName}{close} WHERE {open}Suffix{close} = @suffix AND {open}Container{close} = @container";
        AddParameter(command, "@suffix", suffix);
        AddParameter(command, "@container", table);

        var keys = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            keys.Add(reader.GetString(0));
        }

        return keys;
    }

    static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
