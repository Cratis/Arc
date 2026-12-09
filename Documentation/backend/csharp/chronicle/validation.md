---
title: Validate Chronicle commands against read models
description: Use a Chronicle read model in an Arc command handler to reject a settlement with no funds and return field feedback.
---

Take a Cratis Chronicle read model as a `Handle()` parameter when a command depends on stored state. Cratis Arc resolves the model for the command; return a validation error if the state does not allow the command. For decisions that need to acquire or combine data first, put that work and any resulting refusal in `Provide()`.

## Reject a settlement with no funds

This command fragment assumes your application has a `LedgerId` derived from `EventSourceId`, a Chronicle-backed `LedgerBalance` read model, and a `LedgerSettled` event. The command's `LedgerId` identifies the ledger to settle and resolves as its event source id. The rule allows settlement only when that ledger's balance is positive:

```csharp
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Validation;
using Cratis.Monads;

[Command]
public record SettleLedger(LedgerId LedgerId)
{
    public Result<LedgerSettled, ValidationResult> Handle(LedgerBalance balance) =>
        balance.Balance > 0
            ? new LedgerSettled(balance.Balance)
            : ValidationResult.Error("Ledger has no funds to settle.", [nameof(LedgerId)]);
}
```

Suppose the ledger's read model exists and its `Balance` is `0`. Execute `SettleLedger` for that ledger through Arc's command pipeline. The rule rejects the command and returns:

| Result | Value |
| --- | --- |
| HTTP status, when called over HTTP | `400 Bad Request` |
| `CommandResult.IsSuccess` | `false` |
| `CommandResult.IsValid` | `false` |
| Validation result severity | `Error` |
| Validation result message | `Ledger has no funds to settle.` |
| Validation result members | `ledgerId` |

The failure names `LedgerId` as a member so the client can associate the feedback with the ledger field. `Handle()` returns no event, so Arc appends nothing.

## How Arc supplies the balance

Arc resolves the model using the command's event source id before invoking `Handle()`:

1. Arc binds the command and resolves its event source id from `[Key]`, an `EventSourceId` or `EventSourceId<T>`-derived property, or `ICanProvideEventSourceId`. See [Resolving EventSourceId](resolving-event-source-id.md), which contributes the value to the [Command Context Values](../commands/command-context.md#command-context-values).
2. Arc resolves the Chronicle-backed read model by that id.
3. Arc supplies the model to `Handle()` so the command can decide.

Identical model type and key reads share the resolved instance within one execution, not across requests.

The rest of Arc's [validation model](../commands/validation.md) works unchanged: data annotations validate input, `ConceptValidator<T>` validates a typed value, and `CommandValidator<TCommand>` validates command input without dependencies.

## What to be aware of

The example requires an existing `LedgerBalance`. A key alone does not prove the model exists. Declare the parameter nullable when absence is a business condition your rule handles; keep it non-nullable when the projection is required. See [nullable versus required](read-models/injecting-into-commands.md#nullable-means-you-handle-absence) before deciding how a missing ledger should fail.

A rejection stops this execution, but approving a balance does not by itself protect that decision from concurrent changes. Under read protection `Off`, materialized models store projected state that can lag, while passive models build state on demand. Neither read is guarded, so two concurrent commands can pass the same rule. Under `On`, the read-model parameter is read fresh, and a relevant competing event can cause rejection at commit rather than allow a write based on stale state. Follow [validators and read protection](consistency/validators.md) when the rule must hold through commit. For uniqueness, use a Chronicle [constraint](/chronicle/constraints/).

If a form needs early state feedback, opt in separately. A [validator read on `/validate`](consistency/validators.md#the-validate-endpoint) is detached, costs a fresh read, and guards nothing.

## See also

- [Choosing how a command's rule holds](consistency/index.md) explains which mechanism enforces a rule.
- [Use current state in a command](../../../scenarios/use-current-state-in-a-command.mdx) walks through validators, `Provide()`, and `Handle()`.
- [Read models in commands](read-models/injecting-into-commands.md) covers dependency resolution in all three positions.
- [Command validation](../commands/validation.md) covers Arc's validation model without requiring Chronicle.
