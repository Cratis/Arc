---
title: Query Contracts
description: Cratis Arc query proxies implement IQuery and IQueryFor for typed parameters, sorting, paging, HTTP method selection, and execution.
---

Core query support in `@cratis/arc` is built on a few contracts. In an application you almost never implement them yourself. The proxy generator writes a class for each backend query, and your code constructs that class and calls it. This page explains what each contract holds so you can read the generated code and the results it returns.

## Implement or consume?

| You want to | Do this |
| --- | --- |
| Call a backend query | Construct the generated proxy and call `perform()` or `subscribe()`. See [Backend Integration](./integration.md). |
| Write code that accepts any query | Type the parameter as `IQuery` or `IQueryFor<TData, TArgs>`. |
| Fake a query in a unit test | Implement `IQueryFor` with a stub. |
| Add a query by hand | Extend `QueryFor` and supply its abstract members. Prefer regenerating proxies from the backend. |

Generated proxies extend `QueryFor` (or `ObservableQueryFor` for live queries). `QueryFor` supplies sorting, paging, configuration and `perform()`. The generated class adds the route, parameter descriptors, model type and default value.

## IQuery

The base interface holds the concerns every query shares:

```typescript
interface IQuery extends ICanBeConfigured {
    setHttpMethod(method: QueryHttpMethod): void;
    get sorting(): Sorting;
    set sorting(value: Sorting);
    get paging(): Paging;
    set paging(value: Paging);
}
```

`ICanBeConfigured` adds `setMicroservice`, `setApiBasePath`, `setOrigin`, `setHttpHeadersCallback` and an optional `setRequestDefaults`. See [Configuration](./configuration.md).

`setHttpMethod` overrides the global `Globals.queryHttpMethod` for one query instance. `QueryHttpMethod` is `Get` (the default), `Query` (RFC QUERY with a JSON body), or `Auto` (try QUERY, fall back to GET for the rest of the session). See [using the HTTP QUERY method](../../../backend/csharp/queries/using-the-http-query-method.md) before sending arguments that must stay out of URLs.

Sorting and paging start as `Sorting.none` and `Paging.noPaging`, and `perform()` sends them only when they are set:

```typescript
import { Paging, Sorting, SortDirection } from '@cratis/arc/queries';

query.sorting = new Sorting('name', SortDirection.descending);
query.paging = new Paging(0, 20);
```

## IQueryFor

`IQueryFor<TDataType, TArguments>` adds the route, typed arguments and execution. It also extends `IHaveParameters`, which exposes the `parameterDescriptors` the runtime uses to fill route placeholders.

```typescript
interface IQueryFor<TDataType, TArguments = object>
    extends IQuery, IHaveParameters {
    readonly route: string;
    readonly requiredRequestParameters: string[];
    readonly defaultValue: TDataType;
    readonly roles: string[];
    get parameters(): TArguments | undefined;
    set parameters(value: TArguments);
    perform(args?: TArguments): Promise<QueryResult<TDataType>>;
}
```

| Member | Role |
| --- | --- |
| `route` | The backend route, with placeholders for route arguments |
| `requiredRequestParameters` | Arguments that must be present, or `perform()` does not send a request |
| `defaultValue` | The data returned when there is no successful response |
| `roles` | Roles the backend requires. `perform()` does not check them, so use them to decide what to show |
| `parameters` | The current arguments, reused when `perform()` gets none |

`perform(args)` makes `args` the current arguments, so later calls can omit them.

## Reading the result

`perform()` resolves to a `QueryResult<TDataType>` rather than the bare model:

```typescript
const query = new AllAccounts();
const result = await query.perform();

if (!result.isAuthorized) {
    showSignIn(result.authorizationFailureReason);
} else if (!result.isValid) {
    showErrors(result.validationResults);
} else if (result.hasExceptions) {
    log(result.exceptionMessages);
} else if (result.hasData) {
    render(result.data);
}
```

| Field | Meaning |
| --- | --- |
| `data` | The deserialized model. When the response has no data it is `[]` for a collection query and `null` for a single-item query. Some failures substitute `defaultValue` |
| `isSuccess` | The request succeeded |
| `isAuthorized`, `isValid`, `hasExceptions` | Why an unsuccessful request failed |
| `validationResults` | Validation failures, including ones raised on the client before any request |
| `paging` | `page`, `size`, `totalItems` and `totalPages` from the server |
| `isReady` | `false` is a transient state for an observable query that has no value yet. It is not a failure |
| `hasData` | `true` when `data` is present, or a non-empty array |

A network failure does not throw. It returns a result with `hasExceptions` set, the exception message, and `defaultValue` as data. The one exception is an aborted request, which rejects with an `AbortError`; see [Validation And Behavior](./validation-and-behavior.md).

## See Also

- [Validation And Behavior](./validation-and-behavior.md)
- [React Queries](../../react/queries/index.md)
