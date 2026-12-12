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
