// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Tenancy;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleEntityFrameworkCoreReadModelTombstones.given;

public class chronicle_databases_in_sqlite : Specification
{
    protected string _directory;
    protected ChronicleEntityFrameworkCoreReadModelTombstones _tombstones;
    protected SqliteConnection _readModels;

    void Establish()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"arc-tombstones-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        var options = Substitute.For<IOptionsMonitor<EntityFrameworkCoreOptions>>();
        options.CurrentValue.Returns(new EntityFrameworkCoreOptions
        {
            ReadModelTombstonesConnectionString = $"Data Source={Path.Combine(_directory, "chronicle+es+bank+{namespace}.db")}"
        });
        var tenants = Substitute.For<ITenantIdAccessor>();
        tenants.Current.Returns(TenantId.Default);
        _tombstones = new(options, tenants);
        _readModels = new SqliteConnection("Data Source=:memory:");
    }

    void Destroy()
    {
        _readModels.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    /// <summary>
    /// Creates the database and tombstone table Chronicle creates for a rehearsal or branch, with one tombstone.
    /// </summary>
    /// <param name="database">The file name of the event store database.</param>
    /// <param name="table">The name of the tombstone table.</param>
    /// <param name="suffix">The suffix of the read models of the rehearsal or branch.</param>
    /// <param name="key">The canonical key of the removed instance.</param>
    protected void RecordTombstone(string database, string table, string suffix, string key)
    {
        using var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, database)}");
        connection.Open();
        using var create = connection.CreateCommand();
#pragma warning disable CA2100 // The table name is one of the specification's own constants
        create.CommandText = $"CREATE TABLE \"{table}\" (\"Suffix\" TEXT NOT NULL, \"Container\" TEXT NOT NULL, \"KeyHash\" TEXT NOT NULL, \"Key\" TEXT NOT NULL)";
        create.ExecuteNonQuery();
        using var insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO \"{table}\" VALUES (@suffix, 'Accounts', 'hash', @key)";
#pragma warning restore CA2100
        insert.Parameters.AddWithValue("@suffix", suffix);
        insert.Parameters.AddWithValue("@key", key);
        insert.ExecuteNonQuery();
    }
}
