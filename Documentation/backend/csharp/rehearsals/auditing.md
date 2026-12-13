---
title: Auditing switching
description: How Arc audits rehearsal and tenant selections, direct acceptance of a rehearsal and the use of availability overrides, with or without Chronicle.
---

Switching what a request runs in is audited. Arc records through `IAudit`:

| Action | Event id | When |
| --- | --- | --- |
| `RehearsalSelectionConfirmed` | 9100 | AuthProxy confirms a selection with `purpose=select` and the caller may select the rehearsal |
| `RehearsalSelectionRefused` | 9101 | AuthProxy confirms a selection with `purpose=select` and the caller may not, or a host reached directly refuses an authenticated caller's `x-cratis-rehearsal` |
| `RehearsalRevalidationRefused` | 9102 | AuthProxy revalidates an earlier selection with `purpose=revalidate` and it no longer holds |
| `TenantSelectionConfirmed`, `TenantSelectionRefused`, `TenantRevalidationRefused` | 9103–9105 | Recorded by a host that confirms tenant selections |
| `NonDefaultContextAccepted` | 9106 | A host reached directly, in Development or through the switching policy, runs a request in a rehearsal |
| `AvailabilityOverridesUsed` | 9107 | A request carries availability overrides the caller may apply |

Refused selections and revalidations carry the [refusal](selecting.md#why-a-selection-is-refused): `not-available`, `forbidden`, `switching-not-allowed`, `undeclared` or `not-proven`. Revalidations that still hold are not audited, so only real changes appear. A failure to record is logged and never fails the request.

## The default: logs and OpenTelemetry

Without Chronicle, each action is a structured log entry in the `audit` category at information level, with the action as its event id, and a `cratis.audit` event on the current span. The span event carries `cratis.audit.refusal` for a refused selection. Route the `audit` category to where your audit trail lives.

Every request span is also tagged:

| Attribute | Value |
| --- | --- |
| `cratis.tenant` | The tenant of the request, when it is already known. Auditing never resolves the tenant, because resolving it checks membership; command and query spans carry it once it is resolved |
| `cratis.rehearsal` | The rehearsal of the request; absent for production |
| `cratis.selection.elevated` | `true` when the request runs in a rehearsal or with availability overrides |

## With Chronicle

The Arc Chronicle package (`WithChronicle`) also appends an event for every audited action to the event log, named like the action, with the caller as the event source. Each event carries the tenant, the rehearsal and the detail of the action; `RehearsalSelectionRefused` and `RehearsalRevalidationRefused` also carry the `Refusal`.

The trail belongs to production: an action audited while a request runs in a rehearsal is appended to the event log of the tenant's production namespace, not to the rehearsal's, so it stays when the rehearsal is merged or reset.

## Your own audit

Register your own `IAudit` to send the records somewhere else. To keep the default as well, call `LoggingAudit` from yours.
