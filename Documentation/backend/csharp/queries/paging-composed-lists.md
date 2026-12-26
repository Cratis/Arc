---
title: Page, sort and search a composed or protected list
description: Page, sort and count an observable query that is composed from several sources or searched by an encrypted field in Cratis Arc, with ApplyQueryContext and ReleaseProtected.
---

<!-- Copyright (c) Cratis. All rights reserved.
Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

An observable query that returns `collection.Observe()` is paged, sorted and counted by Arc inside the database. Two kinds of list cannot be: a list the query composes from several sources, and a list that is searched or sorted by a protected (encrypted) field. For those, read the rows whole, do what the query has to do with them, and let Arc cut the page last with `ApplyQueryContext`. Use `ReleaseProtected` first when the rows hold protected values.

## When to use which

| The list is... | Do this |
| --- | --- |
| One collection, narrowed by a filter | `collection.Observe(filter)`: Arc pages, sorts and counts in the database |
| Composed from several sources, or a projection of one | Observe each source with `ignoreQueryContext: true`, combine, then `ApplyQueryContext` |
| Searched or sorted by an encrypted field | `Observe(ignoreQueryContext: true)`, `ReleaseProtected`, narrow, then `ApplyQueryContext` |

Both operators hold the whole list in memory and run again on every change. For a collection that can grow large, narrow it with a filter in `Observe()` instead, and keep the operators for lists of a size a person can read through.

## Page a composed list

```csharp
public static ISubject<IEnumerable<ModuleHealth>> AllModuleHealth(
    IMongoCollection<ModuleRecord> modules,
    HealthFeed feed,
    IQueryContextManager queries,
    string? term = null) =>
    modules.Observe(ignoreQueryContext: true)
        .CombineLatest(feed.Snapshots, (records, snapshot) => Judge(records, snapshot))
        .Select(health => health.Where(item => term is null || item.Module.Contains(term, StringComparison.OrdinalIgnoreCase)))
        .ApplyQueryContext(queries.Current);
```

`ApplyQueryContext` takes the page and the sorting the client asked for from the `QueryContext` and:

- sorts by the property named by the sorting, found whatever its case; a concept is sorted by its value, and a field the rows do not have sorts nothing;
- orders rows that sort alike by their `Id`, so a row is never on two pages or on none. With no sorting asked for, a paged list is ordered by `Id`; a list that is not paged keeps the order of the source;
- returns the `ISubject<IEnumerable<T>>` an observable query has to return;
- sets the total to the number of rows it was given, which is the count of the composed result, and states it on each emission so that a client that is slower than the source is told the count that belongs to what it received;
- skips and takes the page, and passes every row through when no page was asked for.

Pass a text comparer when names are read by a person, for example to put "Unit 2" before "Unit 10":

```csharp
var names = CultureInfo.GetCultureInfo("nb-NO").CompareInfo;
rows.ApplyQueryContext(queries.Current, Comparer<string>.Create((one, other) => names.Compare(one, other, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering)));
```

## Search and sort by a protected field

A collection observed with `Observe()` is sorted by the database, which holds the encrypted value, and Arc releases (decrypts) the rows only after the page is cut. `ReleaseProtected` releases every row first, so that what follows sees the value a person reads:

```csharp
public static ISubject<IEnumerable<Member>> AllMembers(
    IMongoCollection<Member> members,
    IReadModels readModels,
    IQueryContextManager queries,
    string? term = null) =>
    members.Observe(ignoreQueryContext: true)
        .ReleaseProtected(readModels)
        .Select(all => all.Where(member => term is null || member.Name.Value.Contains(term, StringComparison.OrdinalIgnoreCase)))
        .ApplyQueryContext(queries.Current);
```

The rows are released one by one, a limited number at a time. A newer list replaces one that is still being released. The released rows are remembered, so the [read-model interceptor](read-model-interception.md) does not release them a second time when they are served.

## Narrowing that is not a database filter

A query that narrows what it observed by something other than a database filter, such as what the caller may see, changes the number of results, and the count Arc made at `Observe()` no longer describes them. Apply `ApplyQueryContext` after the narrowing, or assign `QueryContext.TotalItems` yourself as described in [observing collections](../mongodb/observing-collections.md).
