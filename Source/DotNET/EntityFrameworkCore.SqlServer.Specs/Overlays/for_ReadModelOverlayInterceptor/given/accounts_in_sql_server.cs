// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Overlays;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.EntityFrameworkCore.SqlServer.Overlays.for_ReadModelOverlayInterceptor.given;

#pragma warning disable CA2100 // The statements are constants of the specification.

/// <summary>
/// Accounts as Chronicle projects them into SQL Server: production's table, the rehearsal's table, and the rehearsal's
/// own event store database holding the tombstone of the account the rehearsal removed. The queries read the tombstones
/// where Chronicle keeps them, derived from its storage configuration.
/// </summary>
/// <param name="fixture">The <see cref="SqlServerFixture"/>.</param>
public class accounts_in_sql_server(SqlServerFixture fixture) : Specification
{
    protected const string RemovedPosition = "~k1:4:acme1:2";
    protected const string KeptPosition = "~k1:4:acme1:1";

    protected AccountsDbContext _context;
    string _database;
    string _rehearsalDatabase;

    async Task Establish()
    {
        var id = Guid.NewGuid().ToString("N");
        _database = $"overlay_{id}";
        var cluster = $"chronicle_{id}";
        _rehearsalDatabase = $"{cluster}+es+bank+Default~staging";
        var readModels = ConnectionStringFor(_database);
        await Execute(fixture.ConnectionString, $"CREATE DATABASE [{_database}]");
        await Execute(fixture.ConnectionString, $"CREATE DATABASE [{_rehearsalDatabase}]");
        await Execute(readModels, "CREATE TABLE [Accounts] ([Id] uniqueidentifier NOT NULL PRIMARY KEY, [Name] nvarchar(200) NOT NULL, [Balance] int NOT NULL)");
        await Execute(readModels, "CREATE TABLE [Accounts~staging] ([Id] uniqueidentifier NOT NULL PRIMARY KEY, [Name] nvarchar(200) NOT NULL, [Balance] int NOT NULL)");
        await Execute(readModels, $"INSERT INTO [Accounts] VALUES ('{Ids.Alpha}', N'Alpha', 150), ('{Ids.Bravo}', N'Bravo', 200), ('{Ids.Charlie}', N'Charlie', 300), ('{Ids.Echo}', N'Echo', 120)");
        await Execute(readModels, $"INSERT INTO [Accounts~staging] VALUES ('{Ids.Bravo}', N'Bravo', 10), ('{Ids.Delta}', N'Delta', 500)");
        await Execute(readModels, "CREATE TABLE [Positions] ([Id] nvarchar(200) NOT NULL PRIMARY KEY, [Quantity] int NOT NULL, [__compositeKey] nvarchar(850) NULL)");
        await Execute(readModels, "CREATE TABLE [Positions~staging] ([Id] nvarchar(200) NOT NULL PRIMARY KEY, [Quantity] int NOT NULL, [__compositeKey] nvarchar(850) NULL)");
        await Execute(readModels, $"INSERT INTO [Positions] VALUES (N'acme_1', 10, N'{KeptPosition}'), (N'acme_2', 20, N'{RemovedPosition}')");
        await Execute(ConnectionStringFor(_rehearsalDatabase), "CREATE TABLE [BranchTombstones] ([Suffix] nvarchar(64) NOT NULL, [Container] nvarchar(200) NOT NULL, [KeyHash] nvarchar(64) NOT NULL, [Key] nvarchar(max) NOT NULL)");
        await Execute(ConnectionStringFor(_rehearsalDatabase), $"INSERT INTO [BranchTombstones] VALUES (N'staging', N'Accounts', N'hash', N'{Ids.Charlie}'), (N'staging', N'Positions', N'hash', N'{RemovedPosition}')");

        DatabaseProviders.Register(new SqlServerDatabaseProvider());

        var overlays = Substitute.For<IReadModelOverlays>();
        overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")));
        var options = Substitute.For<IOptionsMonitor<EntityFrameworkCoreOptions>>();
        options.CurrentValue.Returns(new EntityFrameworkCoreOptions());
        var tenants = Substitute.For<ITenantIdAccessor>();
        tenants.Current.Returns(TenantId.Default);
        var tombstones = new ChronicleEntityFrameworkCoreReadModelTombstones(options, tenants, new ChronicleStorageConfiguration("bank", ConnectionStringFor(cluster)));

        var contextOptions = new DbContextOptionsBuilder<AccountsDbContext>()
            .UseSqlServer(readModels)
            .AddInterceptors(new ReadModelOverlayInterceptor(overlays, tombstones))
            .Options;
        _context = new AccountsDbContext(contextOptions);
    }

    async Task Destroy()
    {
        await _context.DisposeAsync();
        SqlConnection.ClearAllPools();
        await Execute(fixture.ConnectionString, $"DROP DATABASE [{_database}]");
        await Execute(fixture.ConnectionString, $"DROP DATABASE [{_rehearsalDatabase}]");
    }

    string ConnectionStringFor(string database) => new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = database }.ConnectionString;

    static async Task Execute(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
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

    public class Position
    {
        public string Id { get; set; } = string.Empty;
        public int Quantity { get; set; }
    }

    public class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
    {
        public DbSet<Account> Accounts => Set<Account>();

        public DbSet<Position> Positions => Set<Position>();
    }
}
