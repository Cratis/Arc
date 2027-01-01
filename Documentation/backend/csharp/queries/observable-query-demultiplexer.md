---
title: Observable query hub protocol
description: Cratis Arc multiplexes observable queries over WebSocket and SSE, with subscription revisions, transfer modes, and per-query authorization.
---
<!-- Copyright (c) Cratis. All rights reserved.
Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

## Endpoints

The demultiplexer carries multiple named observable queries over one connection. **Both WebSocket and SSE are multiplexed.** Arc maps four fixed routes:

| Method/transport | Route | Purpose |
| --- | --- | --- |
| WebSocket upgrade | `/.cratis/queries/ws` | Bidirectional subscription and result messages |
| GET, SSE | `/.cratis/queries/sse` | Long-lived output stream, with optional initial subscription |
| POST, JSON | `/.cratis/queries/sse/subscribe` | Add/replace a subscription on an SSE connection |
| POST, JSON | `/.cratis/queries/sse/unsubscribe` | End a subscription on an SSE connection |

A direct per-query SSE GET is a different protocol: it streams plain `QueryResult` frames for that route, not hub envelopes. See [cURL streaming](using-observable-queries-with-curl.md#stream-updates-over-sse).

## Message types

`ObservableQueryHubMessage.Type` has its own `JsonStringEnumConverter`. The server emits the following **PascalCase string values**, not the camelCase field names or numeric enum constants. Numeric values are listed only to identify the enum; use strings in new protocol clients.

| `type` | Enum value | Purpose/payload |
| --- | --- | --- |
| `Subscribe` | 0 | Client sends a subscription request in `payload` |
| `Unsubscribe` | 1 | Client ends `queryId` |
| `QueryResult` | 2 | Server sends a `QueryResult` in `payload` |
| `Unauthorized` | 3 | Server denies the subscription |
| `Error` | 4 | Server sends an error string in `payload` |
| `Ping` | 5 | Keep-alive; `timestamp` is Unix milliseconds |
| `Pong` | 6 | Echo of a ping timestamp |
| `Connected` | 7 | Connection ID in `payload`, plus capability/keep-alive metadata |
| `Unavailable` | 8 | Temporary guard failure ends the owning revision of `queryId`; no data |

Envelope properties are `type`, `queryId`, `revision`, `payload`, `timestamp`, `keepAliveIntervalMs`, `supportsSubscriptionRevisions`, and `supportsUnavailable`. Not every field is meaningful on every message; nullable/default fields may be omitted according to serializer configuration.

## WebSocket transport

After upgrade, the server sends `Connected` before reading subscriptions. Illustrative frame (null fields omitted for readability):

```json
{
  "type": "Connected",
  "payload": "ws-1",
  "supportsSubscriptionRevisions": true,
  "keepAliveIntervalMs": 30000
}
```

For the `Banking.Accounts.DebitAccount.ObserveAccounts` method in the [model-bound example](model-bound/observable-queries.md), send:

```json
{
  "type": "Subscribe",
  "queryId": "accounts-list",
  "revision": 1,
  "payload": {
    "queryName": "Banking.Accounts.DebitAccount.ObserveAccounts",
    "arguments": { "minimumBalance": "0" },
    "page": 0,
    "pageSize": 25,
    "sortBy": "name",
    "sortDirection": "asc",
    "transferMode": "delta"
  }
}
```

`queryName` is the fully qualified **performer name**, not its HTTP path. `queryId` is chosen by the client and is unique per active subscription within that connection. Arguments are a string-value dictionary; nested JSON/array binding is not added by this protocol. Paging, sorting, and transfer mode are optional request properties.

Updates carry `type: "QueryResult"`, the matching `queryId` and revision, and the [result envelope](query-pipeline.md#query-result-metadata) in `payload`. Subscribe again with a different `queryId` to observe another query on the same connection. To end the first subscription:

```json
{ "type": "Unsubscribe", "queryId": "accounts-list", "revision": 1 }
```

A client `Ping` receives a `Pong` with its timestamp. Connection shutdown disposes the connection's subscriptions; it is not a durable replay checkpoint.

## SSE transport

### Stream that carries its subscriptions

`POST /.cratis/queries/sse` with `Content-Type: application/json` opens a stream for the subscriptions in its body. Each has the fields of the subscribe body below without `connectionId`:

```json
{
  "subscriptions": [
    {
      "queryId": "accounts-list",
      "revision": 1,
      "request": { "queryName": "Banking.Accounts.DebitAccount.ObserveAccounts", "arguments": { "minimumBalance": "0" } }
    },
    {
      "queryId": "customers",
      "revision": 2,
      "request": { "queryName": "Banking.Customers.ObserveCustomers" }
    }
  ]
}
```

The subscriptions live where the stream lives. No later request has to reach the same instance, so a deployment with several instances behind a load balancer needs no affinity. To change the set, the client opens a new stream with the whole set and closes the old one once the new one sent `Connected`; closing a stream ends its subscriptions. The TypeScript client does this when `queryStreamCarriesSubscriptions` is set; by default it keeps one shared stream and sends subscribe requests, which needs [session affinity](../running-several-instances.md#live-queries-over-server-sent-events) with several instances.

The stream starts its subscriptions side by side, as a WebSocket does, and tags every frame with the `queryId` and `revision` it was asked for. A denied query gets an `Unauthorized` frame and the others carry on; the stream closes when every subscription on it was refused its credential. A single subscription as the body itself, as clients of 25.94.0 and 25.94.1 send, is taken too.

It is always on, because a JSON POST is preflighted by browsers across origins. A body that is not JSON is refused with 415; an empty list, a missing query name, an invalid revision or two subscriptions with one `queryId` with 400; more than 512 subscriptions with 413. All before the stream opens. The request carries its own headers (tenant, `Accept-Language`, authorization), and the arguments travel in the body, so they are neither size-limited nor written to access logs as part of a URL. A server from before this endpoint answers 404 or 405, and the TypeScript client then uses the shared stream below.

### Shared stream with control POSTs

1. Open `GET /.cratis/queries/sse` and keep it open.
2. Read the first `Connected` frame and retain its GUID connection ID.
3. POST a subscription body to `/.cratis/queries/sse/subscribe` using that ID.
4. Read updates on the **original GET**, correlated by `queryId` and revision.
5. POST unsubscribe when done; close the GET to end all its subscriptions.

```mermaid
sequenceDiagram
    participant Client
    participant Hub
    Client->>Hub: GET /.cratis/queries/sse
    Hub-->>Client: Connected (connectionId, capabilities)
    Client->>Hub: POST subscribe (connectionId, queryId A, request)
    Client->>Hub: POST subscribe (connectionId, queryId B, request)
    Hub-->>Client: SSE QueryResult for A
    Hub-->>Client: SSE QueryResult for B
    Client->>Hub: POST unsubscribe (connectionId, queryId A)
    Client->>Hub: Close GET (ends B too)
```

Illustrative subscribe body; replace the connection ID with the one just received:

```json
{
  "connectionId": "11111111-1111-1111-1111-111111111111",
  "queryId": "accounts-list",
  "revision": 1,
  "request": {
    "queryName": "Banking.Accounts.DebitAccount.ObserveAccounts",
    "arguments": { "minimumBalance": "0" },
    "transferMode": "full"
  }
}
```

The unsubscribe body is:

```json
{
  "connectionId": "11111111-1111-1111-1111-111111111111",
  "queryId": "accounts-list",
  "revision": 1
}
```

Send both POSTs as `application/json`. The validated control requests return 400 for missing required values/invalid revisions, 404 for unknown connections, and normally 200 after processing. Subscribe returns 401 when authorization denies the query; denial is also delivered as an `Unauthorized` frame. A 200 control response is not proof that a first data result arrived—observe the stream's results/errors.

`?query=...` on the SSE GET does **not** subscribe. On reconnect, wait for the new `Connected` ID and re-create desired subscriptions. Connection state is server-process-local; route the GET and its control POSTs to the same instance in a multi-instance deployment.

### Single-request SSE subscription

This is opt-in on the server: set `Cratis:Arc:Query:SingleRequestSubscribe` to `true` (default `false`). A GET with credentials is not preflighted by browsers, so while it is off `?subscribe=` is refused with 400 and `Connected` does not advertise the capability. When on, a request whose `Origin` is not the application's own origin or listed in `AllowedWebSocketOrigins`, or that is `Sec-Fetch-Site: cross-site` without an `Origin`, is refused with 403 before any query runs.

Open `GET /.cratis/queries/sse?subscribe=<base64url(JSON)>` to open the stream and subscribe to one query on the same server instance. Encode UTF-8 JSON using unpadded base64url. Use the subscribe POST body shape (`queryId`, optional `revision`, and `request` with `queryName`, `arguments`, `page`, `pageSize`, `sortBy`, `sortDirection`, and `transferMode`), but omit `connectionId`. The server assigns the ID and ignores any supplied ID.

SSE `Connected` frames advertise `supportsSingleRequestSubscribe: true`. A capable server sends `Connected` before subscription results or an `Unauthorized` frame. Both paths run the same subscription authorization and revision handling. The single-request GET uses the stream request's credentials and tenant; a denied query emits `Unauthorized` with no query data on the already-open stream, not a separate HTTP 401. Close the stream to unsubscribe. Reopen with the same `subscribe` parameter when reconnecting.

The encoded parameter is capped at 4 KiB (which also bounds decoded size). Oversize parameters receive 414; malformed parameters or invalid subscriptions receive 400 before the stream opens. Proxies and hosts may enforce smaller request-target limits. Base64url is not encryption: query arguments may appear in browser tooling and server or proxy access logs. Never pass tokens or credentials as query arguments.

Prefer this flow over HTTP/2 when deploying multiple replicas. HTTP/1.1 browsers typically allow only six connections per origin, and every single-request SSE subscription holds one open. This includes local HTTP Kestrel and proxies that do not offer HTTP/2 to the browser. Older servers may ignore the parameter; if `Connected` lacks the capability, subscribe by POST to that connection ID. Keep instance affinity for the legacy GET and control POSTs.

## Revisions and compatibility

When `Connected.supportsSubscriptionRevisions` is true, use positive monotonically increasing revisions for each `queryId`. A higher subscribe revision replaces older work; duplicate or stale subscribes are ignored. Unsubscribe uses the exact revision being canceled, and can arrive before a delayed subscribe to tombstone it. An older unsubscribe cannot tear down a newer subscription. Discard stale result/error/denial/unavailable frames on the client.

Legacy clients may omit revisions. Once a query ID has become revision-aware, revisionless operations cannot replace/cancel that state. Older servers may omit `Connected` on WebSocket or omit the capability field; clients requiring compatibility must support the legacy behavior rather than indefinitely waiting for an advertisement those servers never send.

Tombstones are bounded: the current implementation retains them for two minutes and at most 1,024 inactive entries per connection. This is an ordering window, not indefinite deduplication or durable resumption.

## Temporary guard unavailability

Opt in by adding `supportsUnavailable=true` to the opening WebSocket upgrade URL or SSE stream GET. A capable server echoes `supportsUnavailable: true` in `Connected` only for opted-in connections. An SSE subscribe POST cannot opt in. Older servers can ignore the query parameter.

The server sends `Unavailable` **only** when the opening request opted in and the affected subscribe carried a revision. The frame always carries that owning revision and no data. Otherwise the server sends the existing terminal `Unauthorized` frame. This includes revisionless subscriptions sent after the WebSocket client's grace period: a late `Connected` does not switch their revision mode or replay them. An actual denial always sends `Unauthorized`. For SSE, a negotiated `Unavailable` is delivered on the stream and does not change a successful subscribe POST from 200; an immediate `Unauthorized` still returns 401.

The supplied client retries only the affected subscription, with the same query ID and request but a new revision. It ignores notices for older revisions and schedules at most one retry per subscription. The delay is randomized between one second and an exponentially growing upper limit capped at 30 seconds. Only delivery of data resets the backoff. Unsubscribe, replacement, terminal denial or validation, and disposal cancel pending retries. The retry goes through normal query admission; sibling subscriptions keep streaming.

## Transfer modes

For subject-backed collections, omitted `transferMode` uses legacy snapshot-plus-delta behavior; `full` sends snapshots only; `delta` sends an initial snapshot then changes without full data. See [change streams](change-stream.md) for the first/subsequent emission matrix. Arbitrary subjects do not automatically implement paging just because subscription metadata requests it.

Paging metadata belongs to collection results. Single-result subjects, including strings and value types, report `PagingInfo.NotPaged` rather than copying `TotalItems` from an inner observation. Collection delta emissions keep their paging metadata even when they omit the full data snapshot. This only controls the result envelope; it does not normalize incoming paging arguments or change how an application reads its sources. For MongoDB queries that compose observations, see [auxiliary sources](../mongodb/observing-collections.md#compose-a-primary-observation-with-auxiliary-sources).

## Restricting WebSocket origins

By default the hub, and every other Arc observable query WebSocket route, accepts connections from any origin. To restrict them, set `Cratis:Arc:Query:AllowedWebSocketOrigins`:

```json
{
    "Cratis": {
        "Arc": {
            "Query": {
                "AllowedWebSocketOrigins": [ "https://portal.example.com" ]
            }
        }
    }
}
```

Once the setting is present (even as an empty list set in code), a connection is accepted when it has no `Origin` header, when its `Origin` is the origin the request was made to (same scheme, host and effective port), or when its `Origin` is listed. Anything else, including an empty, `null` or duplicated `Origin`, gets `403` before the connection is accepted and before any query runs. A `*` entry accepts every origin. Loopback origins get no special treatment, so a development proxy on another port must be listed.

The request's own origin is taken from the `Host` header and the connection scheme as ASP.NET Core sees them. Behind a reverse proxy that rewrites `Host` or terminates TLS, apply the forwarded headers with ASP.NET Core's `UseForwardedHeaders`, or list the public origin. Without either, browsers that connect from the application's public address get `403` once the setting is present.

Browsers cannot send an `Authorization` header on a WebSocket, so applications that authenticate browsers with cookies should configure this setting. Arc logs a startup warning in every application that has not set it. Set it to `*` to accept any origin without the warning.

## Authorization and exposure

The hub transport endpoints themselves allow anonymous access so one connection can carry both public and protected queries. Before running each query, the hub applies the host's default authorization: ASP.NET Core's `FallbackPolicy`, or the Arc Core host's requirement for an authenticated caller when authentication handlers are registered. A query marked with Arc's `[AllowAnonymous]`, or whose effective declaration consists entirely of opted-in guest policies, bypasses that host fallback just as its direct endpoint does. The query pipeline still evaluates its own authorization filters and guest policies. A fallback denial or failure sends `Unauthorized` without running the query; the SSE subscribe POST also returns 401. An SSE GET without `subscribe` and the unsubscribe POST do not execute queries.

The same [model-bound authorization](model-bound/authorization.md) rules apply to a subscription as to a one-shot request. WebSocket credentials come from the live upgrade request; SSE credentials come from the live subscribe POST in the legacy flow or the live stream GET in single-request mode. Consistently send the application's normal credentials on connection/control requests.

For a query that requires authorization or binds caller identity, a rejected credential ends admission even when another scheme authenticated the request. If the application accepts bearer tokens from several issuers, let [one policy scheme select the handler](../asp-net-core/authorization.md#accept-bearer-tokens-from-several-issuers). A per-query WebSocket endpoint returns HTTP 401 before upgrade. The shared WebSocket and single-request SSE GET send a terminal `Unauthorized` frame and close; a subscribe POST returns HTTP 401. This does not change admission for ordinary anonymous queries.

The SSE control handlers verify that the POST caller is the caller that opened the GET stream. The identity is captured once when the stream opens - while that request is still in flight, so the retained context is never read again - and each subscribe and unsubscribe is compared against it on the identity identifier claim and authentication state. A mismatch returns 404, exactly as an unknown connection ID does, so the endpoints never confirm that another caller's connection exists.

The display name is not part of that comparison, because it is mutable and a stream held open across a token refresh would otherwise stop accepting its own caller's control requests. The tenant is not part of it either: a control POST is authorized with the tenant resolved from that POST, not the one the connection was opened with.

A connection opened by an unauthenticated caller carries no identity to bind to, so ownership is not distinguishable between anonymous callers. Treat the SSE connection ID as sensitive connection-control data rather than as an authorization policy, and do not publish or unnecessarily log connection IDs. Query authorization still checks the subscribe POST's right to read the query, which is a separate question from ownership of the destination stream. The [health feed](query-health.md#configure-access) includes connection/subscriber metadata; it allows anonymous access in Development by default and requires authentication elsewhere, with configurable authentication and roles.

The initial verdict does not automatically revoke a long-lived stream. Use [emission guards](observable-query-emission-guards.md) to check current permission/session state during delivery. On WebSocket and SSE, the hub checks each data frame immediately before writing it, after any earlier frame on the connection has been written, including the first stream frame and non-streaming results (which have `IsFirstEmission=true` and `IsSnapshot=true`). A denied snapshot sends `Unauthorized`; a suppressed snapshot sends no result, error, or denial frame and ends without a continuing subscription. An SSE subscribe POST still returns 200 for suppression.

## Keep-alive

`ArcOptions.Query.KeepAliveInterval` defaults to 30 seconds. Idle WebSocket/SSE connections receive a `Ping`; ongoing data suppresses unnecessary keep-alives. Zero or negative disables keep-alive, advertised as `keepAliveIntervalMs: 0` on `Connected`. Clients should derive their idle threshold from that advertisement rather than hard-coding 30 seconds.

## Slow clients

`ArcOptions.Query.MaxQueuedEmissionsPerSubscription` (default 256, minimum 1) caps how many emissions may be pending for one subscription, counting the one being sent. When a client reads slower than the query produces, the hub stops queueing for it once the cap is reached: it detaches that subscription from the producer, sends an `Error` message for the query id, and completes the subscription. Other subscriptions on the connection are unaffected. Subscribe again to receive a fresh result. The single-query WebSocket and SSE endpoints apply the same cap by closing the connection.

See [frontend multiplexing](../../../frontend/react/queries/observable-query-multiplexing.md) for the supplied client rather than implementing the lifecycle from scratch.
