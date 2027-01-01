---
title: Configuring Arc
description: Configure Arc through ArcOptions from appsettings, environment variables, or code, for ASP.NET Core, Arc.Core, and Cratis hosts.
---

Arc reads all of its settings from a single `ArcOptions` object. Wherever Arc runs — an ASP.NET Core web app, an Arc.Core console or worker, or the full Cratis stack — you configure it the same way: bind `ArcOptions` from configuration, then optionally override it in code. This page covers the hosting models, the three configuration mechanisms, and commonly used `ArcOptions` settings.

For a complete starting point, choose [minimal Arc without an event store](minimal-arc.md) or [minimal Arc with Chronicle](minimal-arc-chronicle.md). The [configuration keys reference](keys.md) lists defaults and configuration paths.

## The three hosting models

| Host | Bootstrap | Activate | Use it for |
| --- | --- | --- | --- |
| **ASP.NET Core** | `WebApplication.CreateBuilder(args)` → `builder.AddCratisArc(...)` | `app.UseCratisArc()` → `app.Run()` | A web API or full-stack app. The listen URL comes from Kestrel / `launchSettings.json`. |
| **Arc.Core** | `ArcApplication.CreateBuilder(args)` → `builder.AddCratisArc(...)` | `app.UseCratisArc()` → `await app.RunAsync()` | A console app or worker with no ASP.NET Core. The listen URL comes from `ArcOptions.Hosting.ApplicationUrl`. |
| **Cratis stack** | `WebApplication.CreateBuilder(args)` → `builder.AddCratis(...)` | `app.UseCratis()` → `app.Run()` | Arc + Chronicle in one host — see the [Cratis package](../chronicle/cratis-package.md). |

`AddCratisArc` takes its arguments in this order: `configureOptions` (an `Action<ArcOptions>`), `configureBuilder` (an `Action<IArcBuilder>` for optional integrations), and `configSectionPath`. Use the named `configureBuilder:` argument when you only want to add a builder feature.

For example, this startup fragment adds the standalone MongoDB provider to an existing ASP.NET Core `WebApplicationBuilder`. First install `Cratis.Arc.MongoDB` and configure its connection and database as described in [MongoDB getting started](../mongodb/getting-started.md). It does not require Chronicle.

```csharp
using Cratis.Arc;

builder.AddCratisArc(configureBuilder: arc => arc.WithMongoDB());
```

For optional event sourcing, follow the host- and package-specific [Arc–Chronicle registration example](../chronicle/cratis-package.md) instead of substituting an unqualified `WithChronicle()` call.

For advanced wiring, `IServiceCollection.AddCratisArcCore()` registers Core services only; it is not equivalent to host bootstrap, configuration binding, request-context wiring, identity setup, endpoint mapping, or listener activation. `IHostBuilder.AddCratisArcCore(configureOptions: ...)` is a different overload. Prefer the host-specific builders above.

## Three ways to configure

Configuration-bindable settings can be supplied three ways, layered in this order — later wins:

1. **`appsettings.json`** under the `Cratis:Arc` section.
2. **Environment variables** with the `Cratis__Arc__` prefix (.NET maps the `__` separator onto nested keys), for example `Cratis__Arc__GeneratedApis__RoutePrefix`.
3. **Code**, via the `configureOptions` callback — it runs after binding, so it overrides the file and the environment.

Bind `ArcOptions` only through the host's `AddCratisArc` / `AddCratis` registration (or `IHostBuilder.AddCratisArcCore`), not through an additional `services.Configure<ArcOptions>(section)` or `section.Bind(options)`. Arc's binding preserves an unset `Introspection.RequireAuthentication`; the stock .NET binder can write its getter's `false` value back even when the key is absent, making discovery anonymous in every environment (or failing validation when `Roles` is set). Assigning `RequireAuthentication` from its own getter, including a property-by-property copy, likewise counts as an explicit opt-out. Leave the property untouched to retain the environment default, or assign an intentional override in `configureOptions`.

Arc binds `ArcOptions` from configuration with its own binder, which needs no reflection and is safe under trimming and Native AOT. It produces the same values, assignments and failures as the stock .NET binder for every setting Arc defines, so existing `appsettings.json` and environment variables keep working unchanged. A consumer that adds `services.Configure<ArcOptions>(configuration)` registers the stock reflection binder as well: it still works in an untrimmed host, but under trimming or Native AOT it can miss members that were trimmed away, so rely on `AddCratisArc` / `AddCratis` for configuration binding and keep code-level changes in `configureOptions`. One case still uses the stock reflection binder: an option object you replace with a subclass that adds properties of its own (for example `options.OnBehalfOf = new MyOnBehalfOfOptions()`). Arc hands the whole subclassed instance to the stock binder, which reads both inherited Arc settings and the subclass's own properties through reflection. That needs all bound members to be preserved when you trim, and it is not supported under Native AOT, where none of that instance's settings, including inherited Arc settings, are guaranteed to bind. Arc logs one warning per type when dynamic code is unavailable. Arc's own option types never take this path.

```csharp
builder.AddCratisArc(options =>
{
    options.GeneratedApis.RoutePrefix = "v1/api";   // overrides appsettings / env
    options.Introspection.RequireAuthentication = true;
    options.Introspection.Roles = "Administrator,Operator";
});
```

## The ArcOptions tree

| Option | Type | Default | What it controls |
| --- | --- | --- | --- |
| `Artifacts` | `ArtifactsOptions` | empty | Code-only host opt-ins: `options.Artifacts.Include(typeof(SomeType).Assembly)` serves model-bound artifacts from an assembly marked `[ArtifactsRequireOptIn]`. Not bindable from configuration. |
| `RequireAuthenticationByDefault` | `bool?` | `null` | Require an authenticated caller for commands and queries without an authorization declaration. Unset keeps them open and logs warnings; `false` keeps them open without warnings. See [Require a signed-in caller by default](../core/authorization.md#require-a-signed-in-caller-by-default). |
| `ExposeExceptionDetails` | `bool` | `RuntimeEnvironment.IsDevelopment` | Expose exception messages and stack traces in serialized command/query results (model-bound and controller-based) and observable query errors only in Development by default. Full detail remains in server logs when responses are redacted. Keep disabled in public production environments. |
| `Command.MaximumCallerAllowedSeverity` | `ValidationResultSeverity` | `Warning` | Default maximum for the model-bound HTTP caller severity header; names and numbers are accepted. A command opt-in replaces this maximum. |
| `Command.IgnoreCallerAllowedSeverity` | `bool` | `false` | Ignore the caller severity header, even on commands with an opt-in. |
| `Command.RefuseUnidentifiedKeyProviderCallers` | `bool?` | `null` | Refuse System and unauthenticated callers before a custom read-model key provider runs. Unset invokes the provider and logs a warning; `false` invokes it without the warning. See [key a read by the caller](../chronicle/read-models/injecting-into-commands.md#key-a-read-by-the-caller). |
| `CorrelationId.HttpHeader` | `string` | `X-Correlation-ID` | The header carrying the correlation ID. |
| `Tenancy.ResolverType` | `TenantResolverType` | `Header` | How the tenant is resolved: `Header`, `Query`, `Claim`, `Subdomain`, `Development`, or `Fixed`. |
| `Tenancy.HttpHeader` | `string` | `x-cratis-tenant-id` | The header used when `ResolverType` is `Header`, and the fallback header when it is `Subdomain`. |
| `Tenancy.BaseDomain` | `string` | empty | Required for `Subdomain`: the application-owned base domain. Exactly one preceding DNS label selects a tenant; other hosts fall back to `HttpHeader`. Validation checks syntax, not domain ownership or tenant membership. |
| `Tenancy.QueryParameter` | `string` | `tenantId` | The query parameter used when `ResolverType` is `Query`. |
| `Tenancy.ClaimType` | `string` | `tenant_id` | The claim used when `ResolverType` is `Claim`. |
| `Tenancy.FixedTenantId` | `string` | `development` | The tenant every request resolves to when `ResolverType` is `Fixed` or `Development`. |
| `Tenancy.DevelopmentTenantId` | `string` | `development` | The same value under its original name — reading or writing either key sets both. Supply only one; if both are present the binder's property order decides. |
| `Tenancy.RequireTenantMembership` | `bool` | `false` | Require a registered membership hook or a declared validating ingress before using a request-selected tenant. See [tenant membership](../tenancy/membership.md). |
| `Tenancy.StrictValidatorMembership` | `bool` | `false` | Reject the operation as unauthorized when any validator throws a tenant membership denial, instead of returning a validation error that a raised allowed severity can drop. Reads through `GetTenant()` are always strict. Recommended for new applications. See [membership denials in validators](../tenancy/membership.md#membership-denials-in-validators). |
| `Calendar.TimeZone` | `string` | `UTC` | The IANA id of the application time zone, such as `Europe/Oslo`. Unknown, Windows-only and non-zero fixed-offset ids stop the host at startup; Arc never falls back to UTC. See [Application calendar](../application-calendar.md). |
| `Localization` | `LocalizationOptions?` | `null` | Opt into [request UI-culture negotiation](../asp-net-core/localization.md) while keeping the formatting culture fixed. |
| `Introspection.Enabled` | `bool` | `true` | Map both command and query catalog routes. Set to `false` to remove both routes without changing identity discovery. |
| `Introspection.IdentityDiscovery` | `bool` | `true` | Map users, tenants and the identity-details schema. Set to `false` to remove these routes without changing catalogs or `/.cratis/me`. Set both switches to `false` to remove all discovery. |
| `Introspection.RequireAuthentication` | `bool` | unset (getter returns `false`) | Access to the discovery routes (catalogs, `/.cratis/users`, `/.cratis/tenants`, `/.cratis/identity-details/schema`). Not set: anonymous in Development, authenticated elsewhere. `true`: authenticated everywhere; requires a default ASP.NET Core authentication scheme plus `AddAuthorization()`, or an Arc.Core authentication handler. `false`: anonymous everywhere. |
| `DevelopmentContext.Headers` | `IList<DevelopmentHeader>` | empty | Headers a development tool such as Lens sends with the selected user and tenant, served at `/.cratis/context` with the tenant header of `Tenancy`. A value may use variables such as `{user.id}`. |
| `DevelopmentContext.ReplaceIdentityHeaders` | `bool` | `false` | The headers carry the identity, so the tool leaves out the Microsoft `x-ms-client-principal*` headers. |
| `Introspection.Roles` | `string?` | `null` | Comma-separated roles; any one grants access to the discovery routes. Implies authentication; cannot be combined with `RequireAuthentication: false`. No named policy option is provided. |
| `Introspection.TrustForwardedIdentityHeaders` | `bool` | `false` | Obsolete. Setting it to `true` turns on `TrustForwardedIdentityHeaders` for the whole host. Use `TrustForwardedIdentityHeaders` instead. |
| `TrustForwardedIdentityHeaders` | `bool` | `false` | Trust the unsigned `x-ms-client-principal*` identity headers on every request. Until it is `true`, Arc's header handlers ignore them and requests stay anonymous. Use only behind an ingress that authenticates callers and strips client identity headers, such as EasyAuth or AuthProxy. See [Microsoft Identity](../asp-net-core/microsoft-identity.md#trusting-the-forwarded-headers). |
| `GeneratedApis.RoutePrefix` | `string` | `api` | Base prefix for generated command and query routes. |
| `GeneratedApis.SegmentsToSkipForRoute` | `int` | `0` | Namespace segments to drop when building a route. |
| `GeneratedApis.IncludeCommandNameInRoute` | `bool` | `true` | Append the command name as the last route segment. |
| `GeneratedApis.IncludeQueryNameInRoute` | `bool` | `true` | Append the query name as the last route segment. |
| `GeneratedApis.EnableQueryHttpMethod` | `bool` | `true` | Expose generated queries over HTTP `QUERY` with JSON arguments in addition to `GET`. Disable when infrastructure rejects that method. |
| `Query.MaxQueuedEmissionsPerSubscription` | `int` | `256` | Most emissions that may be pending for one observable query subscription, counting the one being sent. A client that falls further behind has its subscription ended (the hub sends an error first) or its connection closed, and receives a fresh result when it reconnects. Must be at least 1. |
| `Query.AllowedWebSocketOrigins` | `IList<string>?` | not set | Origins allowed to open observable query WebSocket connections from a browser. Not set accepts any origin; once set, even to an empty list in code, only the app's own origin, no-`Origin` clients and the listed origins are accepted (`*` accepts any). |
| `Query.KeepAliveInterval` | `TimeSpan` | `00:00:30` | Idle keep-alive cadence for observable query hub connections; zero or negative disables keep-alive. |
| `IdentityDetailsProvider` | `Type?` | `null` (auto-discovered) | The identity details provider type. |
| `Hosting.ApplicationUrl` | `string` | `http://+:5001/` | The listen URL — **Arc.Core only** (ignored under ASP.NET Core). |
| `JsonSerializerOptions` | `JsonSerializerOptions` | Arc defaults | Generated Arc endpoints use these options; manual serialization must opt in. MVC receives only the naming policy and converters, not null/number handling or other settings. Configure in code only; see the [MVC serialization boundary](../asp-net-core/configuration.md#json-serialization). Add source-generated metadata with `AddJsonTypeInfoResolver`; see [Adding Source-Generated Metadata](../asp-net-core/configuration.md#adding-source-generated-metadata). The `AllowDuplicateProperties` key binds on .NET 10 only, because earlier `System.Text.Json` versions have no such property. |

For example, the equivalent `appsettings.json` keys are:

```json
{
  "Cratis": {
    "Arc": {
      "Introspection": {
        "Enabled": true,
        "RequireAuthentication": true,
        "Roles": "Administrator,Operator"
      }
    }
  }
}
```

`RequireAuthentication` and `Roles` govern mapped discovery endpoints: the command and query catalogs, users, tenants, and the identity-details schema. `Enabled` controls the catalogs; `IdentityDiscovery` controls users, tenants and the schema. Set both to `false` to skip discovery mapping, authentication enforcement checks and exposure warnings. Valid access settings then have no effect, but role configuration is still validated. Outside Development, hosts without authentication leave enabled discovery endpoints unmapped by default and warn once per host; explicitly requiring authentication on such a host fails startup. See [introspection production access](../introspection/index.md#production-access) for the security boundary and startup validation.

Route generation (`GeneratedApis`) and JSON serialization have worked examples on the [ASP.NET Core configuration](../asp-net-core/configuration.md) page; `Query.KeepAliveInterval` is covered with the [observable query demultiplexer](../queries/observable-query-demultiplexer.md).

## Including a private library's artifacts

A referenced library can mark its assembly with `[assembly: ArtifactsRequireOptIn]`
to keep its model-bound commands and read-model queries out of your host. When your
host is responsible for serving those artifacts, include the assembly in code.
Here, `SomeType` is a type from that library:

```csharp
builder.AddCratisArc(options => options.Artifacts.Include(typeof(SomeType).Assembly));

// For a service-collection-only host:
services.AddCratisArcCore();
services.Configure<ArcOptions>(options => options.Artifacts.Include(typeof(SomeType).Assembly));
```

The host snapshots these opt-ins when it first resolves the providers. Register
all options callbacks before resolving services; changing options later does not
remap endpoints. `Artifacts` is code-only, not an appsettings or environment-variable
setting. Unmarked assemblies continue to be served without an opt-in. See the
[attribute reference](../attributes.md#discovery-and-api-descriptions) for the scope
and the distinction from `[ExcludeFromDiscovery]`.

## Adding features with the builder

The `configureBuilder` callback exposes `IArcBuilder`, which is where Arc's pluggable backends attach:

- [Arc–Chronicle registration](../chronicle/cratis-package.md) — optional event sourcing; choose the documented host-specific overload and packages.
- `arc.WithMongoDB()` — MongoDB read models. See [MongoDB](../mongodb/index.md).
- `arc.WithEntityFrameworkCore()` — relational read models. See [Entity Framework](../entity-framework/index.md).
- `arc.WithoutControllers()` — leave MVC out. See [ASP.NET Core configuration](../asp-net-core/configuration.md#turning-controllers-off).

## Identity and authentication

The header/query/subdomain resolvers select a tenant; they do not authorize membership. See [tenant resolution](../tenancy/resolvers.md) before accepting caller-selected tenant IDs.

Arc resolves an identity details provider automatically by type discovery. Set `ArcOptions.IdentityDetailsProvider` to pin a specific type, or register one explicitly:

```csharp
builder.Services.AddIdentityProvider<MyIdentityDetailsProvider>();
```

In a trimmed or NativeAOT application, register the provider this way, because it keeps the provider's constructors. `AddIdentityProvider(ITypes)` discovers the provider at runtime and is marked `RequiresUnreferencedCode`.

For authenticating requests, see [Authentication](../core/authentication.md). When you use the [Cratis package](../chronicle/cratis-package.md), Microsoft Identity Platform authentication is wired for you.

## Service provider validation

A singleton that takes a scoped dependency in its constructor holds that one instance forever — the classic captive dependency. In a multi-tenant application it is the difference between "the right tenant's data" and "whichever tenant happened to be first", and nothing about it fails loudly. .NET has a detector for exactly this: `ServiceProviderOptions.ValidateScopes`, which the host turns on in Development so the capture throws the moment you resolve it.

Arc keeps that detector on. Every host Arc supports settles two `ServiceProviderOptions` fields for you:

| Option            | Value Arc applies                     | Why                                                                                                                                                                                                                                                                                                                 |
| ----------------- | ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ValidateScopes`  | `builder.Environment.IsDevelopment()` | The host's own default, restated so it survives. On in Development, off everywhere else.                                                                                                                                                                                                                            |
| `ValidateOnBuild` | `false`                               | Arc supplies registrations contextually — `IHostApplicationBuilder`, the type a convention binding is for, values only an executing command or an in-flight request can hand over. Eager validation constructs every registration up front and can resolve none of them, so leaving it on fails `Build()` outright. |

The reason both fields have to be stated together is that `UseDefaultServiceProvider` and `ConfigureContainer` each start from a brand new options object — setting one field discards every other value the host had already applied. Turning `ValidateOnBuild` off without restating `ValidateScopes` is what silently took the captive-dependency check with it.

### Overriding it

You own your container. State your own choice and it wins — with one ordering rule that differs by host:

```csharp
// WebApplicationBuilder (ASP.NET Core): call it AFTER AddCratisArc.
builder.AddCratisArc();
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;    // on in every environment, not just Development
    options.ValidateOnBuild = false;  // keep this off — see the table above
});
```

For an `IHostBuilder`, call `UseDefaultServiceProvider` directly on the builder after its Arc registration (there is no `builder.Host` property). Arc calls `UseDefaultServiceProvider` itself on these hosts, and the last call wins, so a call placed _before_ `AddCratisArc` is discarded.

Arc.Core has no such ordering rule. `ArcApplicationBuilder` applies its defaults while it is being constructed, so a `ConfigureContainer` call — your own factory, Autofac, Lamar — replaces them whether you make it before or after `AddCratisArc`:

```csharp
var builder = ArcApplication.CreateBuilder(args);

builder.ConfigureContainer(new MyServiceProviderFactory());  // before or after — either wins
builder.AddCratisArc();
```

> [!WARNING]
> `ValidateOnBuild = true` fails `Build()` on any Arc application. The failure is an `AggregateException` naming the registrations Arc supplies contextually, and it is not a defect in your wiring — leave the flag off.

### When you get no validation at all

`ValidateScopes` follows `IsDevelopment()`, which is an exact match on the environment name `Development`. A host running under a custom name — `Local`, `Dev`, `Staging` — is _not_ Development by that rule, so it gets no scope validation, exactly as a bare .NET host would. If you want the check there, ask for it explicitly with the override above.

## A note on CORS

CORS is **not** an Arc option. In an ASP.NET Core host, configure it with standard ASP.NET Core (`builder.Services.AddCors(...)` and `app.UseCors(...)`). Arc neither wraps nor replaces it. These ASP.NET extensions do not apply to `ArcApplication`; configure cross-origin handling at your trusted ingress for that host.

Generated endpoints accept the [HTTP QUERY method](../queries/using-the-http-query-method.md) in addition to GET by default (`GeneratedApis.EnableQueryHttpMethod = true`). If clients use it across origins, include `QUERY` in your allowed methods (`policy.WithMethods("GET", "POST", "QUERY")`) — it is not a simple method, so cross-origin calls preflight. This is a method-allowlist consideration, not a substitute for configuring allowed origins, headers, and credentials. A client that uses GET does not need QUERY in that allowlist.

CORS does not govern WebSocket connections. To restrict which origins may open observable query WebSocket connections, set `Query.AllowedWebSocketOrigins` to the same origins your CORS policy lists.

## Where to go next

- [ASP.NET Core configuration](../asp-net-core/configuration.md) — route-generation examples and JSON serialization in depth.
- [Arc.Core getting started](../core/getting-started.md) — the console and worker host end to end.
- [Tenancy](../tenancy/configuration.md) — configure how the tenant is resolved.
- [Identity](../identity/index.md) — the identity system and providers.
- [Application calendar](../application-calendar.md) — the application time zone and clock-boundary re-evaluation.
- [Proxy Generation](../proxy-generation/Configuration/index.md) — the build-time `CratisProxies*` settings that must match `GeneratedApis`.
