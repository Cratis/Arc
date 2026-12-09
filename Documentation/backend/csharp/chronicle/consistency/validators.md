---
title: Command rules and protected reads in Cratis Arc
description: Validate command input without dependencies and enforce rules over stored state in Handle or Provide with protected reads.
---

Keep command input rules in a dependency-free `CommandValidator<T>`. Put rules that depend on stored state in `Handle()`, or in `Provide()` when you first need to acquire or combine data. With read protection `On`, Cratis Chronicle guards the state that the command used to decide, regardless of where the read-model parameter is declared on the execute path.

The mode matters: `Off` leaves a plain read-model parameter unguarded, and `Measure` observes what `On` would do without adding that guard. A passing check alone does not prevent another command from changing the state before yours commits.

## Where each kind of rule goes

| Rule | Put it in | Why |
| --- | --- | --- |
| The input is well formed (presence, format, range, or a rule across input fields) | A dependency-free `CommandValidator<T>`; use data annotations or `ConceptValidator<T>` for reusable value rules | No stored state is needed |
| A value is unique | A constraint with `.WithMessage(...)` | The kernel enforces it for every writer. Arc returns your message |
| The command may proceed only if stored state allows it | A read-model parameter in `Handle()`; return `Result<TEvent, ValidationResult>` to produce an event or refuse | Under `On`, the read is guarded until commit |
| The decision first needs data acquired or combined | [`Provide()`](../../../../scenarios/provide-data-to-a-command.mdx); it can pass data to `Handle()` or refuse | Take read models and services as parameters, for example to call a service with data from a read model |
| The user should see a state hint before submitting | A query, or an opt-in validator with a read-model parameter | Feedback only. Enforce the rule on execute |

Prefer built-in rules such as `NotNull`, `NotEmpty`, `Length`, and `Matches`, which the [proxy generator](../../proxy-generation/validation.md) can project to the client. `Must` and `MustAsync` run only on the server.

## Decide in Handle with a read model

For a borrowing command, let `Handle()` decide whether stock is available and either record the loan or return a refusal. `BookStock?` lets the handler return the same business message when the stock model is missing.

```csharp
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Concepts;
using Cratis.Monads;

public record Isbn(string Value) : EventSourceId(Value);

public record MemberId(Guid Value) : ConceptAs<Guid>(Value);

[EventType]
public record CopyAdded();

[EventType]
public record BookBorrowed(MemberId Member);

public record BookStock(
    EventSourceId Id,
    [Increment<CopyAdded>, Decrement<BookBorrowed>] int Available);

[Command, ReadProtection(ReadProtectionMode.On)]
public record BorrowBook(Isbn Isbn, MemberId Member)
{
    public Result<BookBorrowed, ValidationResult> Handle(BookStock? stock) =>
        stock is { Available: > 0 }
            ? new BookBorrowed(Member)
            : ValidationResult.Error("No copies of this book are available.", [nameof(Isbn)]);
}
```

Under `On`, Arc enables read protection for the command's unit of work before the filters run. Chronicle captures the event position, folds `BookStock` by applying its events, and registers the guard before `Handle()` sees the value. A read-model parameter in `Provide()` or a validator constructor on execute gets the same protection. A read of the same model type and key is shared within the unit of work.

If `Handle()` returns `BookBorrowed`, Chronicle checks at commit whether a `CopyAdded` or `BookBorrowed` for this book arrived after the captured position. If so, nothing is written. The caller receives HTTP `400` with the reason `concurrencyViolation` and the detail `ReadChanged`.

When `Handle()` refuses, nothing is written and the validation message reaches the caller. Use a nullable parameter when absence is a business condition, as it is here, and a non-nullable parameter when the command cannot run without the model. See [Nullable means you handle absence](../read-models/injecting-into-commands.md#nullable-means-you-handle-absence).

## Caller severity cannot skip errors under declared On

HTTP caller severity is capped at `Warning` by default. Even when a command or host opts in to relaxing errors, declared read protection `On` supplies an `Error` blocking floor unless the command declares `[BlockOnValidationSeverity(...)]`. Validator errors and `Unknown` results block even when the caller sends `X-Allowed-Severity: 3`; warnings and information remain caller-filterable. The floor also applies to `Provide()` control results. A `Result<TEvent, ValidationResult>` error returned by `Handle()` remains a rejection.

The command's read-protection attribute takes precedence over its own assembly's attribute. Lowering the operational `ReadProtection:MaximumMode` does not remove this declared floor, although it can remove the read's guard. An explicit blocking-severity attribute takes precedence. Under `Off` or `Measure`, callers can skip validator errors unless you declare `[BlockOnValidationSeverity(ValidationResultSeverity.Error)]`. See [Validation severity filtering](../../commands/validation-severity-filtering.md).

## A read model for one stream

A plain read-model parameter whose model declares `[EventStream<TSource>(stream)]` reads the command's own stream, including its resolved stream-id template. Under `Off` or `Measure`, the fold stays stream-scoped but is unguarded. A missing template part returns `400` naming the property before any read; a mismatched route is a configuration error in every mode. Do not use `[LookUpBy]` to redirect a per-stream parameter.

| Rule lives in… | Use |
| --- | --- |
| Folded state of one stream on the command's own route | [Per-stream model](./scenarios/per-stream.md#a-monthly-limit) |
| The entity's whole history, such as a balance | Whole-source model. Combining it with a per-stream model gives a whole-source guard |
| “Has fact X happened in this short stream?”, without a model | Stream decision |
| Rich behaviour across the whole entity | Aggregate, without reads of the same source |
| Another month or another source | `IDecisionReads` stream overload directly in `Handle()`, with a reasoned ARCCHR0040 suppression linked to the tracking feature |
| Uniqueness across sources | Constraint |

A validator runs before `Provide()`. Do not also acquire a later stream decision for the same source: its boundary may not cover the validator's earlier read. [ARCCHR0036](../code-analysis/ARCCHR0036.md) warns about that combination.

## Read several keys in one decision

Put `[LookUpBy(nameof(Command.Property))]` on each read-model parameter. The name is resolved on the command. Under `On`, each read gets its own guard, and `Handle()` can return one `EventForEventSourceId` for each entity without implementing `ICanProvideEventSourceId`. See [Two entities](./scenarios/two-entities.md) and [the transfer example](./reads.md#choose-the-key-with-lookupby).

For a read keyed by the selected caller, use a caller-keyed `Handle` parameter instead: `[LookUpBy<CallerSubject>]` reads the exact `sub` claim, and a custom `CallerClaim` can name an application claim. The provider receives only the captured caller and target model type, not services. An absent or ambiguous key is an authorization refusal, including during validation preflight; it is not nullable model absence. See [caller-derived keys](../read-models/injecting-into-commands.md#key-a-read-by-the-caller). The key selection itself enables no guard: choose `On` when the rule must hold under concurrency. Neither lookup form may redirect a per-stream model.

## What a validator may and may not do under On

| In a validator on execute | Under `On` |
| --- | --- |
| A read-model constructor parameter | Protected |
| `[Unprotected("why")]` on the parameter or the model | Advisory. It guards nothing |
| `IReadModels`, `IEventStore` or `IEventLog` used in a rule | Refused. Take the model as a parameter in `Handle()` or `Provide()` instead |
| `IMongoCollection<T>` of a Chronicle-backed model | Refused. Use `[Unique]` for uniqueness |
| A service such as a price list | Unknown. It is outside the guard |
| A validator registered by hand as scoped, singleton, a factory or an instance | Refused. Let convention discovery register it, which makes it transient |

Under `On`, Arc builds a fresh validator for each command invocation so its read-model parameters belong to that command's unit of work. A scoped, singleton, factory or instance registration could supply a validator built for a different invocation, so Arc refuses it with this error:

```text
Discoverable validator 'BorrowBookValidator' cannot run while read protection is On because Arc did not construct it for this invocation. Let convention discovery register it as transient; do not use a scoped, singleton, factory or instance registration.
```

Arc checks the registration the container actually uses, which is the last one. Registering a validator again by hand after `AddCratisArc()` replaces the convention registration, so that validator is refused under `On` unless the new registration is again a plain transient binding of the validator to itself.

Other constructor parameters, such as `ILogger<T>`, are resolved from the container.

## The validate endpoint

A read-model constructor parameter in a validator is an opt-in way to offer early state feedback. When the client enables [`autoServerValidate`](../../../../frontend/react/command-form/auto-server-validation.mdx), each `/validate` call runs the validator but does not call `Provide()` or `Handle()`. The read is detached from the command's unit of work and guards nothing. The answer can be stale by the time the user submits.

Each `/validate` call pays for a full up-to-date read. Under `On`, that means replaying all the key's events for the model, without a snapshot. Calling `/validate` and then executing with the same read folds the model twice, once per request. Never cache decision reads across requests: execution must reflect every event appended so far and guard from its own read position.

## Under Off and Measure

Under `Off`, a plain read-model parameter supplies state without a concurrency guard. The handler can reject based on what it reads, but approval alone cannot hold the rule until commit:

1. Two members submit at the same time. Both commands read `Available: 1`.
2. Both `Handle()` methods return `BookBorrowed`.
3. Both events are appended.

If you keep a rule over a plain read, decide what actually holds it: a constraint, an aggregate, a stream decision, an explicit scope, or a repair you accept. Mark the command's read `[Unprotected("why")]` to record that choice. [ARCCHR0011](../code-analysis/ARCCHR0011.md) reports plain reads in event-producing commands under `Off`.

`Measure` keeps the `Off` behavior and reports what `On` would do. The report helps you plan the change; it does not protect the read.

### Commands marked [ProtectedDecision]

By default, a `[ProtectedDecision]` command outside `On` runs a discoverable validator only if it has exactly one public, parameterless constructor. To take `DecisionRead<T>` or the command-aware `IDecisionReads` instead, opt into [certified validator construction](./certified-validators.md). That opt-in requires an attested native Microsoft DI scope and an inspectable, fresh transient dependency graph. It supports an Arc-owned configuration callback, not arbitrary factories or prebuilt instances, and is available only on untrimmed JIT runtimes.

Under `On`, Arc can construct a validator with plain read-model parameters without that provider opt-in. When moving a command to `On`, prefer state checks in `Handle()` or `Provide()` and replace `DecisionRead<T>` with a plain parameter where it can express the read.

### What Arc does not check

Construction checks do not prove that a validator's rules read only its declared parameters. Under `On`, Arc checks that it constructs the validator for this invocation, but hidden state can still affect a rule. Keep these out of validators used by a protected command:

- static members and service locators read by a rule;
- property injection, or code that resolves the validator and sets a field a rule reads;
- a decorator that returns the inner instance after changing its state;
- `ApplyCondition` on an existing rule, a changed cascade mode, or rules added to a nested child validator.

Arc does not certify the logic of custom `ICommandFilter` implementations. Reads through Chronicle's guarded APIs are still subject to the [read refusals](./reads.md#what-each-read-becomes), but that does not cover hidden dependencies. Keep decision-state checks in `Handle()` or `Provide()`, not in a custom filter.

## Where to go next

Use [Reads](./reads.md) to check whether your model can be protected, then choose a worked [scenario](./scenarios/index.md) for the rule you need. [Pitfalls](./pitfalls.md) covers mistakes that can leave a rule unenforced.

For validation behavior beyond read protection, continue with [Command validation](../../commands/validation.md). If you are deciding between a protected read, aggregate or constraint, read [Choosing how a rule holds in Chronicle](/chronicle/dynamic-consistency-boundary/choosing/) before choosing the boundary.
