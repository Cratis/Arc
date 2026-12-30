---
title: Running several instances
description: Keep an Arc backend stateless between requests so it scales out behind any load balancer, and what to use when state must live in the process.
---

An Arc application is meant to run as several instances behind a load balancer from the start, with nothing to configure for it. That works as long as one rule holds:

**No request may depend on which instance answered an earlier one.**

State may live inside one connection, such as the subscriptions of a live-query stream. State may live in a store every instance reads, such as a database, Chronicle or a cache server. State may not live in the memory of one instance and be needed by a later request, because the load balancer is free to send that request anywhere.

## What Arc does for you

- **Commands and queries** are single requests. Any instance can answer them.
- **Live queries over WebSockets** keep their subscriptions on the socket, so they live where the connection lives.
- **Live queries over server-sent events** keep one stream per browser tab, and the stream carries its subscriptions: the client opens it with a POST that lists the tab's live queries. When the set changes, the client opens a new stream with the whole set and closes the old one. No subscribe request has to find the instance that holds a stream, so there is no affinity to configure. See [observable query multiplexing](../../frontend/react/queries/observable-query-multiplexing.md).
- **Data protection keys, identity and tenancy** come from the request or from configuration, not from the instance.

Arc's own specs run live queries against two instances behind a load balancer without affinity, so this keeps holding as Arc changes.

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

Some applications need state in memory, for speed or because it is genuinely per entity: a game room, a device twin, a rate limiter, a workflow that holds a lock for a while. Do not pin browsers to instances for this. Use a virtual actor framework such as [Microsoft Orleans](https://learn.microsoft.com/dotnet/orleans/overview), which places each entity on exactly one instance of the cluster, finds it from every other instance, and moves it when instances come and go. Your Arc endpoints stay stateless and call the grain; Orleans owns where the state lives.

Instance affinity (sticky sessions) is a last resort. It hides the problem until an instance is replaced in a release or a scale-down, then the browsers on it lose their state at once.

## Check it

Run two instances locally behind a proxy that sends requests round-robin, and use the application. Anything that only works on one instance shows up within minutes.
