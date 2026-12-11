---
title: Selecting a rehearsal
description: Decide who may select a rehearsal and override availability, how AuthProxy confirms a selection, and what /.cratis/me reports.
---

Switching is off by default, so production is safe until the application opens it. Two locks must both be open behind AuthProxy: the operator setting `Rehearsals:Selection:Enabled` in AuthProxy, and the application's own settings below.

## Switching settings

Configure switching under `Cratis:Arc:Switching`, or in code with `AddCratis(options => options.Switching...)`:

| Setting | Default | Meaning |
| --- | --- | --- |
| `AllowTenantSwitching` | `false` | Callers may switch between the tenants they belong to |
| `AllowRehearsalSwitching` | `false` | Callers may select a declared rehearsal |
| `RehearsalRoles` | empty | Comma-separated roles a caller needs to select a rehearsal. Empty lets every authenticated caller select one |
| `OverridePermission` | `None` | How far callers may override availability: `None`, `Narrow` (switch off only) or `Widen` (switch on and off) |
| `OverrideRoles` | empty | Comma-separated roles a caller needs to get `OverridePermission`. Empty gives it to every authenticated caller |

```json
{
  "Cratis": {
    "Arc": {
      "Switching": {
        "AllowRehearsalSwitching": true,
        "RehearsalRoles": "Tester",
        "OverridePermission": "Narrow"
      }
    }
  }
}
```

For a decision the settings cannot express, register your own `ISwitchingPolicy`. Arc asks it whether a caller may select a given rehearsal and how far the caller may override availability. The application lock, `AllowRehearsalSwitching`, is checked before the policy is asked.

## Confirming a selection for AuthProxy

AuthProxy confirms a selection by calling Arc with the signed identity of the caller:

```http
GET /.cratis/rehearsals/selectable?purpose=select&rehearsal=Staging
```

```json
{ "rehearsals": ["Staging"], "overridePermission": "narrow" }
```

`purpose` is `select` when the caller selects a rehearsal now and `revalidate` when AuthProxy checks that an earlier selection still holds, so only real changes are audited. The endpoint requires an authenticated caller and is mapped only when `AllowRehearsalSwitching` is on or `OverridePermission` is not `None`.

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
| `switching.overrides` | The caller's override permission: `none`, `narrow` or `widen` (always `widen` in Development) |

## Production safety

A production host refuses to start when `Cratis:Arc:TrustForwardedIdentityHeaders` is on without a verified forwarded identity proof (`Cratis:Arc:ForwardedIdentity`). Trusting unsigned `x-ms-client-principal` headers would let anyone who reaches the host directly choose who they are, which is how tooling switches users in Development. This includes hosts behind an ingress that forwards unsigned identity headers, such as Azure App Service authentication: put such a host behind AuthProxy with a signed proof.

Tooling endpoints under `/.cratis` follow the [introspection exposure](../introspection/index.md): open in Development and authenticated, with the introspection roles, elsewhere.
