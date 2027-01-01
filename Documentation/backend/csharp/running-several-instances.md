---
title: Running several instances
description: Keep an Arc backend stateless between requests so it scales out behind any load balancer, and what to use when state must live in the process.
---

An Arc application is meant to run as several instances behind a load balancer from the start. That works as long as one rule holds:

**No request may depend on which instance answered an earlier one.**

State may live inside one connection, such as the subscriptions of a live-query WebSocket. State may live in a store every instance reads, such as a database, Chronicle or a cache server. State may not live in the memory of one instance and be needed by a later request, because the load balancer is free to send that request anywhere.

## What Arc does for you

- **Commands and queries** are single requests. Any instance can answer them.
- **Live queries over WebSockets** keep their subscriptions on the socket, so they live where the connection lives.
- **Live queries over server-sent events** keep one stream per browser tab. A stream only sends from the server to the browser, so adding or removing a live query is a separate request that names the stream, and that request has to reach the instance that holds it. This is the one place where Arc needs something from your load balancer; see [Live queries over server-sent events](#live-queries-over-server-sent-events).
- **Data protection keys, identity and tenancy** come from the request or from configuration, not from the instance.

## Live queries over server-sent events

With one instance there is nothing to do. With several, configure the load balancer that chooses between your instances to keep a browser on one of them, usually called session affinity or sticky sessions:

- Use the cookie affinity most load balancers and ingress controllers have. The load balancer sets a cookie on the first response and routes every later request of that browser to the same instance. The browser sends the cookie by itself on the stream and on the subscribe requests, so neither Arc nor your application is involved.
- Set it on the hop that picks an application instance. If a reverse proxy or an authentication proxy sits between the ingress and the application, that proxy is the one that needs affinity.
- When an instance goes away, the load balancer picks another one. The stream ends, the client opens a new one and subscribes its live queries again, the same as after any lost connection.

Without affinity a subscribe request can reach an instance that does not hold the stream, which answers 404. The client warns in the browser console, retries, and reconnects after three attempts, so the application keeps working but live queries start slowly and unreliably. Treat the warning as a deployment fault.

If you cannot configure affinity, choose one of these instead:

- **WebSockets** (`queryTransportMethod`). A socket is two-way and stays on one instance, so subscriptions travel on it.
- **A stream that carries its subscriptions** (`queryStreamCarriesSubscriptions`). The client opens the stream with a POST that lists every live query of the tab, and opens a new stream with the whole set whenever the set changes. No request depends on another, so it works behind any load balancer. The cost is that every change subscribes every query of the tab again, which is noticeable on a screen that starts its queries in several steps.

Arc's own specs run both against two instances: the stream that carries its subscriptions without affinity, and the shared stream with a subscribe request that reaches the other instance.

## Keep your own code stateless

Most of what breaks a second instance is state that feels harmless on one:

| On one instance | With several | Instead |
| --- | --- | --- |
| A static dictionary or singleton that caches what a request wrote | Another instance never sees it | Read from the store, or use a distributed cache with expiry |
| An in-memory queue or background list of work | Work is done twice, or lost when the instance stops | Chronicle reactors, or a queue every instance consumes |
| A lock or semaphore that keeps two writers apart | Each instance has its own lock | [Read protection](./chronicle/consistency/index.md) or a constraint in the store |
| A timer that runs a job | Every instance runs it | One scheduled job, or a reactor on a scheduled event |
| Session state in memory | Lost on the next request to another instance | Claims in the identity, or the store |
| Files written to local disk | Missing on other instances and after a restart | Object storage or the database |

## When state has to live in the process

Some applications need state in memory, for speed or because it is genuinely per entity: a game room, a device twin, a rate limiter, a workflow that holds a lock for a while. Use a virtual actor framework such as [Microsoft Orleans](https://learn.microsoft.com/dotnet/orleans/overview), which places each entity on exactly one instance of the cluster, finds it from every other instance, and moves it when instances come and go. Your Arc endpoints stay stateless and call the grain; Orleans owns where the state lives.

Do not use instance affinity to keep your own state in memory. It hides the problem until an instance is replaced in a release or a scale-down, then the browsers on it lose their state at once. Affinity for the live-query stream is different: the only state is the stream itself, and the client opens it again when it is lost.

## Check it

Run two instances locally behind a proxy that sends requests round-robin, and use the application. Anything that only works on one instance shows up within minutes.
