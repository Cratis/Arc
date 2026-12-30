---
title: HTTP contract
description: "The language-neutral Arc wire contract: routes, headers, envelopes, statuses, identity and validation values, and where the C# and JVM implementations differ."
---

This page describes the shared wire contract verified for [C# on ASP.NET Core](/arc/backend/csharp/)
and [Kotlin and Java on Spring Boot](/arc/backend/kotlin/). It covers the common
routes, envelopes, headers, and statuses for clients targeting either host.

The common sections apply to both implementations. Where behavior differs, see
[Where the implementations differ](#where-the-implementations-differ), which names
both behaviors so a client author can see the edge before hitting it.

:::note[Arc for TypeScript]
[Arc for TypeScript](/arc/backend/typescript/) on Node.js is
published on npm. The statements on this page are verified for the C# and JVM implementations.
Arc for TypeScript follows this contract for the capabilities it implements, and a paired
suite checks a bounded set of routes against a C# host. Where it differs, for example by
answering 401 rather than 403 to an anonymous
caller on a protected operation when authentication handlers are configured, its
[HTTP contract reference](/arc/backend/typescript/reference/http-contract/) and
[capability reference](/arc/backend/typescript/reference/capabilities/#deliberate-differences)
say so.
:::

:::note[Arc for Go]
[Arc for Go](/arc/go/) records its supported wire behavior and paired snapshot
checks in its [parity reference](/arc/go/parity/). Those bounded checks do not
verify every route, command, identity, or streaming behavior on this page. Use
Go's implementation guides for hosting and generation; do not treat this C#/JVM
contract as a full Go conformance claim.
:::

:::note[This is the contract, not a host guide]
Configuration keys, framework registration, and runtime tuning are implementation
concerns. See the [C# backend documentation](/arc/backend/csharp/) and the
[Kotlin and Java backend documentation](/arc/backend/kotlin/) for those, and the
[JVM conformance notes](/arc/backend/kotlin/reference/http-contract/) for the paired
HTTP evidence that backs the JVM side. For Arc for TypeScript, see its
[backend documentation](/arc/backend/typescript/).
:::

## Routes and methods

| Endpoint | Method | Contract |
| --- | --- | --- |
| Command route | `POST` | JSON command body; returns a command result envelope. |
| `<command-route>/validate` | `POST` | Runs authorization and validation without invoking the handler. |
| Query route | `GET` | Arguments in query-string parameters; returns a query result envelope. |
| Query route | `QUERY` | Structured JSON request body; enabled by default; responds with `Cache-Control: no-store`. |
| Observable query route | `GET` | HTTP snapshot, direct SSE when the request accepts `text/event-stream`, or a direct WebSocket upgrade. |
| `/.cratis/queries/ws` | WebSocket | Multiplexed observable-query hub. |
| `/.cratis/queries/sse` | `GET` | Multiplexed SSE hub; the stream opens with a `Connected` message carrying the connection ID. The GET can also subscribe to one query. |
| `/.cratis/queries/sse/subscribe` | `POST` | Adds or revision-replaces a subscription on an established SSE connection. |
| `/.cratis/queries/sse/unsubscribe` | `POST` | Cancels a subscription or records its revision tombstone. |
| `/.cratis/commands` | `GET` | Command introspection metadata. Access differs by backend; see [the divergence note](#introspection-access-is-configurable-on-net). |
| `/.cratis/queries` | `GET` | Query introspection metadata. Access differs by backend; see [the divergence note](#introspection-access-is-configurable-on-net). |
| `/.cratis/queries/health` | `GET`, `QUERY` | Current observable connection and subscription health, served as an observable query. |
| `/.cratis/me` | `GET` | Registered only when an identity details provider is registered. |
| `/.cratis/identity-details/schema` | `GET` | Always registered; returns `{}` when no provider is registered. |
| `/.cratis/context` | `GET` | Development context for a tool such as Lens: `tenantHeader` (the header that selects the tenant, or `null` when the tenant is not selected by a header), `replaceIdentityHeaders` and the `headers` to send. Follows the discovery access of the user and tenant routes. |
| `/.cratis/users` | `GET` | Development-user discovery; returns an array, or `[]` when no provider contributes. Access differs by backend; see [the divergence note](#introspection-access-is-configurable-on-net). |
| `/.cratis/tenants` | `GET` | Development-tenant discovery; returns an array, or `[]` when no provider contributes. Access differs by backend; see [the divergence note](#introspection-access-is-configurable-on-net). |

Conventional routes are built from the configured route prefix (`api` by default),
the artifact's namespace with the configured number of leading segments skipped,
kebab-cased, and the artifact name. An explicitly declared path is preserved exactly.
The QUERY method is registered alongside GET for every query route, including
observable ones, and can be switched off so query routes accept GET only.

## Request headers

| Header | Behavior |
| --- | --- |
| `X-Correlation-ID` | The correlation header, configurable. A valid UUID is reused; a missing or invalid value is replaced. The effective UUID is echoed on the response under the configured name. See [Correlation](#correlation). |
| `X-Allowed-Severity` | The maximum nonblocking validation severity for the request. C# caps it at `Warning` by default; commands or the host can explicitly opt in to a higher maximum. See [the divergence note](#x-allowed-severity-parsing-and-reach) before relying on it. |
| `x-cratis-tenant-id` | The tenant header, configurable. See [Tenant resolution](#tenant-resolution). |
| `X-Ignore-Warnings` | C# MVC controller hosts only: `true` keeps only `Error` validation results in a command or query result, even when warnings are treated as errors. Model-bound endpoints ignore it. |

Header lookup is case-insensitive, as HTTP requires.

## Correlation

Correlation is diagnostic identity. It never carries authority, and no part of the
contract grants a caller anything on the strength of a correlation value.

- An inbound correlation header value is reused only when it is a syntactically valid
  UUID. Anything else - including an empty value or arbitrary text - is replaced by a
  freshly generated identifier.
- The effective value is always emitted in canonical UUID form, so client-supplied text
  never reaches a response header.
- Every Arc response carries the configured correlation header.
- The same value appears as `correlationId` in the command and query result envelopes,
  so a caller can correlate a response body with its transport header without parsing
  anything.

## QUERY body

The QUERY request body carries what a GET would put in the query string:

```json
{
  "arguments": { "name": "Ada" },
  "paging": { "page": 0, "pageSize": 25 },
  "sorting": { "field": "name", "direction": "desc" }
}
```

`arguments`, `paging`, and `sorting` are all optional. `paging` takes `page` (zero-based)
and `pageSize`; `sorting` takes `field` and `direction`. A QUERY response always carries
`Cache-Control: no-store`.

Argument names are matched case-insensitively against the query's declared parameters,
and a matched value is converted to the parameter's declared type. `asc`, `ascending`,
`desc`, and `descending` all select their direction case-insensitively, and any other
value is rejected as `malformedRequest` with 400 rather than being sorted some other way.

Over GET the same request is expressed with reserved query-string parameters `page`,
`pageSize`, `sortBy`, and `sortDirection`. These four reserved keys are matched case-insensitively
(`sortby` and `SORTBY` also work); every other parameter is an argument.

## Unknown fields

A command body is deserialized into the command type by the host's configured JSON
reader. Neither implementation turns on strict unknown-property rejection for that
reader, so a command body carrying a field the command does not declare executes the
command with the extra field discarded. `{"value":"hello","unexpected":"extra"}` is
accepted, and `unexpected` is dropped.

This holds for the command route and its `/validate` sibling alike. The QUERY envelope
is stricter on one implementation only - see
[Unknown fields in the QUERY envelope and in query arguments](#unknown-fields-in-the-query-envelope-and-in-query-arguments).

## Observable query transport

An observable query is a query whose result is a stream rather than a value. The same
route serves three transports, selected by the request.

### HTTP snapshot

A plain GET returns the stream's current value as an ordinary query result with 200 when
one can be read. When the stream has not yet produced a value, the response is a
not-ready query result - `isReady: false`, no exception - with `202 Accepted`. A caller
that would rather wait sends `waitForFirstResult=true`, optionally with
`waitForFirstResultTimeout` in seconds, and the host waits for the first result within a
bounded budget. Both parameters are reserved: they are never treated as query arguments.

While waiting, expiry of that budget returns `408 Request Timeout` with an error envelope,
and a stream that completes without ever producing a value returns 500.

Not-ready is a transient state, not a failure. `hasExceptions` stays false so a client
does not read a pending stream as a crash.

### Direct SSE

A GET whose `Accept` header includes `text/event-stream` upgrades the same route to
Server-Sent Events. Each emission is written as exactly:

```text
data: {query result envelope}

```

That is the `data:` field prefix, a space, the JSON envelope, and two newlines. There is
no event name and no `id:` field.

### Direct WebSocket

A WebSocket upgrade on the same route carries a message envelope with a string `type` of
`Data`, `Ping`, or `Pong`. A `Data` message carries the query result envelope in `data`;
`Ping` and `Pong` carry a Unix-millisecond `timestamp`.

### Multiplexed hubs

`/.cratis/queries/ws` and `/.cratis/queries/sse` multiplex many subscriptions over one
connection. Hub messages use a shared envelope with exact PascalCase `type` values:
`Subscribe`, `Unsubscribe`, `QueryResult`, `Unauthorized`, `Error`, `Ping`, `Pong`, and
`Connected`, alongside `queryId`, `revision`, `payload`, `timestamp`,
`keepAliveIntervalMs`, and `supportsSubscriptionRevisions`.

A hub connection opens with a `Connected` message whose `payload` is the server-assigned
connection ID, and which carries `keepAliveIntervalMs` and
`supportsSubscriptionRevisions: true`. SSE clients pass that connection ID on the
subscribe and unsubscribe POST bodies to correlate them with the stream.

A subscribe payload is flat:

```json
{
  "connectionId": "…",
  "queryId": "client-assigned",
  "revision": 1,
  "request": {
    "queryName": "MyApp.Authors.Listing.AllAuthors",
    "arguments": { "name": "Ada" },
    "page": 0,
    "pageSize": 25,
    "sortBy": "name",
    "sortDirection": "desc",
    "transferMode": "delta"
  }
}
```

`arguments` is a map of string values. `revision` is optional; when present it must be a
positive integer no greater than 9007199254740991, the JavaScript safe-integer limit,
and it orders operations for one `queryId` so a duplicate is idempotent, a stale message
is ignored, and an unsubscribe tombstone can arrive before a delayed subscribe. Result
and terminal messages echo `queryId` and `revision`.

`transferMode` is matched case-insensitively. `full` sends each snapshot without a change
set; `delta` sends a full first snapshot and then only a change set. It is a preference
about how much of each snapshot travels, not part of what the subscription means, so a
textual value outside the known set is served exactly as one that sent no `transferMode`
at all: snapshot plus change set on every result.

Each subscription is authorized independently by the ordinary query pipeline. A
subscription the caller may not have terminates with an `Unauthorized` message for that
`queryId` without disturbing the connection's other subscriptions. An unknown SSE
connection ID returns 404.

#### SSE stream that carries its subscriptions

`POST /.cratis/queries/sse` with `Content-Type: application/json` and the body
`{ "subscriptions": [ { "queryId", "revision", "request" } ] }` opens a stream for those
subscriptions. Each entry is the subscribe POST body without `connectionId`. The response is the
SSE stream, so the subscriptions live on the instance that serves it and no later request has to
reach that instance. It needs no option and no instance affinity, it carries the request's own
headers (tenant, `Accept-Language`, authorization), and its arguments are not limited in size or
written to access logs as part of a URL. To change the set, open a new stream with the whole set
and close the old one after the new one sent `Connected`.

A body that is not JSON returns 415. An empty list, a missing query name, an invalid revision or a
repeated `queryId` returns 400, and more than 512 subscriptions 413. Frames are tagged with the
`queryId` and `revision` of their subscription; a denied query gets an `Unauthorized` frame. One
subscription sent as the body itself is accepted too. A server without this endpoint answers 404
or 405.

#### Single-request SSE subscribe

`GET /.cratis/queries/sse?subscribe=<base64url(JSON)>` opens a stream and subscribes to
one query using the same server instance. Use the subscribe POST body without
`connectionId` (ignored if supplied), encoded as UTF-8 JSON and unpadded base64url. The
limit is 4 KiB for the encoded parameter, which also bounds decoded size. Oversize
parameters return 414; malformed parameters, missing required values or invalid
revisions return 400. Query arguments may appear in access logs. Never include tokens
or credentials in them.

The server is opt-in: set `Cratis:Arc:Query:SingleRequestSubscribe` to `true`. A GET with credentials is not preflighted by browsers, so while the option is off (the default) `subscribe` returns 400 before anything runs and `Connected` does not advertise the capability. When on, a request whose `Origin` is neither the application's own origin nor listed in `AllowedWebSocketOrigins` (or that is `Sec-Fetch-Site: cross-site` without an `Origin`) returns 403 before anything runs. The limit counts the parameter only; Kestrel's 8,192-byte limit covers the whole request line and headers.

The SSE `Connected` frame then advertises `supportsSingleRequestSubscribe: true`. With this
capability the subscription follows `Connected`, uses the GET credentials and tenant,
and emits the same `Unauthorized` frame without query data on denial. The legacy
subscribe POST also returns 401 on denial; the already-open GET does not. Close the
stream to unsubscribe; replay the `subscribe` parameter to reconnect. If `Connected`
lacks the capability, use the existing stream's ID in the subscribe POST. Legacy SSE
GET and POST requests must still be routed to the same instance.

## Tenant resolution

A tenant is resolved per request from configured sources - most commonly the
`x-cratis-tenant-id` header, with a query parameter, the request host, a principal claim,
or a fixed value as alternatives. The resolved tenant is established for the request
before the command or query runs, and applies to HTTP requests, SSE subscriptions, and
WebSocket handshakes alike.

## Authentication and introspection

When authentication handlers are registered, they run in order and the first handler that
recognizes the request decides the outcome:

- An **authenticated** result supplies the request principal, and the chain stops.
- A **failed** result is terminal. No later handler runs, and no later handler can
  override the rejection with a success. The failure surfaces only as a generic 401.
- An **anonymous** result means the handler did not recognize the request and lets later
  handlers try. Anonymous is the final outcome only when no handler recognized the
  request at all.

An artifact marked to allow anonymous access proceeds without an authenticated result.
The introspection, development-user, development-tenant, and identity-schema routes are
the discovery routes. The JVM serves them anonymously; the C# host serves them anonymously
only in Development by default (see
[Introspection access is configurable on .NET](#introspection-access-is-configurable-on-net)).

`/.cratis/commands` returns, for each command, its name, namespace, route, type, a
single-line documentation summary taken from the source language's doc comments (empty
when the artifact carries none), and a JSON schema for the payload. `/.cratis/queries`
returns the same for each query plus its fully qualified query name and an arguments
schema whose `required` list holds the parameters the query actually requires.

:::caution[Introspection exposes your operation surface]
These endpoints expose operation names, types, routes, and schemas to any caller who can
reach them, regardless of whether that caller may execute the operations. The C# host
requires an authenticated caller outside Development by default. On the JVM they are
always anonymous: restrict these exact paths at trusted ingress if that metadata is
sensitive.
:::

## Command result envelope

| Field | Type | Notes |
| --- | --- | --- |
| `correlationId` | UUID | Always present. |
| `isAuthorized` | Boolean | Authorization outcome. |
| `validationResults` | Array | Always present, including when empty. |
| `exceptionMessages` | Array | Always present; production redaction replaces detail. |
| `exceptionStackTrace` | String | Empty when redacted or absent. |
| `authorizationFailureReason` | String | Empty when absent. |
| `isRetryable` | Boolean | C#: true when the failure is temporary and the same request can succeed when retried. A retryable result is an error, never a denial: `isAuthorized` stays true. |
| `retryAfter` | String (TimeSpan `[d.]hh:mm:ss[.fffffff]`) | C#: present only on a retryable result that has a server delay hint; omitted otherwise. Clamped to between zero and one hour. |
| `isValid` | Boolean | True only when `validationResults` is empty, regardless of severity. |
| `hasExceptions` | Boolean | True when `exceptionMessages` is nonempty. |
| `isSuccess` | Boolean | Authorized, valid, and exception-free. |
| `response` | Any | Omitted when null. A failed result never carries a response. |

`isValid`, `hasExceptions`, and `isSuccess` are derived, not independent inputs. A
response produced by a handler is taken back before serialization when the command did
not ultimately succeed, so a client never receives a value it must not act on alongside
a failure.

Outside Development, exception messages and stack traces are replaced by a generic
message before serialization. The full detail is logged server-side first, and the
correlation ID is retained, so `hasExceptions` - and therefore the status code - is
unchanged by redaction.

## Query result envelope

| Field | Type | Notes |
| --- | --- | --- |
| `correlationId` | UUID | Always present. |
| `data` | Any | The query data; omitted when null. |
| `isReady` | Boolean | False for an observable query that has not produced its first result. |
| `notReadyHint` | String | C#: present only on a plain-HTTP observable `202` response; names the `waitForFirstResult=true` query-string key. Omitted otherwise. |
| `isAuthorized` | Boolean | Authorization outcome. |
| `validationResults` | Array | Always present, including when empty. |
| `exceptionMessages` | Array | Always present; production redaction replaces detail. |
| `exceptionStackTrace` | String | Empty when redacted or absent. |
| `authorizationFailureReason` | String | C#: the authorization failure reason; empty when absent. |
| `isRetryable` | Boolean | C#: true when the failure is temporary and the same request can succeed when retried. |
| `paging` | Object | Always present. |
| `changeSet` | Object | Present only for a delta-mode observable emission. |
| `isValid` | Boolean | True only when `validationResults` is empty. |
| `hasExceptions` | Boolean | True when `exceptionMessages` is nonempty. |
| `isSuccess` | Boolean | Ready, authorized, valid, and exception-free. |

`paging` carries `page` (zero-based), `size`, `totalItems`, and a calculated `totalPages`
that is zero when `size` is zero and otherwise `totalItems` divided by `size`, rounded up.

When `changeSet` is absent, `data` is the complete current snapshot.

## HTTP statuses

| Condition | Status |
| --- | --- |
| Successful command or query | 200 |
| Query not ready | 202 |
| Validation failure, malformed request, or an unresolvable command dependency | 400 |
| Authentication failure | 401 |
| Command or query authorization failure | 403 |
| Observable wait for the first result timed out | 408 |
| Pipeline or host exception | 500 |
| Retryable failure (C#) | 503 |

Status selection is ordered, and the order matters when a result carries more than one
kind of failure: success first, then authorization failure (403), then validation
failure (400), then not-ready (202), then retryable failure (503), then exception (500).
A failed result never exposes a response value.

On C#, a result is retryable when, for example, an availability decision could not be
made, a context value it needs was unavailable, or Chronicle temporarily refused an
append. The body carries `isRetryable: true`, so a client can retry the same request later.
A retryable command result with a delay also sends `Retry-After` in delta-seconds, rounded up.
A command result that mixes a temporary refusal with a permanent failure (validation, authorization, a constraint violation or an exception) is not retryable and answers with the permanent failure's status and no `Retry-After`. A command that already committed a write, on the event log, the outbox or the system sequence, or through an inner command, or whose commit outcome is unknown, is not retryable either, because retrying would repeat it. Neither is a command whose operations ran and could not be compensated after the refusal.

A malformed or wrong-typed request body is a client error, not a server fault: it becomes
a validation failure carrying the `malformedRequest` reason without echoing arbitrary parser messages.
On C# model-bound execute and `/validate` routes, authentication, roles, scheme selection,
and explicitly resource-free policies run before that failure is reported: denied callers
receive 403, while admitted callers receive 400 with the normalized JSON member path when
available. If any named policy needs a resource, the policy set is skipped for the
unbindable body; no authorization command filters run. Arc-owned explicit-offset refusals
have a showable message. See [C# command input binding](backend/csharp/commands/input-binding.md)
for the exact policy classification, member normalization, and MVC differences. This
C# precedence and member behavior is not a guarantee about the JVM implementation.

## Identity contract

`/.cratis/me` returns 401 for an unauthenticated principal, 403 when the details provider
rejects the caller, and 200 on success with:

```json
{
  "id": "…",
  "name": "…",
  "isAuthenticated": true,
  "isAuthorized": true,
  "roles": ["…"],
  "details": { }
}
```

`details` is application-specific and its shape is the one described by
`/.cratis/identity-details/schema`.

The identity is always derived from the authenticated principal of the request. Clients
read it from this response body; neither the C# nor the JVM implementation treats an identity cookie sent by the
client as input. Whether a successful response also sets a `.cratis-identity` cookie
differs between the implementations - see
[the identity cookie](#the-identity-cookie-is-only-written-by-the-jvm). Arc's frontend
packages read it only when `/.cratis/me` answers 404, as a transitional fallback.

## Validation result

Every validation result carries:

| Field | Type | Notes |
| --- | --- | --- |
| `severity` | Number | See the severity table below. |
| `message` | String | A developer-facing diagnostic, free to change. |
| `members` | Array of string | The member names the result applies to. |
| `state` | Any | Optional, application-supplied. |
| `reason` | String | What composed the result. Defaults to `rule`. |
| `reasonDetail` | String | Optional finer identity within `reason`. |

| Severity | Wire value |
| --- | --- |
| `Unknown` | 0 |
| `Information` | 1 |
| `Warning` | 2 |
| `Error` | 3 |

`reason` is an **open set**, not an enum. Rejections are composed in Arc, in Chronicle,
and in application code, and a closed set would make every new kind a breaking change for
whoever switches over it. A client must tolerate values added later. The current values
are:

| Reason | Meaning |
| --- | --- |
| `rule` | An application-authored rule rejected the input. The message is the author's; show it. |
| `concurrencyViolation` | The target moved on since it was read. Retryable: re-read and resubmit. |
| `constraintViolation` | A store-level constraint rejected the write. |
| `validatorFailed` | A validator threw, and the framework substituted a result. Nothing of the authored rules survives. |
| `dependencyUnavailable` | Something the command needed was not available, so no rule was ever evaluated. |
| `malformedRequest` | The request itself could not be read or bound. No rule was reached. |
| `frameworkFailure` | The framework could not fulfill a command contract or complete its effects. Framework-composed; the message is not meant for end users. |

`reason` is the machine-readable counterpart to `message`, and `reasonDetail` says which
specific thing within that category produced the result - which constraint, for example -
so a client can branch on identity instead of matching prose.

`isValid` is false whenever `validationResults` is nonempty, **regardless of severity**.
Severity filtering happens before results reach the envelope, driven by the
`X-Allowed-Severity` header and the artifact's own settings; anything that survives that
filter is blocking.

`message`, `members`, `state`, `reason`, and `reasonDetail` are all client-visible and are
not redacted the way exception detail is. Keep secrets out of every field.

## Where the implementations differ

Everything above is common. The following is not, and each entry matters to someone
writing a client or reasoning about security. Each one names what the C# implementation
does and what the JVM implementation does. These comparisons do not claim TypeScript
parity: for that backend's verified behavior and deliberate differences, use its
[HTTP contract reference](/arc/backend/typescript/reference/http-contract/) and
[capability reference](/arc/backend/typescript/reference/capabilities/).

### The identity cookie is only written by the JVM

- **C#**: `/.cratis/me` does not set a cookie. It ignores any `.cratis-identity` cookie the
  client sends, and expires it. Earlier versions wrote a client-readable cookie and trusted
  it ahead of the principal; see
  [migrating from the identity cookie](/arc/backend/csharp/identity/migrating-from-the-identity-cookie/).
- **JVM**: a successful response sets a client-readable (`HttpOnly=false`) `.cratis-identity`
  cookie holding the Base64-encoded response JSON, `SameSite=Lax` with `Path=/`, and a
  `Secure` policy documented in the
  [JVM conformance notes](/arc/backend/kotlin/reference/http-contract/). It is not used to
  establish the principal.

### SSE connection ownership is compared on a different set of values

Both implementations verify that the caller of an SSE control POST is the caller that
opened the GET stream, and both answer a mismatch with 404 - the same status as an unknown
connection, so neither endpoint confirms that someone else's connection ID exists. What
they compare is not the same.

The SSE control endpoints take a `connectionId` in the POST body and act on the stream it
names.

- **C#**: the identity that opened the GET stream is captured once, while that request is
  still in flight, and each subsequent POST is compared against it on the identity
  identifier claim and authentication state. The display name and the resolved tenant are
  not compared: the name is mutable and a control POST is authorized with its own tenant
  rather than the connection's.
- **JVM**: the handshake captured when the GET stream opened is compared with the
  handshake of the POST request on principal ID, principal name, authentication state, and
  resolved tenant.

A connection opened by an unauthenticated caller carries no identity to bind to on either
implementation, so ownership cannot be distinguished between anonymous callers.

**Why it matters**: a client may not assume a control POST issued under a different
identity will be honored, and may not treat 404 as proof that a connection does not exist.
A connection whose caller has been re-authenticated under the same identity - a token
refresh while the stream stays open - keeps working on C#; on the JVM a change to the
principal name or the resolved tenant ends it. Do not treat a connection ID as a
bearer-style secret on either implementation.

### Query health access differs

`/.cratis/queries/health` reports connection and subscription identifiers, remote IP
addresses, user agents, and user identities.

- **C#**: the endpoint allows anonymous callers in Development and requires an
  authenticated caller everywhere else by default. Set
  `Cratis:Arc:QueryHealth:RequireAuthentication` to override the environment default, and
  `Cratis:Arc:QueryHealth:Roles` to require one of the listed roles in every environment.
  See [Query health](backend/csharp/queries/query-health.md).
- **JVM**: the route requires an authenticated caller whenever authentication handlers are
  configured.

**Why it matters**: a client may not assume the same access rules on both. A C# host in
Development, or one that sets `RequireAuthentication` to `false`, exposes the diagnostics
anonymously; restrict the path at ingress there if they are sensitive.

### Observable HTTP snapshot readiness

Both implementations return 200 when a current value can be read and 202 when it cannot,
but what counts as readable differs with the stream type each runtime uses.

- **C#**: the host reflects for a `Value` property on the streaming result. A
  `BehaviorSubject`-shaped observable exposes one and returns 200; a MongoDB-backed
  subject does not, so a GET returns 202 even when data exists in the collection.
- **JVM**: a `StateFlow` already holds a value and returns 200; a cold `Flow` or a JDK
  `Flow.Publisher` has nothing to serve yet and returns 202.

Arc's own `/.cratis/queries/health` is a worked example: on C# it is an observable query
whose returned subject exposes no `Value` property, so a plain GET answers 202 with a
not-ready envelope even though health data exists. Accept `text/event-stream`, upgrade to
WebSocket, or pass `waitForFirstResult=true` to read it over HTTP.

**Why it matters**: a client that treats 202 as an error will break against perfectly
healthy backends. Treat 202 as "subscribe, or retry with `waitForFirstResult=true`".

### Introspection metadata depth

- **C#**: command metadata is `name`, `namespace`, `route`, `type`,
  `documentationSummary`, and `payloadSchema`. Query metadata is the same plus
  `fullyQualifiedName` and `argumentsSchema`. Authorization, per-property validation
  metadata, transport, paging support, and HTTP-method preference are not reported.
- **JVM**: reports the above and additionally authorization, properties, and validation
  metadata for commands, and transport, paging support, and HTTP preference for queries.
  Query parameter metadata reports `hasDefault` for a defaulted Kotlin parameter, and the
  arguments schema excludes defaulted parameters from `required`. UUID and textual
  `java.time` terminals - `LocalDate`, `LocalTime`, `LocalDateTime`, `Instant`,
  `OffsetDateTime`, `ZonedDateTime`, `OffsetTime`, `Duration`, and `Period` - appear as
  scalar `string` schemas, including as collection elements, rather than object schemas.

The reported `route` is not necessarily callable. C# query introspection applies an
explicit `[Path]` if present, but it does not reflect all final route deduplication
or replacement decisions.

**Why it matters**: tooling built against the JVM's richer metadata degrades rather than
fails on a C# host, but tooling that *requires* `hasDefault` or authorization metadata
will find it absent, and tooling that treats an introspected `route` as a callable URL
may miss routes replaced during mapping. Neither implementation exposes a default
expression or an invented default value.

### Unknown fields in the QUERY envelope and in query arguments

- **C#**: the QUERY envelope is deserialized permissively. An undeclared envelope field is
  ignored, and a query argument whose name matches no declared parameter is carried
  through as a raw string rather than rejected.
- **JVM**: Arc validates the envelope's field set itself - only `arguments`, `paging`, and
  `sorting`, with only `page`/`pageSize` and `field`/`direction` inside them - and rejects
  an undeclared field with 400 and `malformedRequest`. An argument name matching no
  declared parameter, and two argument names colliding after case folding, are rejected
  the same way. Page values must be nonnegative.

**Why it matters**: a client typo in the envelope or an argument name fails loudly on a
JVM host and silently on a C# host. Do not rely on either behavior; send exactly the
fields the query declares.

### `X-Allowed-Severity` parsing and reach

- **C#**: the header is read on the command route only, and only as an integer. A
  non-numeric value such as `Warning` is silently ignored, and so is an out-of-range
  number. C# caps valid values at `Warning` by default before execution and validation.
  `[AllowCallerValidationSeverity]` replaces the host maximum for a command;
  `Command.IgnoreCallerAllowedSeverity` ignores the header even with an opt-in.
  Blocking policies and the read-protection-On floor still apply in the built-in pipeline.
- **JVM**: the header is accepted as a case-insensitive severity name or as the numeric
  wire value, on commands, queries, and hub subscriptions. A value that parses as neither
  is rejected as `malformedRequest`.

**Why it matters**: send the numeric wire value - `0`, `1`, `2`, or `3` - if the header
has to work on both. Do not send a name, and do not assume it affects queries.

### Admission control and request limits

- **C#**: there is no connection or subscription admission control and no request-body
  size gate in Arc itself. 429 and 413 responses come from the surrounding host or
  infrastructure. A [retryable command result](#http-statuses) carries a `Retry-After`
  header when the result has a delay.
- **JVM**: the host bounds concurrent Arc operations, physical observable connections,
  subscriptions per connection, outbound frames, inbound WebSocket message bytes,
  connection lifetime, and retained revision tombstones. Exhaustion fails closed: 503 with
  `Retry-After` for connection or request admission, 429 for SSE subscription exhaustion.
  A command or QUERY body exceeding the configured byte limit returns 413, counted while
  streaming even when `Content-Length` is absent.

**Why it matters**: a client that handles 429 and 503 with backoff works on both; a client
that does *not* will appear to work against C# and then fail under load against a JVM host.

### Unsupported HTTP methods

- **C#**: under ASP.NET Core hosting, a matched route with an unsupported method returns
  405 with an `Allow` header, from ASP.NET Core routing. Under Arc's self-hosted
  `HttpListener` host, routes are keyed by method and path together, so an unsupported
  method falls through to 404.
- **JVM**: an unsupported method returns 405 with an `Allow` header.

**Why it matters**: do not use 405 versus 404 to probe whether a route exists.

### Tenant resolution strategy and enforcement

- **C#**: one resolver strategy is selected by configuration - header, query parameter,
  subdomain, claim, fixed, or development. There is no option to require a resolved
  tenant, so an unresolved tenant does not itself fail the request.
- **JVM**: a configured resolver *chain* runs once per HTTP request, SSE subscription, or
  WebSocket handshake, over headers, query parameters, the server host, and captured
  principal claims. With `tenancy.required=true` an unresolved request returns 400, or
  fails the WebSocket handshake. An authenticated caller with tenant-membership claims
  who selects another tenant receives a generic 403.

**Why it matters**: a client cannot infer tenancy enforcement from the protocol. Send the
tenant header explicitly rather than relying on host-side inference.

### Authentication handler chain hosting

- **C#**: Arc's own `IAuthenticationHandler` chain is invoked by the self-hosted
  `HttpListener` host. Under ASP.NET Core hosting, authentication is ASP.NET Core's own,
  and Arc's anonymous metadata maps to ASP.NET Core's allow-anonymous metadata.
- **JVM**: Arc's authentication filter runs the registered `AuthenticationHandler` and
  `AsyncAuthenticationHandler` beans for Arc routes, ordered ahead of the rest of the Arc
  pipeline and behind Spring Security's chain.

**Why it matters**: the 401 a client sees is the same either way, but *where* credentials
are validated - and therefore which configuration governs them - is not.

### Introspection access is configurable on .NET

- **C#**: `Cratis:Arc:Introspection` controls the discovery routes: `/.cratis/commands`,
  `/.cratis/queries`, `/.cratis/users`, `/.cratis/tenants` and
  `/.cratis/identity-details/schema`. `Enabled` (default `true`) maps or unmaps the two
  catalog routes. `IdentityDiscovery` (default `true`) maps or unmaps users, tenants and
  the identity-details schema. Set both switches to `false` to remove all discovery routes
  without discovery authentication enforcement checks or exposure warnings; `/.cratis/me`
  is unchanged. `RequireAuthentication`, when not set, serves the mapped discovery routes
  anonymously in Development and requires an authenticated caller elsewhere; outside
  Development a host that cannot authenticate callers leaves them unmapped (404). `true`
  requires authentication everywhere and `false` exposes them anonymously everywhere. An
  anonymous request to a protected route returns 401 on Arc.Core. `Roles` (default unset,
  implies authentication) makes a caller without any listed role receive 403 on Arc.Core. On ASP.NET Core, the response depends on the authentication scheme's
  challenge or forbid behavior (for example, cookies can redirect).
  Unsigned forwarded identity headers (`x-ms-client-principal*`) authenticate nothing,
  on the catalog or anywhere else, until the host sets `Cratis:Arc:TrustForwardedIdentityHeaders`
  (default `false`); a request carrying only those headers is anonymous and gets 401 from
  a protected catalog. The older `Introspection:TrustForwardedIdentityHeaders` is an
  obsolete alias that turns on the host-wide setting.
  - A custom handler that relies on forwarded headers must check the same opt-in itself
    and return an anonymous result without it, so the request returns 401.
  - With no authentication handler at all, a request to an endpoint marked as requiring
    authentication fails with `AuthenticationRequiredWithoutHandlers` rather than
    proceeding.
- **JVM**: the introspection routes are always anonymous; there is no option to unmap or
  protect them.

**Why it matters**: a client or tool reading the catalog can get 401 or 403, or a missing
route, from a C# host but not from a JVM host. Only opt in to forwarded identity headers
behind trusted ingress that authenticates callers, strips client-supplied identity
headers, and prevents direct backend access.

### Correlation identifier edge cases

- **C#**: the all-zero UUID is treated as not-set and replaced with a generated
  identifier. Correlation is established by the Arc endpoint handlers, so it covers Arc
  routes.
- **JVM**: a servlet filter registered on `/*` establishes one identifier for every
  request reaching the host, whether Arc owns the route or not, ordered ahead of Spring
  Security and Arc authentication. The all-zero UUID parses as a UUID and is reused.

**Why it matters**: do not send the zero UUID and expect it back. The identifier you
observe on a C# host may differ from the one you sent in exactly that case.

### Development user and tenant discovery

- **C#**: `/.cratis/users` and `/.cratis/tenants` concatenate the results of every
  registered provider in discovery order, without deduplication.
- **JVM**: results are aggregated from ordered provider beans and deduplicated by
  identifier - the first item for each identifier wins.

**Why it matters**: a client rendering a development user picker may see duplicate
identifiers on a C# host if two providers contribute the same one.

## Related

- [C# backend documentation](/arc/backend/csharp/)
- [Kotlin and Java backend documentation](/arc/backend/kotlin/)
- [JVM conformance notes](/arc/backend/kotlin/reference/http-contract/)
- [Arc for TypeScript HTTP contract reference](/arc/backend/typescript/reference/http-contract/)
- [Glossary](glossary.md)
- [Understanding the proxy boundary](understanding-the-proxy-boundary.mdx)
- [Understanding identity and access](understanding-identity-and-access.mdx)
