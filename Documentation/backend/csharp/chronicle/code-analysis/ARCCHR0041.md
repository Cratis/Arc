---
title: "ARCCHR0041: Write to a Chronicle-backed read model"
description: ARCCHR0041 flags application code that writes a Chronicle-backed read model through an IMongoCollection, DbSet or DbContext in Cratis Arc.
---

## Rule

A Chronicle-backed read model is owned by its projection or reducer. Application code
reads it and appends events; it does not change it. This analyzer reports a **Warning**
when code calls a write operation on the standard storage types for a model that
Chronicle backs:

| Storage | Reported operations |
| --- | --- |
| `MongoDB.Driver.IMongoCollection<T>` | `InsertOne`, `InsertMany`, `ReplaceOne`, `UpdateOne`, `UpdateMany`, `DeleteOne`, `DeleteMany`, `FindOneAndDelete`, `FindOneAndReplace`, `FindOneAndUpdate`, `BulkWrite` and their `Async` forms |
| `Microsoft.EntityFrameworkCore.DbSet<T>` | `Add`, `AddRange`, `Attach`, `AttachRange`, `Update`, `UpdateRange`, `Remove`, `RemoveRange` and `AddAsync`, `AddRangeAsync` |
| `Microsoft.EntityFrameworkCore.DbContext` | `Add`, `AddAsync`, `Attach`, `Update`, `Remove` of a single entity |
| `IQueryable<T>` over an Entity Framework Core source | `ExecuteDelete`, `ExecuteUpdate` and their `Async` forms |

Recognition of "Chronicle-backed" is the same as for [ARCCHR0026](./ARCCHR0026.md):
projection metadata on the model or its members, projection and reducer targets
declared in the compilation, and recognizable self-reductions. An ordinary model, and
every read operation, is not reported. The check matches full type identities, so it
works on the standard driver and EF types without a wrapper or a different way of
injecting them.

## Resolve the diagnostic

Append an event that the projection or reducer applies. A direct write bypasses the
events that explain the state and is overwritten the next time the model is replayed.
If the collection does not hold a Chronicle-backed model, it is not reported; if it
does and the write is intended, the state belongs to your own model instead.

The default severity is Warning. To make it a build error, set it in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.ARCCHR0041.severity = error
```

Some code writes a read model on purpose: a specification that seeds it, a migration or
backfill, or a repair job. Lower the severity for that project or folder. Cratis
specification projects are named `*.Specs`:

```ini
[**/*.Specs/**.cs]
dotnet_diagnostic.ARCCHR0041.severity = none
```

For a single intended write, suppress it where it happens with
`#pragma warning disable ARCCHR0041` and a comment that says why.

The check identifies the model by its CLR type, not by the collection name. A second
collection that holds the same type, such as `GetCollection<Order>("orders-archive")`,
is reported like the projection's own collection; suppress those writes the same way.

There is no automatic code fix.

## Boundaries

This is a guardrail on statically visible calls, not a security boundary. It does not
see:

- a write through an untyped collection, such as `IMongoCollection<BsonDocument>`;
- a write inside a generic repository, helper or extension method, where the collection
  is typed by a type parameter instead of the model;
- a collection resolved by a name that is only known at runtime;
- an aggregation pipeline that writes with `$out` or `$merge`;
- a change tracked by Entity Framework, such as `context.Entry(model).State =
  EntityState.Modified` or a modified loaded entity, followed by `SaveChanges`;
- raw commands such as `database.RunCommand`, `IMongoDatabase.DropCollection` or
  `DbContext.Database.ExecuteSql`, and `DbContext.AddRange`;
- code that disables the rule. A database role that withholds write access from the
application identity is the only way to enforce read-only storage on the server; Arc
does not require or configure one.

The same rule exists for the other Cratis clients. See the
[read-only read models guide](../read-models/read-only-read-models.md).
