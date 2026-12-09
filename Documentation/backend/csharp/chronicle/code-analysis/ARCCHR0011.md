---
title: "ARCCHR0011: Plain read model in an Off command is unprotected"
description: ARCCHR0011 in Cratis Arc reports undeclared advisory reads of Cratis Chronicle state under Off, where plain reads do not enroll a guard.
---

## Rule

**Info**, under Off (including projects with no declared mode). An event-producing
command or its validator depends on Chronicle state without an explicit advisory
declaration. Plain reads under Off do not enroll a guard.

## Resolve the diagnostic

Enable `ReadProtection(On)` and take the model as a `Handle()` or `Provide()`
parameter for a state-dependent rule. Reserve `Provide()` for decisions that
first need to acquire or combine data. Under On, either parameter is read in the
command's protected unit of work. Keep a validator read only for
[opt-in early feedback](../consistency/validators.md#the-validate-endpoint).
For intentional advisory context use `[Unprotected("why")]`.

## Boundaries

Measure and On are excluded, as are explicit decision-read parameters and
advisory declarations. Source-visible state dependencies and raw model reads are
recognized; external services and arbitrary helper dataflow are not proven.
No code fix is offered.
