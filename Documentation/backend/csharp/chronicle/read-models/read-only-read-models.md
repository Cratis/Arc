---
title: Keep read models read-only
description: How Cratis Arc discourages application code from writing Chronicle-backed read models, and what the check does and does not cover.
---

A Chronicle-backed read model is the output of a projection or reducer. Application
code reads it and records events; the projection or reducer is the only writer. A
direct write to the model's collection or table is replaced the next time the model is
replayed, and no event explains it.

Arc discourages these writes at compile time with a diagnostic on the standard storage
types. It does not add a wrapper type, a different collection interface or a different
registration, so injecting `IMongoCollection<T>` or `DbSet<T>` works as it always did.

## What is reported

[ARCCHR0041](../code-analysis/ARCCHR0041.md) reports a write operation on an
`IMongoCollection<T>`, a `DbSet<T>`, a `DbContext` or an Entity Framework bulk
operation when `T` is a Chronicle-backed model. Reads, and writes to models Chronicle
does not back, are not reported. The default severity is Warning; set
`dotnet_diagnostic.ARCCHR0041.severity = error` to fail the build.

[ARCCHR0026](../code-analysis/ARCCHR0026.md) is the companion rule for commands that
inject the collection of a Chronicle-backed model to *read* it.

## What this does not do

The diagnostic is a guardrail on statically visible calls. It does not stop code that
builds its own client, writes through an untyped `BsonDocument` collection or a generic
repository, resolves a collection by a runtime name, writes with an `$out` or `$merge`
pipeline, relies on Entity Framework change tracking and `SaveChanges`, or runs a raw
command. The full list is under Boundaries in
[ARCCHR0041](../code-analysis/ARCCHR0041.md#boundaries).
MongoDB has no per-collection read-only switch, and permission to write belongs to a
database role that an administrator grants. Arc does not create or require such a role.

The same check is available for the other Cratis clients, each in the form that fits
the language. They recognize the standard driver types and need no change in how the
application accesses storage.
