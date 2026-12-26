---
title: Evaluating availability gates
description: Build and evaluate availability expressions with for, when and with parts, and read the three-valued result with its reason.
---

A gate is an `AvailabilityExpression`. [Declare availability with types](typed-declarations.md) and the engine builds and evaluates the tree.

| Part | Holds when |
| --- | --- |
| `for` | The request holds any of the audiences. |
| `not` | The request does not hold the audience. Unknown membership never opens a gate. |
| `when` | The `IAvailabilityCondition` holds. |
| `with` | The named `AvailabilityDefinition` holds. |
| `and` | Every part holds. |
| `or` | Any part holds. |

## Three values

`AvailabilityResult.Outcome` is `Available`, `Unavailable` or `Unknown`. Only `Available` opens a gate.

| Combinator | Result |
| --- | --- |
| `and` | `Unavailable` if any part is, otherwise `Unknown` if any part is, otherwise `Available`. |
| `or` | `Available` if any part is, otherwise `Unknown` if any part is, otherwise `Unavailable`. An empty `or` is `Unavailable`. |

Parts are evaluated in authored order and evaluation stops at the first decisive part. A part after it is not
evaluated, so a failure in it does not surface.

An audience gate is `Unknown` when the request has no resolved audiences. A condition is `Unknown` when a value it reads
is absent, including for `NotEqual` and `NotIn`: an absent value never opens a gate.

## Conditions

`ContextComparison` compares a context path with literals. Its operators are `IsTrue`, `Equal`, `NotEqual`, `In`,
`NotIn`, `GreaterThan`, `GreaterThanOrEqual`, `LessThan` and `LessThanOrEqual`. Numbers of different types compare by
value. Implement `IAvailabilityCondition` for anything else.

## Reusable blocks

An `AvailabilityBlock` names a block. The engine combines its lines with `and`. A block can build on another with `With<TBlock>()`.

The catalog throws `UndefinedAvailabilityException` for a block that is not defined and `CircularAvailabilityException` for a cycle. The evaluator throws the same exceptions if it meets them at run time.

## Gates down a path

Gates combine down the path of the model: module, feature, slice, then command, query or screen.
`EvaluatePath(gates, request)` requires every gate to hold, outermost first. No gates means available.

## Failure is an error

The evaluator never turns a failure into a denial. A provider that throws surfaces as
`ContextValueProviderFailedException`, and a required value that is absent as `RequiredContextValueAbsentException`.
Hosts log the first and retry, and refuse the request with the reason of the second.
