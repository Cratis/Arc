---
title: Cratis Arc availability gates for commands and queries
description: Refuse commands and queries for parts of your Cratis Arc application that are unavailable to a tenant, user or system, tell clients why, and sync MCP tools.
---

Authorization says who may do something. Availability says whether a part of the application is there at all for a caller: a commercial package, a preview, a capability switched off for an incident. Arc enforces availability in the command and query pipelines, before authorization, and tells clients with a reason that is different from an authorization denial.

The decision comes from the [availability engine](availability-engine/index.md), which resolves audiences and context values and evaluates gate expressions. It ships in the same `Cratis.Arc.Availability` package and does not depend on ASP.NET. Hosts that do not call `WithAvailability` pay nothing: no gate is consulted and every part is available.

## Add availability to a host

Add the `Cratis.Arc.Availability` package and call `WithAvailability`:

```csharp
builder.AddCratisArc(configureBuilder: arc => arc
    .WithAvailability());
```

That one call registers the gates, the engine, an in-memory audience source and the startup validation. It accepts a second callback to configure the engine's `AvailabilityOptions`, such as the environment name. Register an `IAudienceSource` over your own storage in a real product. The audiences, availability blocks, scope markers and provided read models are types that are discovered from the application, so there is nothing else to register. At startup, one pass discovers the gated parts and verifies that every block built on another is defined and that no blocks build on each other in a cycle.

A host that has no Arc builder can call `services.AddArcAvailability(...)`, which does the same. The options you configure are the ones that are resolved, whether `AddCratis()` ran before or after.

## Gate a part

A part is a command, or the read model that declares queries. Gate it with attributes, with options, or both. All gates that apply must hold: the gates of enclosing namespaces (outermost first), then the gate registered for the part, then its attributes.

```csharp
[Command]
[AvailableFor<Plus, Preview>]
public record ResetScore(VesselId Vessel)
{
    public ScoreReset Handle() => new(Vessel);
}

[ReadModel]
[Available<DataQuality>]
public record QualityScores(VesselId Vessel, int Score)
{
    public static IEnumerable<QualityScores> All(IMongoCollection<QualityScores> scores) =>
        scores.Find(_ => true).ToList();
}
```

The attributes refer to types; they do not describe rules. `[AvailableFor<Plus, Preview>]` names audiences, any one of which opens the gate. `[Available<DataQuality>]` names an availability block, and `[AvailableWhen<HasPaidInvoice>]` names a condition class. Several attributes on one type are several lines, and all of them must hold. Everything else, the rules themselves, is in the types they refer to: see [declaring availability with types](availability-engine/typed-declarations.md).

A scope marker gates a whole module, feature or slice: put `[AvailableFor<Plus>] public class Feature : AvailabilityScope;` in its namespace. For a single part, `options.Gate<TPart>(expression)` still registers a gate in code, but the model cannot read it back, so prefer the attributes.

[Gate evaluation](availability-engine/evaluating-gates.md), [audiences](availability-engine/audiences.md) and [context values](availability-engine/context-values.md) are described with the engine. In short: an unknown decision, such as a missing audience or an absent value, never opens a gate.

## System callers

The subject Arc builds for each request carries the tenant and the user. When the caller is the system, it also carries the client id of the calling system in `AudienceSubject.SystemClientId`, read from the `client_id` claim of the authenticated principal, or from `azp` when `client_id` is absent. Your `IAudienceSource` can then return the system-wide grants plus the grants of that client. A system caller whose principal carries neither claim passes an empty client id and gets the system-wide grants only. Person callers never pass a client id, even when their token carries one.

## What a refused request looks like

A command or query in a part that is not available is refused before `authorize` is evaluated, so nothing else about the request, such as its validation, is reported to the caller.

| Decision | Result |
| --- | --- |
| Available | The request continues to authorization and validation. |
| Unavailable or unknown | `IsAuthorized` is `false`, `AuthorizationFailureReason` is `NotAvailable` (`AvailabilityReason.NotAvailable`), HTTP status `403`. |
| Suspended | `IsAuthorized` is `false`, `AuthorizationFailureReason` is `Suspended` (`AvailabilityReason.Suspended`), HTTP status `403`. See [suspending parts](availability-engine/suspending-parts.md). |
| The decision could not be made | A retryable error: `IsRetryable` is `true`, `IsAuthorized` stays `true`, HTTP status `503`. |

An unavailable and an unknown decision are reported identically, so a client is told no more than that the part is not available. Which gate part closed the decision is logged on the server and never sent.

A failure, such as a store that is down or a context value provider that throws, is never reported as a denial. The caller gets a retryable error, and the same request can succeed when retried. Cancellation is not a failure: a cancelled request is cancelled.

`QueryResult` carries `AuthorizationFailureReason` and `IsRetryable` like `CommandResult` does. Observable queries are refused the same way when the subscription starts.

## Bound invocation context

`IAvailabilityGate` remains the type-only contract used by metadata and listing. A gate can also implement
`IAvailabilityExecutionGate`. The command and query filters prefer this optional capability and pass an
`AvailabilityInvocation`: the existing operation type, the bound command or coerced query arguments, and the
server's pinned `ReceivedAt` receipt. Gates implementing only `IAvailabilityGate` continue to work unchanged.
The query operation identity remains the performer's `Type`, not its `ReadModelType`.

Providers can resolve `arguments.<property>` and `receivedAt` through their resolver. Command
properties and query argument names are case-insensitive. The receipt is a `DateTimeOffset`, fixed at the Arc
entry boundary rather than read from the clock during evaluation. Manually constructed contexts keep their
existing default receipt; the gate does not invent one. An explicit invocation with null arguments has no
`arguments` value. Type-only calls have neither `arguments` nor `receivedAt`, including when a listing is
requested during an execution. Conditions needing an absent argument stay unknown and never permit execution.

Arguments remain untrusted input under the separate `arguments` root. They cannot replace the server's
`tenant`, `identity`, audience grants, declared context values or receipt. No service provider or principal is
exposed through the ambient bag. Host providers still use their own scoped collaborators to fetch domain data.

Resolved values are isolated by invocation identity and DI scope, not type, argument equality or receipt time.
The gate, handler and context-value readers of one invocation share its resolver, including after dependency
binding. Metadata uses a separate cache. Nested and parallel operations do not inherit another operation's
resolved values, even if their receipt times are identical. A provider failure or cancellation is propagated
and the affected resolver is cleared so a later resolution can retry; neither becomes an availability grant.
Do not reuse an `AvailabilityInvocation` instance for a different dispatch.

Controller context-value readers also receive the MVC-bound command body or query arguments and transport
receipt. This does not add availability filtering to controller actions or change authorization.

## Read availability on the client

The `/.cratis/availability` observable query reports what is not available to the current context. It emits the current decision first and again each time it changes, so open sessions update without a reload. It re-emits only when the answer is different.

```json
{
  "unavailable": [
    { "name": "Fleet.DataQuality.QualityScores", "module": "Fleet", "feature": "DataQuality", "slice": "QualityScores", "reason": "NotAvailable" }
  ]
}
```

The `reason` is `NotAvailable`, or `Suspended` for a part an operator suspended. Everything not listed is available. A part is named by the full name of its command or read model type and carries the slice it belongs to, which is the same slice location the generated proxies carry. A decision that cannot be made is a retryable error for the query, never a list: clients keep what they last knew.

Audience changes reach open sessions because the gate subscribes to the `IAudienceSource`. Each change makes the session decide again from current state, not from what was resolved when it started.

### Ask about one part and the data it is about

A gate can read the data a command or query is about, for example `arguments.vesselId`. Ask the same query for one part and give it those arguments, and the same gate that decides an execution answers:

```http
GET /.cratis/availability?part=Fleet.Vessels.Dock.DockVessel&arguments=%7B%22vesselId%22%3A%22v-17%22%7D
```

| Parameter | Meaning |
| --- | --- |
| `part` | The full name of the command type, or of the type that declares the query. Every part is decided when it is not given. |
| `arguments` | The arguments as a JSON object, by property name. Names match without regard to case. |

The answer lists the part when it is not available for those arguments, with the same `reason`, and is empty when it is available, or when the name is not a part of the application. The arguments feed the gate as `arguments`, the same way the bound command or query does; they never replace the tenant or the identity and never grant anything. There is no second rule to keep in step: the client sends data and the server decides.

JSON carries a `Guid` as text. When the part declares a property as `Guid`, `Guid?` or a concept over `Guid`, text that parses as a GUID is bound to that type first, so a gate that looks up a read model by the argument finds the same row it finds during execution. Text that does not parse stays text and matches nothing.

When the arguments are not a JSON object the query is refused. Read the answer from code with `IUnavailableParts.Get(PartQuestion)`.

[React clients](../../frontend/react/availability.md) hide navigation, screens and parts from this query, and ask about one part for its data with `RequireAvailable` and `useIsAvailable`.

## Generated proxies carry the part

Every generated command and query proxy (a model-bound read model query is a query proxy) declares which part it is, next to the slice location it already declared:

```typescript
static readonly part: PartIdentity = new PartIdentity('Fleet.Vessels.Dock.DockVessel', 'Fleet', 'Vessels', 'Dock');
```

The name is the full name the availability engine knows the part by. The proxy never carries the gate: gates stay on the server, and a client asks. Generate the proxies again after updating, since a proxy generated before this carries no `part` and cannot be asked about.

## The availability tree

Clients ask about a module, a feature, a sub-feature or a slice as well as about a command or read model. The server does not list levels: it lists the parts that are not available, and a gate or suspension on a level closes every part below it. A client derives a level from its parts: it is available when at least one part below it is. For that it needs to know which parts sit below which level, so the proxy generator can write the structure of the application.

Set `CratisAvailabilityTree` in the project to a file path and the proxy generator writes the tree there each time it runs, next to `CratisAvailabilityManifest`:

```xml
<PropertyGroup>
  <CratisAvailabilityTree>$(MSBuildProjectDirectory)/../Web/src/generated/availability.ts</CratisAvailabilityTree>
</PropertyGroup>
```

```typescript
export const availability = {
    Fleet: {
        Commercial: {
            Packages: {
                Registering: { RegisterPackage: 'Fleet.Commercial.Packages.Registering.RegisterPackage' },
                Listing: { Package: 'Fleet.Commercial.Packages.Listing.Package' }
            }
        }
    }
} as const;
```

The levels are the slice location the proxies carry: a feature with sub-features, written `Commercial.Packages` on the server, is one level for each name. The leaves are the commands and read models the engine can gate, named by their full names. `isAvailable` and `reason` are members of every node on the client, so a module, feature, slice or part cannot be named like that; the generator stops and says which. [React clients](../../frontend/react/availability.md#navigate-the-tree) pass the tree to `useAvailability`.

## The manifest file

The manifest file describes the audiences, blocks, conditions, gates, context values, parts and suspendable parts in one format that every Arc implementation reads and writes, with test vectors any engine can run. See [The availability manifest file](availability-engine/manifest-file.md).

## Rehearsal presets and availability overrides

What a request sees is layered, and each layer is applied on top of the one before:

1. The gates and the grants the caller really holds.
2. The preset of the [rehearsal](rehearsals/index.md) the request runs in: the audiences it grants and the parts it suspends.
3. The availability overrides the caller sends with the request.

Suspensions are never overridable. A part suspended for the tenant, the user, the system or by the rehearsal preset stays suspended whatever the overrides say. An audience source and a suspension source can also grant and suspend for one rehearsal with `AudienceLevel.Rehearsal`; `AudienceSubject.Rehearsal` names it.

Overrides belong to one caller and travel with every request in the `x-cratis-availability-overrides` header. Arc never keeps them and they never change what anyone else sees. How far they may change anything is the caller's override permission:

| Permission | Effect |
| --- | --- |
| `none` | Overrides are dropped |
| `narrow` | Audiences and parts can be switched off, never on |
| `widen` | Audiences and parts can be switched on and off |

In Development a caller may widen. Elsewhere overrides are only possible inside a rehearsal that [allows them](rehearsals/selecting.md#who-may-override-availability) for the caller, and behind AuthProxy with the permission AuthProxy confirmed and signed; production always runs as declared. Overrides that cannot be decoded, are encoded against another manifest version, or exceed the permission are dropped and logged; they never fail the request.

### The override encoding

Overrides are encoded against the entries of the application, which `GET /.cratis/availability/model` reports with their version:

```json
{
  "manifestVersion": "69cd5d8b63aa83f5",
  "entries": ["audience:Plus", "audience:Preview", "part:Fleet", "part:Fleet/Billing"]
}
```

The entries are the declared audiences sorted ordinal and prefixed `audience:`, followed by every module, feature and slice path sorted ordinal and prefixed `part:`. The version is the first 16 lowercase hexadecimal characters of the SHA-256 of the entries joined by a line feed, encoded as UTF-8.

The header value is `v1.<manifestVersion>.<bits>`. Every entry gets two bits in entry order, packed least significant bit first into bytes: `00` none, `01` on, `10` off, `11` reserved. The bytes are base64url encoded without padding, and trailing zero bytes may be left out. Switching `Plus` on and `Fleet/Billing` off for the entries above gives the byte `0x81`:

```text
x-cratis-availability-overrides: v1.69cd5d8b63aa83f5.gQ
```

A path covers everything beneath it, and off wins over on.

## Explore availability while developing

In a local or test environment a tool such as Lens reads the shape and the declarations of the application from two discovery endpoints, and switches availability for its own requests by sending overrides. They follow the [discovery access rules](introspection/index.md#production-access).

`GET /.cratis/structure` reports the shape of the application. Each module, feature, sub-feature and slice has a `path` of its names joined by `/`.

```json
{
  "modules": [
    {
      "name": "Fleet", "path": "Fleet", "slices": [],
      "features": [
        {
          "name": "DataQuality", "path": "Fleet/DataQuality", "features": [],
          "slices": [
            { "name": "QualityScores", "path": "Fleet/DataQuality/QualityScores", "parts": [
              { "name": "QualityScores", "fullName": "Fleet.DataQuality.QualityScores", "kind": "ReadModel" } ] }
          ]
        }
      ]
    }
  ]
}
```

`GET /.cratis/availability/model` reports what the application declares: audiences, and, when the host registers an `IAvailabilityManifest`, the reusable definitions, the gates, the context values and the personas. It also reports `manifestVersion` and `entries`, which overrides are encoded against, and the overrides of the request as far as the caller may apply them.

Earlier versions switched overrides for the whole host with `POST /.cratis/availability/overrides`. That endpoint is gone: send the overrides with each request instead.

## MCP tools

An MCP tool whose command or query is not available to the caller is omitted from the tool listing. A call to it is refused with the same `NotAvailable` reason in the tool outcome (`reason`), and a failure to decide is reported with `isRetryable`. If deciding fails while listing, the tool stays listed, because omitting it would report the failure as "not available"; the call itself is refused as a retryable error.

## Scope and limits

- Availability applies to model-bound commands and queries, including observable queries, on the Arc pipeline and MCP. Controller actions use ASP.NET Core authorization and are not gated.
- Events, projections, observers and reactors are not touched. A reaction can produce into a part that is not available, and projections keep running, so switching a part on again needs no replay.
- Clients decide per slice. A part gated alone inside a slice with other parts hides the whole slice from slice-based client checks, which is the safe direction; the server still enforces each part exactly.
- A bound invocation lives in one context. Its successfully resolved audiences and context values are shared by its gates and [the values its handlers read](context-values.md). Another invocation, even in the same service scope, resolves independently.
- Availability is separate from Box Office module entitlements, which are unchanged.
