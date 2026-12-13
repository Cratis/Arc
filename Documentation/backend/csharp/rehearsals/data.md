---
title: Data in a rehearsal
description: How an Arc application with Chronicle keeps a rehearsal's events apart from production's, runs reactors with the rehearsal's configuration and starts branches.
---

With the Arc Chronicle package (`WithChronicle`), a rehearsal has data of its own. What a request in the rehearsal appends lands in the rehearsal's event store, never in production's. Its reactors run with the rehearsal's configuration, and its read models start from production's.

## Events go to the rehearsal's event store

Chronicle keeps a rehearsal's events in an event store of its own, addressed as a namespace next to the tenant's: the rehearsal `Staging` of the tenant `acme` is `acme~staging`, and of the default tenant `Default~staging`. Arc resolves the event store of a request from its tenant and its rehearsal, so a command needs nothing to run in a rehearsal:

```csharp
[Command]
public record RegisterPartner(PartnerId Id, string Name)
{
    public PartnerRegistered Handle() => new(Name);
}
```

Sent with `x-cratis-rehearsal: Staging`, the command appends `PartnerRegistered` to the event log of `Staging`. Chronicle records the rehearsal on the event's context, so a reactor or anything else reading the event sees where it came from:

```csharp
public class RegistrationLog(ILogger<RegistrationLog> logger) : IReactor
{
    public Task Registered(PartnerRegistered @event, EventContext context)
    {
        logger.LogInformation("{Partner} registered in {Rehearsal}", @event.Name, context.Rehearsal?.Value ?? "production");
        return Task.CompletedTask;
    }
}
```

`EventContext.Rehearsal` is `null` for production, and `EventContext.Branch` names the branch an event belongs to, if any.

## Registering the rehearsals with Chronicle

Chronicle keeps a catalog of rehearsals per namespace. Arc registers every declared rehearsal in it, with the merge setting of its declaration:

- When the application starts, in the default namespace. Arc also opens each rehearsal's event store then, so its reactors and projections pick up where they left off without waiting for a request.
- The first time work runs in a rehearsal of any other tenant.

Merging is off unless the declaration opts in with `Chronicle(c => c.AllowMerge())`, see [Declaring rehearsals](declaring.md). Registration runs in the background and never fails a request: when Chronicle cannot be reached, Arc logs a warning and tries again on the next use, and Chronicle registers a rehearsal it does not know yet, with merging off, the first time something is appended to it.

## Reactors run in the rehearsal of their events

Chronicle delivers the events of a rehearsal to the rehearsal's reactors. Arc runs every delivery in the rehearsal its events belong to, so a reactor resolves its dependencies as a request in the rehearsal would:

```csharp
builder.Services.AddRehearsalOptions<PartnerApiOptions>("PartnerApi", (options, section) =>
    options.BaseUrl = section["BaseUrl"] ?? string.Empty);

public class PartnerNotifier(IRehearsalOptions<PartnerApiOptions> partnerApi) : IReactor
{
    public Task Registered(PartnerRegistered @event, EventContext context)
    {
        // https://sandbox.partner.com for an event of Staging, https://api.partner.com for production's.
        var baseUrl = partnerApi.Current.BaseUrl;
        return Task.CompletedTask;
    }
}
```

The same goes for services kept per rehearsal with `AddPerRehearsal`, and for the event store of a command the reactor runs. See [Configuration per rehearsal](configuration.md). A delivery in a branch of production runs in production; a delivery in a rehearsal the application no longer declares runs in that rehearsal with production's values.

## Read models in a rehearsal

Chronicle keeps the read models of a rehearsal next to production's, in the same database, with the rehearsal's lowercased name as a suffix: the `accounts` collection of `Staging` is `accounts~staging`. The rehearsal holds only the instances it has changed, created or removed. A query in the rehearsal reads the rehearsal's read models on top of production's, without changing the query:

```csharp
[ReadModel]
public record Account(AccountId Id, string Name, decimal Balance)
{
    public static IEnumerable<Account> WithBalanceAbove(IMongoCollection<Account> collection, decimal minimum) =>
        collection.Find(_ => _.Balance > minimum).ToList();
}
```

In `Staging`, the query returns:

| Instance | What the query sees |
| --- | --- |
| Only in production | Production's |
| Changed in the rehearsal | The rehearsal's, filtered on what the rehearsal has |
| Created in the rehearsal | The rehearsal's |
| Removed in the rehearsal | Nothing |

With MongoDB, every find, count, aggregation, LINQ query and distinct on an `IMongoCollection<T>` Arc gives the query runs as one aggregation: production's documents less those the rehearsal removed, unioned with the rehearsal's (`$unionWith`), one document per `_id` with the rehearsal's first (`$group`). The query's filter, sort, skip and limit apply after that, so pages and totals count the read models the rehearsal sees. Writes go to production's collection.

An observable query in a rehearsal watches production's collection, the rehearsal's and the record of what the rehearsal removed, and reads the overlaid collection again when any of them changes.

With Entity Framework Core, every query of a `DbContext` Arc registers runs against a derived table for each read model table it reads: the rehearsal's rows, then production's rows the rehearsal has no row for (`UNION ALL ... NOT EXISTS`), less those the rehearsal removed. Chronicle names the rehearsal's table like the collection, `Accounts~staging`, and creates it the first time it projects into it; until then the query reads production. Statements that write are left alone. An observable query also listens for changes to the rehearsal's table.

Only LINQ queries are overlaid. SQL you write yourself, with `FromSql`, `FromSqlRaw`, `Database.SqlQuery` or a command on the connection, is not: it reads the tables it names, so in a rehearsal it reads production. Query through LINQ, or name the rehearsal's table yourself, when raw SQL must see the rehearsal.

Chronicle records what a rehearsal or branch removed with its event store data, and Arc reads it from there:

| | MongoDB | Entity Framework Core |
| --- | --- | --- |
| Rehearsal | `branch-tombstones` in the rehearsal's own database, `{database}+es+{namespace}~{rehearsal}` | `BranchTombstones` in the rehearsal's own database |
| Branch of production | `branch-tombstones~{branch}` in `{database}+es+{namespace}` | `BranchTombstones~{branch}` in the namespace's database |
| Branch of a rehearsal | `branch-tombstones~{branch}` in the rehearsal's database | `BranchTombstones~{branch}` in the rehearsal's database |

`{database}` is the configured MongoDB database, `{rehearsal}` the rehearsal's lowercased name and `{branch}` the branch's suffix. Register your own `IMongoDBReadModelTombstones` when your Chronicle names its databases differently.

For Entity Framework Core, Arc derives where the tombstones are from Chronicle's storage configuration when the application has it, `Cratis:Chronicle:Storage:ConnectionDetails` (or `ConnectionDetailsFile`), the same settings the Chronicle kernel uses. Chronicle names a namespace's event store database after the configured database, `{database}+es+{event store}+{namespace}`, so with `Host=db;Database=chronicle` and the event store `bank` the tombstones of the default namespace are in `chronicle+es+bank+Default`. To read them from another place, set `ReadModelTombstonesConnectionString` on the Entity Framework Core options (`Cratis:EntityFrameworkCore:ReadModelTombstonesConnectionString`) to the connection string of a namespace's event store database, with `{namespace}` standing for the namespace, for example `Host=db;Database=chronicle+es+bank+{namespace}`; it takes precedence. A rehearsal's database is that name followed by `~{rehearsal}`. When the name is too long for the database (63 bytes for PostgreSQL, 128 characters for SQL Server), Arc shortens it the way Chronicle does: the name is clipped and followed by a hash and the whole suffix. With SQLite the file name gets the suffix before its extension. Until Chronicle has prepared a rehearsal's or branch's database, nothing is hidden. Register your own `IEntityFrameworkCoreReadModelTombstones` to read them from somewhere else. Without any of these, the rows a rehearsal removed stay visible in it.

A removed instance is hidden by its key. For a read model with a composite key, Chronicle records the key in its canonical encoding and keeps the same encoding with each row, in the `__compositeKey` column; Arc hides the rows whose `__compositeKey` matches. A row Chronicle has not stamped with it yet, written before Chronicle kept the column, stays visible.

## Branches

A branch is a temporary fork of the event store, for long-running processes and simulations: what is appended to it stays out of production until it is merged. Take `IBranches` as a dependency to start one:

```csharp
public class PriceSimulation(IBranches branches)
{
    public async Task<IBranch> Simulate(Guid simulationId, string productId, decimal price)
    {
        var lease = new BranchLease(Duration: TimeSpan.FromHours(4), GracePeriod: TimeSpan.FromDays(1));
        var branch = await branches.Start("Simulation", simulationId, lease, tags: ["pricing"]);

        var simulation = await branch.GetEventStore();
        await simulation.EventLog.Append(productId, new PriceChanged(price));
        return branch;
    }
}
```

`IBranches` works on the catalog of the tenant's production namespace. A branch started while the work runs in a rehearsal is a branch of that rehearsal and sees the rehearsal, not production. Work that runs in a branch cannot start another branch: Arc refuses with `BranchCannotStartInABranch`. A branch is never selected by a caller: Arc ignores the `x-cratis-branch` header.

To query the read models of a branch, enter its overlay. A branch of production reads production as it was when the branch was started; a branch of a rehearsal reads the rehearsal as it is now:

```csharp
public class SimulatedPrices(IBranches branches, IReadModelOverlays overlays, IMongoCollection<Price> prices)
{
    public async Task<IEnumerable<Price>> For(Guid simulationId)
    {
        var branch = await branches.Get("Simulation", simulationId);
        using var _ = overlays.Enter(branch!.GetReadModelOverlay());
        return await prices.Find(_ => true).ToListAsync();
    }
}
```
