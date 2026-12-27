---
title: "Cratis Arc: CQRS framework for ASP.NET Core"
description: Cratis Arc is a CQRS framework for ASP.NET Core that exposes commands and queries over HTTP and generates TypeScript clients, without requiring event sourcing.
---

<a id="cratis-arc"></a>

# Cratis Arc: CQRS framework for ASP.NET Core

Cratis Arc is an open-source (MIT) CQRS application framework for ASP.NET Core. CQRS separates requests to change something (commands) from requests to read it (queries). Arc exposes those contracts over HTTP, handles validation and authorization, and generates TypeScript clients for the frontend. It works with current-state storage or optional Cratis Chronicle event sourcing.

Build a feature as a vertical slice: keep its command, read model, query, frontend, and specs together. The backend defines the contracts; generated TypeScript proxies carry them into the frontend without a hand-written API client for those contracts. Observable queries let a screen subscribe to results as they change, with a configured observation source.

Choose the packages your feature needs. Arc includes identity and tenancy, React integration, MongoDB and Entity Framework Core adapters, OpenAPI, analyzers, and testing helpers. Chronicle event sourcing and Cratis Components are optional integrations. Free [AI skills](https://github.com/Cratis/AI) provide guidance for building with the stack.

[![NuGet](https://img.shields.io/nuget/v/Cratis.Arc?logo=nuget)](https://www.nuget.org/packages/Cratis.Arc)
[![NPM](https://img.shields.io/npm/v/@cratis/arc?label=@cratis/arc&logo=npm)](https://www.npmjs.com/package/@cratis/arc)
[![.NET Build](https://github.com/Cratis/Arc/actions/workflows/dotnet-build.yml/badge.svg)](https://github.com/Cratis/Arc/actions/workflows/dotnet-build.yml)
[![JavaScript Build](https://github.com/Cratis/Arc/actions/workflows/javascript-build.yml/badge.svg)](https://github.com/Cratis/Arc/actions/workflows/javascript-build.yml)

## Start here

- [Browse the Arc documentation](https://www.cratis.io/arc/)
- [Read why Arc exists](https://github.com/Cratis/Arc/blob/main/Documentation/why-arc.md)
- [Map familiar concepts when coming from MediatR and MVC](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/coming-from-mediatr-and-mvc.md)
- [Try runnable samples](https://github.com/Cratis/Samples) — including Idea Loom and Library
- [Choose a documented application path](#choose-a-path)
- [Understand Arc's independent boundary](#arc-does-not-require-event-sourcing)
- [Start an Arc host](#start-an-arc-host)
- [Inspect packages and repository layout](#packages-and-repository-layout)

## What Arc owns

| Boundary | Arc provides |
| --- | --- |
| Hosting | ASP.NET Core hosting plus an Arc.Core HTTP host for workers, consoles, and custom services |
| Commands | Model-bound and controller-based execution, validation, authorization, filters, scopes, typed results, and generated endpoints |
| Queries | Model-bound and controller-based reads, paging and sorting, observable updates, WebSocket or Server-Sent Events transport, and query diagnostics |
| Validation | Data annotations, FluentValidation, concept/command/query validators, generated client rules, and optional server preflight from React forms |
| Identity and tenancy | Pluggable authentication, identity details, role-based authorization, and header, query, claim, subdomain, fixed, or development tenant resolution |
| Generated contracts | TypeScript proxies, referenced types, validation metadata, identity details, incremental output cleanup, and package/type mapping |
| Frontend packages | TypeScript command/query runtimes, React hooks and forms, dialogs, observable-query composition, and optional React/MVVM integration |
| Persistence integration | MongoDB and Entity Framework Core current-state adapters plus optional Chronicle-backed event-sourced behavior |
| Evaluation and tooling | OpenAPI, runtime introspection, analyzers, source generators, command scenarios, proxy-generation checks, Vite helpers, and ESLint rules |

Use this table to find the capability you need, then check its package and documentation for your host, provider, browser, and versions. The rows do not establish compatibility for every combination.

## Choose a path

Arc documentation is organized around the job you need to complete:

- [Execute commands](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/commands/index.md) — model-bound or controller-based changes, pipelines, validation, authorization, filters, and response handling.
- [Separate command decisions from inline side effects](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/commands/operations/index.md) — preferred for already-decided work in model-bound commands, with optional best-effort compensation. Direct service calls remain supported; operations require neither Chronicle nor frontend recovery code.
- [Expose queries and observable results](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/queries/index.md) — request/response reads, paging, sorting, streaming updates, diagnostics, and generated clients.
- [Build the frontend](https://github.com/Cratis/Arc/blob/main/Documentation/frontend/index.mdx) — TypeScript runtimes, React hooks and forms, dialogs, identity, messaging, and optional MVVM packages.
- [Configure identity and access](https://github.com/Cratis/Arc/blob/main/Documentation/understanding-identity-and-access.mdx) — authentication, identity details, authorization, roles, and frontend visibility boundaries.
- [Resolve tenants](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/tenancy/index.md) — request resolvers, scoped tenant context, and provider-specific database or namespace mapping.
- [Use current-state persistence](https://github.com/Cratis/Arc/blob/main/Documentation/arc-without-event-sourcing.mdx) — application services, MongoDB, or Entity Framework Core without requiring an event log.
- [Add Chronicle event sourcing](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/chronicle/index.md) — events, projections, reducers, aggregates, reactors, concurrency, and Chronicle-specific testing.
- [Inspect and verify the application boundary](https://github.com/Cratis/Arc/blob/main/Documentation/backend/csharp/introspection/index.md) — introspection, OpenAPI, analyzers, generated metadata, and command scenarios.

For a first feature, start the host below, then follow the command and query guides. If you already have an application, choose the path for the part you want Arc to handle.

## Arc does not require event sourcing

Arc.Core does not depend on Chronicle. A command can call an application service or write current state to a database; a query can read that state without an event log.

Choose the optional Chronicle integration when you want to record events and derive state from them. Arc still handles commands, queries, validation, authorization, and generated frontend contracts.

[Chronicle](https://github.com/Cratis/Chronicle) is Cratis's storage-agnostic event-sourcing database and runtime — MIT licensed and free to use; see the [Chronicle documentation](https://www.cratis.io/chronicle/) for its own scope and setup.

## Relationship to Components

Components is a React component library aligned with Arc application patterns. See the [Components documentation](https://www.cratis.io/components/) for its packages and setup.

Applications may use Arc without Components and remain responsible for their own frontend, accessibility, browser, and design-system verification.

## Start an Arc host

Arc's .NET packages embed this product-family README. The example below uses the `Cratis.Arc` package, Arc's ASP.NET Core integration; when viewing this README from a specialized package page, use that package's manifest and reference documentation for its own installation scope.

Use the .NET SDK declared by Arc's current [`global.json`](https://github.com/Cratis/Arc/blob/main/global.json). Create an ASP.NET Core project and install the package:

```bash
dotnet new web -n MyApp
cd MyApp
dotnet add package Cratis.Arc
```

Replace `Program.cs` and run the host:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddCratisArc();

var app = builder.Build();
app.UseCratisArc();
await app.RunAsync();
```

Starting the host confirms the basic Arc setup. For workers, consoles, or services without ASP.NET Core, the lightweight host is `ArcApplication.CreateBuilder(args)` from the separate `Cratis.Arc.Core` package; do not combine it with `Cratis.Arc`, whose ASP.NET Core services it does not register. See [getting started with the lightweight host](https://www.cratis.io/arc/backend/csharp/core/getting-started/). Continue with the [Arc documentation](https://www.cratis.io/arc/), and use [GitHub Issues](https://github.com/Cratis/Arc/issues) when the observed behavior does not match the documentation.

## Packages and repository layout

| Surface | Role |
| --- | --- |
| `Cratis.Arc` / `Cratis.Arc.Core` | .NET hosting, command/query pipelines, validation, identity, tenancy, HTTP, introspection, and application conventions |
| `Cratis.Arc.ProxyGenerator.Build` | Build-time TypeScript proxy generation for recognized application artifacts |
| `Cratis.Arc.MongoDB` / `Cratis.Arc.EntityFrameworkCore*` | Optional current-state persistence and observation adapters |
| `Cratis.Arc.Chronicle` | Optional event-sourced command, projection, reducer, aggregate, reactor, tenancy, and compliance integration |
| `Cratis.Arc.OpenApi` / `Cratis.Arc.Swagger` | Optional OpenAPI document transformation for Arc concepts and endpoints |
| `Cratis.Arc.Testing` / `Cratis.Arc.Chronicle.Testing` | Command-scenario and optional Chronicle event/read-model testing helpers |
| `@cratis/arc` | TypeScript command, query, validation, identity, and messaging runtime used by generated proxies |
| `@cratis/arc.react` | React hooks, forms, dialogs, identity, messaging, and query composition for Arc contracts |
| `@cratis/arc.react.mvvm` | Optional React/MVVM and dependency-injection integration |
| `@cratis/arc.vite` / `@cratis/eslint-plugin-arc` | Vite metadata/query helpers and Arc-specific frontend lint rules |
| `@cratis/arc.locale.nb` | Norwegian Bokmål message catalog for Arc clients |
| [`Source/DotNET`](https://github.com/Cratis/Arc/tree/main/Source/DotNET) | .NET framework source |
| [`Source/JavaScript`](https://github.com/Cratis/Arc/tree/main/Source/JavaScript) | TypeScript and React package source |
| [`Documentation`](https://github.com/Cratis/Arc/tree/main/Documentation) | Product-owned documentation rendered on cratis.io |
| [`Samples`](https://github.com/Cratis/Arc/tree/main/Samples) | Sample and integration applications used by repository checks |

Package existence does not imply compatibility with every frontend, runtime, persistence provider, or product version. Check the package manifests and documentation for the versions you use.

## Documentation map

- [Arc documentation](https://www.cratis.io/arc/)
- [Product-owned documentation source](https://github.com/Cratis/Arc/tree/main/Documentation)
- [Arc releases](https://github.com/Cratis/Arc/releases)
- [Arc issues](https://github.com/Cratis/Arc/issues)

## Contributing

Arc is a framework-library repository. Changes to public APIs, analyzers, generated output, and package shapes can affect consumers and require the owning repository's compatibility and release review.

Repository development currently requires the SDK and toolchain versions declared by [`global.json`](https://github.com/Cratis/Arc/blob/main/global.json) and [`package.json`](https://github.com/Cratis/Arc/blob/main/package.json). Follow the [Cratis contribution guide](https://github.com/Cratis/.github/blob/main/contributing.md) and this repository's project context ([`AGENTS.md`](https://github.com/Cratis/Arc/blob/main/AGENTS.md) and the project rules it links) before changing public surfaces.

Before submitting documentation-only work, verify its links, anchors, and examples explicitly; current automated documentation checks are path-scoped. Source changes must pass the owning repository's applicable build, specification, TypeScript, and documentation gates.

- [.NET SDK 10.0.400+](https://dotnet.microsoft.com/en-us/). Arc's analyzers and source generators are built
  against Roslyn 5.9.0, which ships with .NET SDK 10.0.400 and newer. On an older SDK band the compiler
  refuses to load them (CS9057), silently disabling proxy generation and the ARC*/ARCCHR* analyzers.
  Consuming the `Cratis.Arc` packages carries the same floor. Raising this floor is a minor version bump.
- [Node 23+](https://nodejs.org/en)
- [Yarn](https://yarnpkg.com)

### Faster local Debug builds

These are opt-in and never change Release, CI or what a pull request must pass.

- `-p:CratisDebugSingleTargetFramework=net11.0` builds the libraries for that one framework in Debug instead of both. Restore and build with the same value. Projects that pin their own framework (the net10.0-only binding parity harness and build tools) keep it, so build graphs that contain them without the property.
- `node scripts/affected-build.mjs -- dotnet build <project>` limits the analyzers to the projects your changes reach and everything that references them; every other project is still compiled. Without a command it prints the `CratisAnalyzerProjects` assignment to `eval` in your shell, and adds nothing when it cannot place a change. The full analyzer run still happens in CI.
- `-p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false` skips analyzers entirely for a compile-only check.

### Faster local frontend builds

`yarn build:incremental` is opt-in. It builds only frontend workspaces with changed inputs or unverified outputs, plus their dependents. It keeps TypeScript build-info on ordinary edits, but removes a workspace's `dist` and build-info before rebuilding if an input was deleted or renamed, shared configuration changed, or the stamp cannot verify its outputs.

- `--dry-run` shows the plan without building or writing anything.
- `--full` wipes and rebuilds every buildable frontend workspace.
- `--compare-clean` runs an incremental build and a clean build, then reports any output differences other than build-info.

`yarn ci` remains the clean full build that CI runs.

### Publish the Bokmål catalog to npm

Normal Arc releases publish `@cratis/arc.locale.nb` at the same version as `@cratis/arc`. The pack regenerates its catalog manifest during npm `prepare` to match the release's major and minor version. Publishing uses the npm trusted publisher for `Cratis/Arc` and `publish.yml`; do not add a publishing token to CI. The `0.0.0-bootstrap` version is a placeholder, not a catalog release.

### Trim and NativeAOT diagnostics

Arc is not trim or NativeAOT compatible yet ([#2204](https://github.com/Cratis/Arc/issues/2204)). Pull requests that change `Source/DotNET` run a ratchet that builds `Cratis.Arc.Core`, `Cratis.Arc`, `Cratis.Arc.MongoDB`, `Cratis.Arc.EntityFrameworkCore` and `Cratis.Arc.Chronicle` in one build with the trim and AOT analyzers on and compares the diagnostics per code, file and target framework with [`Source/DotNET/aot-baseline.json`](https://github.com/Cratis/Arc/blob/main/Source/DotNET/aot-baseline.json). It fails when a diagnostic or a trim/AOT suppression is added, and also when one is removed without shrinking the baseline. Run it locally with Python 3 and the .NET SDKs:

```shell
python3 scripts/aot-ratchet.py           # compare with the baseline
python3 scripts/aot-ratchet.py --update  # rewrite the baseline after fixing diagnostics, then commit it
```

Fix a new diagnostic by replacing the unsafe path rather than suppressing it. The analyzer ships with the .NET SDK, so run `--update` with the SDK `global.json` selects, as CI does; the baseline records the SDK version it was made with. When a new SDK changes what the analyzer reports, regenerate the baseline with `--update` in its own pull request. The normal build is unaffected; the analyzers only run when the script passes `CratisAotAnalysis=true`. A project is covered by importing `Source/DotNET/AotAnalysis.props`, which the script discovers, and the run fails unless every covered project reported for each of its target frameworks. The MongoDB, EF Core and Chronicle integrations are held at their current counts until they are annotated with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`.

## Community and repository

| Path | Destination |
| --- | --- |
| Questions and discussion | [Cratis Discord](https://discord.gg/kt4AMpV8WV) |
| Bugs and feature requests | [GitHub Issues](https://github.com/Cratis/Arc/issues) |
| Releases | [GitHub Releases](https://github.com/Cratis/Arc/releases) |
| Documentation | [www.cratis.io/arc](https://www.cratis.io/arc/) |
| Blog | [blog.cratis.io](https://blog.cratis.io) |
| Security reports | [Private security reporting](mailto:oss@cratis.io?subject=Security%3A) |
| License | [`LICENSE`](https://github.com/Cratis/Arc/blob/main/LICENSE) |

## The Cratis ecosystem

Arc is part of [Cratis](https://www.cratis.io) — a platform for building event-sourced and CQRS applications.

- **[Chronicle](https://github.com/Cratis/Chronicle)** — event-sourcing database and runtime. Orleans-based kernel, pluggable storage (MongoDB default; PostgreSQL, SQL Server, SQLite, in-memory), language-agnostic gRPC contracts. [Docs](https://www.cratis.io/chronicle/)
- **Chronicle clients** — first-class [.NET SDK](https://github.com/Cratis/Chronicle), plus [TypeScript](https://github.com/Cratis/Chronicle.TypeScript), [Kotlin/Java](https://github.com/Cratis/Chronicle.Kotlin), and [Elixir](https://github.com/Cratis/Chronicle.Elixir); [Python](https://github.com/Cratis/Chronicle.Python) coming soon. AI agents connect through the [Chronicle MCP server](https://github.com/Cratis/Chronicle.Mcp).
- **Arc** (this repository) — opinionated CQRS framework for ASP.NET Core with commands, queries, validation, authorization, and TypeScript proxy generation. Works without event sourcing. [Docs](https://www.cratis.io/arc/)
- **[Components](https://github.com/Cratis/Components)** — React components aligned with Arc patterns. [Docs](https://www.cratis.io/components/)
- **[CLI](https://github.com/Cratis/cli) + Workbench** — inspect and diagnose Chronicle from the terminal or the browser. [Docs](https://www.cratis.io/cli/)
- **Model-first layer** — Studio, [Screenplay](https://github.com/Cratis/Screenplay), [Stage](https://github.com/Cratis/Stage), [Scene](https://github.com/Cratis/Scene), [Prologue](https://github.com/Cratis/Prologue)
- **Supporting** — [Fundamentals](https://github.com/Cratis/Fundamentals), [Specifications](https://github.com/Cratis/Specifications), [Synopsis](https://github.com/Cratis/Synopsis), [Lens](https://github.com/Cratis/Lens), [Narrator](https://github.com/Cratis/Narrator), and free [AI tooling](https://github.com/Cratis/AI); Ensemble coming soon
- **[Samples](https://github.com/Cratis/Samples)** — runnable event sourcing and CQRS samples for the whole stack

Arc is MIT licensed and free to use. Other Cratis products have their own licensing and access terms.

Release notes and announcements: the [Cratis blog](https://blog.cratis.io).
