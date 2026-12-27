// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.EntityFrameworkCore.Overlays;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Overlays.for_ReadModelOverlayInterceptor.given;

#pragma warning disable CA2100 // The statements are constants of the specification.

[Collection(PostgreSqlCollection.Name)]
public class accounts_in_postgresql(PostgreSqlFixture fixture) : Specification
{
    protected AccountsDbContext _context;
    string _connectionString;

    void Establish()
    {
        var database = $"overlay_{Guid.NewGuid():N}";
        Execute(fixture.ConnectionString, $"CREATE DATABASE \"{database}\"");
        _connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = database }.ConnectionString;
        Execute(_connectionString, "CREATE TABLE \"Accounts\" (\"Id\" uuid NOT NULL PRIMARY KEY, \"Name\" text NOT NULL, \"Balance\" integer NOT NULL)");
        Execute(_connectionString, "CREATE TABLE \"Accounts~staging\" (\"Id\" uuid NOT NULL PRIMARY KEY, \"Name\" text NOT NULL, \"Balance\" integer NOT NULL)");
        Execute(_connectionString, $"INSERT INTO \"Accounts\" VALUES ('{Ids.Alpha}', 'Alpha', 150), ('{Ids.Bravo}', 'Bravo', 200), ('{Ids.Charlie}', 'Charlie', 300), ('{Ids.Echo}', 'Echo', 120)");
        Execute(_connectionString, $"INSERT INTO \"Accounts~staging\" VALUES ('{Ids.Bravo}', 'Bravo', 10), ('{Ids.Delta}', 'Delta', 500)");

        DatabaseProviders.Register(new PostgreSqlDatabaseProvider());

        var overlays = Substitute.For<IReadModelOverlays>();
        overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")));
        var tombstones = Substitute.For<IEntityFrameworkCoreReadModelTombstones>();
        tombstones.GetRemoved(Arg.Any<DbConnection>(), ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "Accounts", Arg.Any<CancellationToken>()).Returns([Ids.Charlie.ToString()]);

        var options = new DbContextOptionsBuilder<AccountsDbContext>()
            .UseNpgsql(_connectionString)
            .AddInterceptors(new ReadModelOverlayInterceptor(overlays, tombstones))
            .Options;
        _context = new AccountsDbContext(options);
    }

    void Destroy() => _context.Dispose();

    static void Execute(string connectionString, string sql)
    {
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public static class Ids
    {
        public static readonly Guid Alpha = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        public static readonly Guid Bravo = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2);
        public static readonly Guid Charlie = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3);
        public static readonly Guid Delta = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4);
        public static readonly Guid Echo = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5);
    }

    public class Account
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Balance { get; set; }
    }

    public class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
    {
        public DbSet<Account> Accounts => Set<Account>();
    }
}
