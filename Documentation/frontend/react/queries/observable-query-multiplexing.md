---
title: "Observable query multiplexing: share live connections"
description: "Share SSE or WebSocket connections across Cratis Arc observable queries, choose direct mode when needed, and understand pool limits and ownership."
---

Observable query multiplexing lets several live queries share persistent connections to a hub, which routes each result to its subscription. Use hub mode for a screen with multiple live queries; choose direct mode when debugging a query's own endpoint or connecting to a host without hub endpoints.

Connection sharing is separate from [query instance caching](./query-instance-caching.md). The cache lets matching consumers share one subscription; multiplexing lets different subscriptions travel over the same connection.


With [localization configured](../localization.md), fetch transports send `Accept-Language` and native stream URLs use the reserved `_cratisUiCulture` transport selector. The server honors it only when localization is configured and the tag is a supported culture. A locale change re-establishes the affected subscriptions.

## How it works

Choose SSE (Server-Sent Events) or WebSocket with `queryTransportMethod`, then choose hub or direct routing with `queryDirectMode`. Polling uses ordinary HTTP requests and always bypasses the hub:

| `queryTransportMethod` | `queryDirectMode` | Connection and subscription path |
| --- | --- | --- |
| `ServerSentEvents` | `false` | One stream per tab from `/.cratis/queries/sse`, opened by a POST that carries the tab's subscriptions |
| `WebSocket` | `false` | Shared WebSocket hub at `/.cratis/queries/ws`; subscribe/unsubscribe through socket messages |
| `ServerSentEvents` | `true` | EventSource to each query's own URL |
| `WebSocket` | `true` | WebSocket to each query's own URL |
| `Polling` | either | Repeated GET to each query's own URL; no hub |

Paths above are relative to the configured origin/API base path. `<Arc>` defaults to SSE hub mode with one connection slot. The core `Globals` transport default, before React bindings initialize it, is WebSocket.

### SSE hub connection

A browser tab keeps one stream for its live queries, and the stream carries them. The client opens it with a POST whose body lists every live query of the tab, and the server keeps those subscriptions with the stream:

```mermaid
sequenceDiagram
    participant Browser
    participant Hub
    Browser->>Hub: POST /.cratis/queries/sse { subscriptions: [orders, customers] }
    Hub-->>Browser: connected
    Hub-->>Browser: results tagged with subscription ID
    Note over Browser: a screen adds products
    Browser->>Hub: POST /.cratis/queries/sse { subscriptions: [orders, customers, products] }
    Hub-->>Browser: connected
    Note over Browser: the first stream is closed
```

No request depends on which server answered an earlier one, so live queries work behind any load balancer, with any number of replicas, without instance affinity and without anything to configure. When the queries of the tab change, the client gathers the changes for a moment (50 ms), opens a new stream with the whole set, and closes the old stream once the new one is connected. The old stream keeps delivering until then, so no update is lost. A screen that opens several queries at once opens one stream.

Queries whose headers differ, for example a query for another tenant, get a stream of their own. The stream carries the request's own headers (`httpHeadersCallback`, tenant, `Accept-Language`), and its arguments do not appear in URLs or access logs.

A server from before 25.95 answers the POST with 404 or 405. The client then uses the shared stream with subscribe POSTs, described next, and remembers that for the server. An application that sets `eventSourceFactory` uses that path as well, because an event source can only send a GET.

If you are inspecting requests or implementing a host, continue with the [hub protocol reference](../../../backend/csharp/queries/observable-query-demultiplexer.md) for payloads and server authorization.

### Shared SSE stream with subscribe POSTs

The browser opens the SSE stream with a GET. The hub returns a connection ID, which the client uses in separate subscription control POSTs. Adding `?query=Name` to the streaming GET does not subscribe a query. The control POSTs must reach the server that holds the stream, so with several replicas this path needs instance affinity:

```mermaid
sequenceDiagram
    participant Browser
    participant Hub
    Browser->>Hub: GET /.cratis/queries/sse
    Hub-->>Browser: connected message with connection ID
    Browser->>Hub: POST /.cratis/queries/sse/subscribe
    Note over Browser,Hub: Connection ID, subscription ID, query name and arguments
    Hub-->>Browser: SSE result messages tagged with subscription ID
    Browser->>Hub: POST /.cratis/queries/sse/unsubscribe
```

### Single-request SSE subscriptions

This mode applies only with an `eventSourceFactory`, which can only open streams with a GET; without one, the tab's stream already carries its subscriptions. Set `Globals.querySingleRequestSubscribe = true` before rendering to opt in for hub SSE. It is off by default and does not apply to direct mode, WebSocket, or polling. With it enabled, each subscription gets its own EventSource instead of sharing the `queryConnectionCount` pool. The opening GET carries the subscription; close its stream to unsubscribe. Reconnects resend the subscription. If an older server does not advertise support, Arc subscribes by POST on that same stream. Arc also uses the legacy POST path if the encoded parameter would exceed 4 KiB. Fallback control POSTs still require instance affinity in a multi-replica deployment.

Use this mode for multi-replica deployments over HTTP/2 that need an event source factory. HTTP/1.1 browsers typically allow only six connections per origin; local HTTP Kestrel or a proxy without browser-facing HTTP/2 may exhaust those slots and block other requests. Keep the shared SSE pool or use WebSockets in that case.

Arguments travel in the URL and may appear in access logs. Never pass tokens or credentials as query arguments. The opening request uses the SSE stream's credentials (such as same-origin cookies or credentials supplied by `eventSourceFactory`), not `httpHeadersCallback` headers. If a per-query or client headers callback provides headers and no factory is configured, Arc uses the legacy POST path for that subscription. If you supply a factory, configure any required stream headers there; it does not receive the callback headers.

### WebSocket hub connection

The client sends typed subscription messages over the shared WebSocket and routes incoming results by subscription ID. It does not issue SSE control POSTs. Both transport handshakes are subject to browser credential restrictions; see [HTTP headers](../arc.md#http-headers-callback).

## Configuring transport and mode

This configuration fragment selects direct SSE; direct mode does not implicitly mean WebSocket:

```tsx
import { Arc } from '@cratis/arc.react';
import { QueryTransportMethod } from '@cratis/arc/queries';

export const App = () => (
    <Arc queryTransportMethod={QueryTransportMethod.ServerSentEvents} queryDirectMode={true}>
        <main>Your query components</main>
    </Arc>
);
```

For shared-hub use, leave `queryDirectMode` false. `queryConnectionCount` sets the number of connection slots in the pool, not the number of queries you may subscribe to. Direct mode and polling do not use this pool.

### SSE connection limit (HTTP/1.1)

Arc caps SSE hub pools at four connections and warns if you request more. Browsers using HTTP/1.1 limit concurrent connections per origin; leaving slots free allows subscription control POSTs and ordinary fetches to proceed. Arc applies its four-slot cap even when the server uses HTTP/2.

Direct SSE connections are outside this pool cap, so opening many of them can still exhaust the browser's connection slots. WebSocket hub pools do not use the SSE cap. Start with the default pool size and inspect your workload before increasing it.

## Provider ownership

Nested `<Arc>` providers share the module-global multiplexer. When connection count, transport, origin, API base path or microservice changes its configuration key, the previous multiplexer is disposed and replaced. Provider nesting therefore does not create independent authenticated hub connections. Review [provider limitations](../arc.md#multiple-microservices-in-one-frontend) before combining services in one frontend.

## Controlling change-stream transfer mode

Transport chooses how results travel; `observableQueryTransferMode` chooses what shared-hub subscriptions ask the server to send. Full mode requests complete snapshots. Delta mode, the default, requests an initial snapshot followed by collection changes rather than the whole collection on every update.

Set this before establishing subscriptions. It is a global setting, not a per-provider isolation mechanism, and also controls fallback handling in `useChangeStream`. Server-provided changesets take precedence over that fallback. Continue with [change streams](./change-stream.md) to consume item-level changes, and check the [observable Suspense delta limitation](./suspense-queries.md#observable-collections-and-delta-only-updates) before using delta-only collection updates with Suspense.

## See also

- [Query configuration](./configuration.md)
- [Query instance caching](./query-instance-caching.md)
- [Backend observable hub](../../../backend/csharp/queries/observable-query-demultiplexer.md)
- [Vite configuration](../vite-configuration.md)
