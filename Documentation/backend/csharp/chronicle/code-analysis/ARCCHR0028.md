---
title: "ARCCHR0028: Chronicle read is not proven protected"
description: ARCCHR0028 warns when Cratis Arc commands or validators call raw Chronicle reads, detached reads or explicit read bypasses under On.
---

## Rule

**Warning**, under On. A command or its validator calls a raw Chronicle read,
`GetDetached`, or `AllowReads`. These calls are not proven to enroll the read
through Arc's command-aware reader.

## Resolve the diagnostic

Take a read model as a `Handle()` or `Provide()` parameter. The diagnostic can
also show a validator-constructor example. Use that form only for [opt-in early
feedback](../consistency/validators.md#the-validate-endpoint), not for the execution
rule. Mark an intentionally unguarded parameter `[Unprotected("why")]`.
In `Handle()` or `Provide()`, for a computed key no parameter can express, take `IDecisionReads`
directly in `Handle()` and suppress ARCCHR0040 with a reason and a link to the tracking feature.
For intentional advisory context, mark the method `[Unprotected("why")]`.
An explicit `AllowReads` remains reported as a reviewable bypass.

## Boundaries

Off, Measure and advisory method-body reads are excluded. The analyzer recognizes
framework APIs by their declaring namespace and type; unrelated methods with the
same names are not reported. It does not prove transitive helper calls or dynamic
runtime behavior. No code fix is offered.
