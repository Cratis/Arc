// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor.given;

public class accounts_in_production_and_a_rehearsal : Specification
{
    protected SqliteConnection _connection;
    protected IReadModelOverlays _overlays;
    protected IEntityFrameworkCoreReadModelTombstones _tombstones;
    protected AccountsDbContext _context;

    void Establish()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        Execute("CREATE TABLE \"Accounts\" (\"Id\" TEXT NOT NULL PRIMARY KEY, \"Name\" TEXT NOT NULL, \"Balance\" INTEGER NOT NULL)");
        Execute("CREATE TABLE \"Accounts~staging\" (\"Id\" TEXT NOT NULL PRIMARY KEY, \"Name\" TEXT NOT NULL, \"Balance\" INTEGER NOT NULL)");
        Execute("INSERT INTO \"Accounts\" VALUES ('a1', 'Alpha', 150), ('a2', 'Bravo', 200), ('a3', 'Charlie', 300), ('a5', 'Echo', 120)");
        Execute("INSERT INTO \"Accounts~staging\" VALUES ('a2', 'Bravo', 10), ('a4', 'Delta', 500)");

        _overlays = Substitute.For<IReadModelOverlays>();
        _overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")));
        _tombstones = Substitute.For<IEntityFrameworkCoreReadModelTombstones>();
        _tombstones.GetRemoved(Arg.Any<DbConnection>(), ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "Accounts", Arg.Any<CancellationToken>()).Returns(["a3"]);

        var options = new DbContextOptionsBuilder<AccountsDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new ReadModelOverlayInterceptor(_overlays, _tombstones))
            .Options;
        _context = new AccountsDbContext(options);
    }

    void Destroy()
    {
        _context.Dispose();
        _connection.Dispose();
    }

#pragma warning disable CA2100 // The statements are the constants above.
    void Execute(string sql)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
#pragma warning restore CA2100

    public class Account
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Balance { get; set; }
    }

    public class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : DbContext(options)
    {
        public DbSet<Account> Accounts => Set<Account>();
    }
}
