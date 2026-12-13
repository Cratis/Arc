---
title: Rehearsals
description: A rehearsal is a stage inside the production deployment where an authorized caller tries things out with its own configuration, availability and data.
---

Cratis needs one deployment: production. Parts of an application are switched on and off with [availability](../availability.md). Some work still needs a stage to try things out: an integration against a partner's test system, data that must not mix with real data, or a set of parts switched on to try them.

A rehearsal is that stage inside the production deployment. The application declares it, an authorized caller selects it per request, and every request runs in production unless it asks for a rehearsal.

A rehearsal has three facets:

| Facet | What it changes |
| --- | --- |
| Configuration | Values set for the rehearsal; production values apply when none is set |
| Availability | A preset of granted audiences and suspended parts, on top of production |
| Data | An isolated event store, with read models overlaying production's |

The word "environment" is deliberately not used. It names a deployment target, which is exactly what a rehearsal is not.

## How a request runs in a rehearsal

A request asks for a rehearsal with the `x-cratis-rehearsal` header. Arc resolves the rehearsal once per request, after authentication, for HTTP requests, WebSocket upgrades and server-sent event streams alike:

| Host | What Arc accepts |
| --- | --- |
| Behind AuthProxy | Only what the forwarded identity proof covers. AuthProxy writes the header itself after confirming the selection with Arc |
| Development, reached directly | The header as sent, so tooling such as Lens can select a rehearsal |
| Any other host, reached directly | The header when the application allows rehearsal switching and the caller passes the rehearsal's availability and authorization gates |

A request that asks for a rehearsal it may not use is refused with `403 Forbidden` and the [refusal](selecting.md#why-a-selection-is-refused), such as `{"refusal": "not-available"}`. It is never silently run in production instead. The `x-cratis-branch` header is never accepted from a caller.

Code reads the current rehearsal from `IRehearsalAccessor`:

```csharp
public class PartnerGateway(IRehearsalAccessor rehearsals)
{
    public bool IsRehearsing => !rehearsals.Current.IsProduction;
}
```

## Next steps

- [Declare the rehearsals](declaring.md) your application offers.
- [Let callers select a rehearsal](selecting.md) and see what AuthProxy and tooling are told.
- [Give integrations their own configuration](configuration.md) in a rehearsal.
- [Keep the rehearsal's data apart](data.md) with Chronicle.
- [See how switching is audited](auditing.md).
- [Shape availability](../availability.md#rehearsal-presets-and-availability-overrides) with rehearsal presets and per-request overrides.
