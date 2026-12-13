// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor.given;

/// <summary>
/// Tables as Chronicle projects a read model with a composite key: the key column holds the flattened key and
/// <c>__compositeKey</c> its canonical encoding, which is also what a tombstone records.
/// </summary>
public class composite_keyed_positions_in_production_and_a_rehearsal : Specification
{
    protected const string RemovedKey = "~k1:4:acme1:2";
    protected const string KeptKey = "~k1:4:acme1:1";

    protected SqliteConnection _connection;
    protected PositionsDbContext _context;

    void Establish()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        Execute("CREATE TABLE \"Positions\" (\"Id\" TEXT NOT NULL PRIMARY KEY, \"Quantity\" INTEGER NOT NULL, \"__compositeKey\" TEXT NULL)");
        Execute("CREATE TABLE \"Positions~staging\" (\"Id\" TEXT NOT NULL PRIMARY KEY, \"Quantity\" INTEGER NOT NULL, \"__compositeKey\" TEXT NULL)");
        Execute($"INSERT INTO \"Positions\" VALUES ('acme_1', 10, '{KeptKey}'), ('acme_2', 20, '{RemovedKey}')");

        var overlays = Substitute.For<IReadModelOverlays>();
        overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")));
        var tombstones = Substitute.For<IEntityFrameworkCoreReadModelTombstones>();
        tombstones.GetRemoved(Arg.Any<DbConnection>(), ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "Positions", Arg.Any<CancellationToken>()).Returns([RemovedKey]);

        var options = new DbContextOptionsBuilder<PositionsDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new ReadModelOverlayInterceptor(overlays, tombstones))
            .Options;
        _context = new PositionsDbContext(options);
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

    public class Position
    {
        public string Id { get; set; } = string.Empty;
        public int Quantity { get; set; }
    }

    public class PositionsDbContext(DbContextOptions<PositionsDbContext> options) : DbContext(options)
    {
        public DbSet<Position> Positions => Set<Position>();
    }
}
