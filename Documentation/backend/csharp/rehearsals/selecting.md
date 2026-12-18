---
title: Selecting a rehearsal
description: Decide who may select a rehearsal and override availability inside it, how AuthProxy confirms a selection, why a selection is refused and what /.cratis/me reports.
---

Switching is off by default, so production is safe until the application opens it. Selecting a rehearsal takes all of these:

1. The application allows rehearsal switching (`AllowRehearsalSwitching`).
2. Behind AuthProxy, the operator lock `Rehearsals:Selection:Enabled` is open.
3. The rehearsal is available to the caller.
4. The caller satisfies the rehearsal's authorization policy.

A Development host is always open: every rehearsal is selectable and every caller may override availability both ways.

## Switching settings

Configure switching under `Cratis:Arc:Switching`, or in code with `AddCratis(options => options.Switching...)`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `AllowTenantSwitching` | `false` | Callers may switch between the tenants they belong to |
| `AllowRehearsalSwitching` | `false` | Callers may select a declared rehearsal |

```json
{
  "Cratis": {
    "Arc": {
      "Switching": {
        "AllowRehearsalSwitching": true
      }
    }
  }
}
```

## Who may select a rehearsal

Each rehearsal declares who may select it, the same way commands and queries are gated: availability first ("is it there for you"), then authorization ("are you allowed"):

```csharp
public class Rehearsers : Audience;
public class Testers : Audience;

builder.AddCratisArc(configureBuilder: arc => arc
    .WithAvailability()
    .WithRehearsal("Staging", r => r
        .AvailableFor<Rehearsers>()
        .Authorize("RehearsalUsers")
        .AllowsOverrides(AvailabilityOverridePermission.Narrow, o => o
            .AvailableFor<Testers>()
            .Authorize("RehearsalUsers"))));
```

| Declaration | Meaning |
| --- | --- |
| `AvailableFor<TAudience>()` | The caller holds the audience. With two or three audiences, it holds any of them |
| `Available<TBlock>()` | The [availability block](../availability.md) holds for the caller: any combination of audiences, exclusions and conditions |
| `AvailableWhen<TCondition>()` | The condition holds |
| `Authorize("Policy")` | The caller satisfies the authorization policy: an ASP.NET Core policy, or an Arc policy on a host without ASP.NET Core |

Each availability call adds a gate, and every gate must hold. The rules are:

- The caller's audiences are evaluated as in production: tenant, user and system grants only. Neither the rehearsal's own preset (`Grants`) nor grants made at the rehearsal level count, so a rehearsal can never make itself available.
- A rehearsal that declares neither availability nor a policy cannot be selected outside Development.
- When only one of them is declared, that one decides. Availability alone still requires an authenticated caller.
- The availability gates need the availability engine (`WithAvailability()`). Without it, a rehearsal that declares them is available to nobody, and a warning is logged.

For a decision the declarations cannot express, register your own `ISwitchingPolicy`. Arc asks it whether a caller may select a rehearsal (`AccessTo`) and how far the caller may override availability inside it (`OverridePermissionFor`). The application lock, `AllowRehearsalSwitching`, is checked before the policy is asked.

### Moving a 25.59 policy

A policy written against 25.59 implements `CanSelectRehearsal(principal, rehearsal)` and `OverridePermissionFor(principal)`. Both are still on `ISwitchingPolicy`, obsolete, for code that calls a policy through the interface. Their default bodies stand in when a policy does not implement them: `CanSelectRehearsal` asks `AccessTo` and is true only for `Selectable`, and the one-argument `OverridePermissionFor`, which has no rehearsal to decide for, returns `None`. The current members have no default: a policy that implements only the old ones no longer compiles, and an assembly built against 25.59 fails to load its type. Move each decision to the member that replaces it:

| 25.59 member | Implement instead |
| --- | --- |
| `ValueTask<bool> CanSelectRehearsal(principal, rehearsal)` | `ValueTask<RehearsalAccess> AccessTo(principal, rehearsal, cancellationToken)`: return `Selectable`, or the refusal the caller sees, `NotAvailable` or `Forbidden` |
| `ValueTask<AvailabilityOverridePermission> OverridePermissionFor(principal)` | `ValueTask<AvailabilityOverridePermission> OverridePermissionFor(principal, rehearsal, cancellationToken)`: the permission inside that rehearsal |

```csharp
public class ReleaseManagersOnly : ISwitchingPolicy
{
    // 25.59: public ValueTask<bool> CanSelectRehearsal(ClaimsPrincipal principal, RehearsalDefinition rehearsal)
    public ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(principal.IsInRole("ReleaseManager") ? RehearsalAccess.Selectable : RehearsalAccess.Forbidden);

    // 25.59: public ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal)
    public ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(principal.IsInRole("ReleaseManager") ? AvailabilityOverridePermission.Narrow : AvailabilityOverridePermission.None);
}
```

`RehearsalAccess` is in `Cratis.Arc.Rehearsals`. Keep the old members out of a new policy: the interface already provides them.

The 25.59 `SwitchingPolicy(IOptions<ArcOptions>)` constructor is gone. The default policy evaluates the gates each rehearsal declares, and the role check described below, and takes `IServiceProvider`, `IRehearsalAccessor`, `ILogger<SwitchingPolicy>` and, optionally, `IHostEnvironment` from dependency injection. Code that constructed it to wrap or extend the 25.59 rules has two replacements:

- Declare the rule on the rehearsal with `AvailableFor`, `Available`, `AvailableWhen`, `Authorize` and `AllowsOverrides`, and drop the custom policy.
- When the rule needs code, implement `ISwitchingPolicy` and take `IOptions<ArcOptions>` or any other service in its own constructor.

The default policy still reads the 25.59 setting `Cratis:Arc:Switching:RehearsalRoles`: outside Development a caller must pass the rehearsal's gates and also hold one of those roles. Arc does not apply this check to a policy of your own; delegate to `SwitchingPolicy.AccessTo` to reuse it. Arc logs a warning at startup while the setting is configured. Move the roles into the rehearsal's declarations and remove the setting.

## Who may override availability

Outside Development, availability overrides are only possible inside a rehearsal that declares `AllowsOverrides`, for callers who pass its gates. Production always runs as declared: overrides sent with a production request are dropped.

The permission is `Narrow`, switching parts and audiences off only, or `Widen`, switching them on and off. Suspensions are never overridable. The overrides gates follow the same rules as the rehearsal's own: with none declared, nobody gets the permission outside Development.

## Why a selection is refused

A refusal tells the caller who to ask:

| Refusal | Meaning |
| --- | --- |
| `not-available` | The rehearsal is not available to the caller. Ask the operator to grant the audience |
| `forbidden` | The caller does not satisfy the policy, or the rehearsal declares no gate. Ask the application owner |
| `switching-not-allowed` | The application does not allow rehearsal switching |
| `undeclared` | The application declares no such rehearsal, or the name is not a valid rehearsal name |
| `not-proven` | Behind AuthProxy, the forwarded identity proof does not cover the rehearsal header |

A request with `x-cratis-rehearsal` that is refused is answered with `403 Forbidden` and the refusal:

```json
{ "refusal": "not-available" }
```

`GET /.cratis/rehearsals` lists, for every declared rehearsal, the caller's `access`: `selectable`, `not-available` or `forbidden`. A closed application lock reads as `forbidden`. See [declaring rehearsals](declaring.md#listing-the-declared-rehearsals).

Refused selections are [audited](auditing.md) as `RehearsalSelectionRefused`, with the refusal.

## Confirming a selection for AuthProxy

AuthProxy confirms a selection by calling Arc with the signed identity of the caller:

```http
GET /.cratis/rehearsals/selectable?purpose=select&rehearsal=Staging
```

```json
{ "rehearsals": ["Staging"], "overridePermission": "narrow", "refusal": null }
```

| Field | Meaning |
| --- | --- |
| `rehearsals` | The rehearsals the caller may select |
| `overridePermission` | How far the caller may override availability inside the asked rehearsal: `none`, `narrow` or `widen`. `none` without a rehearsal, since production runs as declared |
| `refusal` | Why the caller may not select the asked rehearsal, or `null` |

`purpose` is `select` when the caller selects a rehearsal now and `revalidate` when AuthProxy checks that an earlier selection still holds, so only real changes are audited. The endpoint requires an authenticated caller and is mapped only when `AllowRehearsalSwitching` is on.

After a confirmed selection, AuthProxy writes `x-cratis-rehearsal`, `x-cratis-availability-overrides` and `x-cratis-availability-override-permission` itself and covers them with a [v3 forwarded identity proof](../asp-net-core/signed-forwarded-identity.md#wire-contract-v3). Behind AuthProxy, Arc trusts these headers only under that proof.

## What `/.cratis/me` reports

`/.cratis/me` adds the current rehearsal and what the caller can switch to the identity:

```json
{
  "id": "...",
  "name": "...",
  "rehearsal": "Staging",
  "switching": { "tenant": "fixed", "rehearsal": "selectable", "user": "fixed", "overrides": "narrow" }
}
```

| Field | Values |
| --- | --- |
| `rehearsal` | The current rehearsal, or `null` for production |
| `switching.tenant` | `selectable` in Development or with `AllowTenantSwitching`, otherwise `fixed` |
| `switching.rehearsal` | `fixed` when no rehearsal is declared, `selectable` when the caller may select one (always in Development), otherwise `not-allowed` |
| `switching.user` | `selectable` in Development only. User switching is never possible elsewhere |
| `switching.overrides` | The override permission the request runs with: `none`, `narrow` or `widen`. Always `widen` in Development, and `none` in production elsewhere |

## Expecting a rehearsal

A page shows the rehearsal it loaded in, but a command runs in the rehearsal decided per request, and the two can differ: another tab switched rehearsal, or revalidation fell back to production. To make that safe, a client can state the rehearsal it expects in the `x-cratis-expected-rehearsal` header: a rehearsal name, or `production`. The header never selects a rehearsal.

When the header is present and is not exactly the rehearsal the request runs in, Arc refuses the request before any handler runs, so no events are appended. The answer is `409` with the body `{"refusal": "rehearsal-mismatch", "effective": "<rehearsal or production>"}`. A repeated or empty header is also a mismatch. Without the header nothing changes.

The generated TypeScript commands send the header from the loaded identity (`production` when the identity has no rehearsal). Each scoped `<Arc>` root or client with a scoped rehearsal expectation sends the rehearsal its own identity loaded in; unscoped clients use the page-wide value. A refused command resolves to a failed result asking the user to reload the page; a page should do so, since what it shows no longer matches where its writes land.

## Production safety

Behind AuthProxy with a verified forwarded identity proof (`Cratis:Arc:ForwardedIdentity`), Arc accepts only the rehearsal and overrides the proof covers, since AuthProxy strips these headers from callers. Without a proof, a production host accepts a rehearsal only when `AllowRehearsalSwitching` is on and the caller passes the rehearsal's gates, the same trust as any other authorization in the application.

Tooling endpoints under `/.cratis` follow the [introspection exposure](../introspection/index.md): open in Development and authenticated, with the introspection roles, elsewhere.
