---
title: "ARCCHR0028: Chronicle read is not proven protected"
description: ARCCHR0028 warns when Cratis Arc commands or validators call raw Chronicle reads, detached reads or explicit read bypasses under On.
---

## Rule

**Warning**, under On. A command or its validator calls a raw Chronicle read,
`GetDetached`, or `AllowReads`. These calls are not proven to enroll the read
through Arc's command-aware reader.

## Resolve the diagnostic

Take a read model as a Handle/Provide parameter or validator constructor
parameter. In a validator, the diagnostic names that fix and an example, such as
`public ChangeValidator(MyReadModel model)`; Arc reads the model for the command
and guards it. Mark that parameter `[Unprotected("why")]` when the read is only a hint.
In `Handle()` or `Provide()`, for a computed key no parameter can express, take `IDecisionReads`
directly in `Handle()` and suppress ARCCHR0040 with a reason and a link to the tracking feature.
For intentional advisory context, mark the method `[Unprotected("why")]`.
An explicit `AllowReads` remains reported as a reviewable bypass.

## Boundaries

Off, Measure and advisory method-body reads are excluded. The analyzer recognizes
framework APIs by their declaring namespace and type; unrelated methods with the
same names are not reported. It does not prove transitive helper calls or dynamic
runtime behavior. No code fix is offered.
