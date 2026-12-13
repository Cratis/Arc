// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays;

/// <summary>
/// Locates the tombstones Chronicle keeps for a layer of a read model overlay in a relational database.
/// </summary>
/// <remarks>
/// <para>
/// Chronicle keeps them with the event store data of the layer, in its <c>BranchTombstones</c> table:
/// </para>
/// <list type="bullet">
/// <item><description>a rehearsal: <c>BranchTombstones</c> in a database of its own, the namespace's database name followed by <c>~{rehearsal}</c>;</description></item>
/// <item><description>a branch of production: <c>BranchTombstones~{branch}</c> in the namespace's database;</description></item>
/// <item><description>a branch of a rehearsal: <c>BranchTombstones~{branch}</c> in the rehearsal's database.</description></item>
/// </list>
/// <para>
/// A rehearsal database name too long for PostgreSQL (63 bytes) or SQL Server (128 characters) is clipped and keeps a
/// hash and the whole suffix, <c>{clipped}~{hash}~{rehearsal}</c>, the way Chronicle shortens it. With SQLite the file name
/// gets the suffix before its extension.
/// </para>
/// </remarks>
public static class ChronicleTombstoneLocation
{
    /// <summary>
    /// The name of the table Chronicle keeps the tombstones in.
    /// </summary>
    public const string TableName = "BranchTombstones";

    /// <summary>
    /// The placeholder for the namespace in the connection string.
    /// </summary>
    public const string NamespacePlaceholder = "{namespace}";

    /// <summary>
    /// Derive the connection string of a namespace's event store database from Chronicle's storage configuration.
    /// </summary>
    /// <param name="connectionDetails">The connection details Chronicle stores its data with, <c>Cratis:Chronicle:Storage:ConnectionDetails</c>.</param>
    /// <param name="eventStore">The name of the event store.</param>
    /// <returns>The connection string with <see cref="NamespacePlaceholder"/> for the namespace, or <see langword="null"/> when
    /// Chronicle does not store its data in a relational database.</returns>
    /// <remarks>
    /// Chronicle names a namespace's database after the configured database: <c>{database}+es+{event store}+{namespace}</c>.
    /// With SQLite the file name gets the same suffix before its extension.
    /// </remarks>
    public static string? TemplateFrom(string? connectionDetails, string? eventStore)
    {
        if (string.IsNullOrWhiteSpace(connectionDetails) || string.IsNullOrWhiteSpace(eventStore))
        {
            return null;
        }

        DatabaseType databaseType;
        try
        {
            databaseType = connectionDetails.GetDatabaseType();
        }
        catch (UnsupportedDatabaseType)
        {
            return null;
        }

        var suffix = $"+es+{eventStore}+{NamespacePlaceholder}";
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionDetails };
        if (databaseType == DatabaseType.Sqlite)
        {
            var key = builder.ContainsKey("Data Source") ? "Data Source" : "Filename";
            if (builder.TryGetValue(key, out var file) && file?.ToString() is { Length: > 0 } path)
            {
                var name = $"{Path.GetFileNameWithoutExtension(path)}{suffix}{Path.GetExtension(path)}";
                builder[key] = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, name);
            }

            return builder.ConnectionString;
        }

        var databaseKey = databaseType == DatabaseType.SqlServer && builder.ContainsKey("Initial Catalog") ? "Initial Catalog" : "Database";
        if (builder.TryGetValue(databaseKey, out var database) && database?.ToString() is { Length: > 0 } databaseName)
        {
            builder[databaseKey] = $"{databaseName}{suffix}";
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Get the connection string of the database holding the tombstones of a layer.
    /// </summary>
    /// <param name="template">The connection string of a namespace's event store database, with <see cref="NamespacePlaceholder"/> for the namespace.</param>
    /// <param name="namespace">The namespace production works in: the tenant, or <c>Default</c>.</param>
    /// <param name="layer">The <see cref="ReadModelOverlayLayer"/>.</param>
    /// <returns>The connection string.</returns>
    public static string ConnectionStringFor(string template, string @namespace, ReadModelOverlayLayer layer)
    {
        var connectionString = template.Replace(NamespacePlaceholder, @namespace, StringComparison.Ordinal);
        if (layer.Rehearsal is not { } rehearsal)
        {
            return connectionString;
        }

        var databaseType = connectionString.GetDatabaseType();
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        if (databaseType == DatabaseType.Sqlite)
        {
            var key = builder.ContainsKey("Data Source") ? "Data Source" : "Filename";
            if (builder.TryGetValue(key, out var file) && file?.ToString() is { Length: > 0 } path)
            {
                var name = $"{Path.GetFileNameWithoutExtension(path)}{ReadModelOverlay.Separator}{rehearsal}{Path.GetExtension(path)}";
                builder[key] = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, name);
            }

            return builder.ConnectionString;
        }

        var databaseKey = databaseType == DatabaseType.SqlServer && builder.ContainsKey("Initial Catalog") ? "Initial Catalog" : "Database";
        if (builder.TryGetValue(databaseKey, out var database) && database?.ToString() is { Length: > 0 } databaseName)
        {
            builder[databaseKey] = OverlayTableNames.For(databaseName, rehearsal, databaseType);
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Get the name of the table holding the tombstones of a layer.
    /// </summary>
    /// <param name="layer">The <see cref="ReadModelOverlayLayer"/>.</param>
    /// <param name="databaseType">The <see cref="DatabaseType"/>.</param>
    /// <returns><c>BranchTombstones</c> for a rehearsal; <c>BranchTombstones~{branch}</c> for a branch.</returns>
    public static string TableFor(ReadModelOverlayLayer layer, DatabaseType databaseType) =>
        layer.Branch is { } branch ? OverlayTableNames.For(TableName, branch, databaseType) : TableName;
}
