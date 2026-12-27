---
title: Upgrade to Arc 26
description: Replace removed Arc members and configuration settings before upgrading to Arc 26.
---

## Undeclared commands and queries require sign-in

Commands and queries running through Arc's pipelines now require an authenticated caller unless they declare their own authorization. Mark deliberately public operations with `[AllowAnonymous]`. If the host has no sign-in, configure authentication or explicitly mark the operations that should stay public. Direct HTTP calls to MVC actions still use ASP.NET Core authorization; configure that separately.

Test anonymous requests and background jobs before upgrading. Run background commands and queries inside `ISystemExecution.AsSystem()`, and mark reactors that return commands with `[ExecuteCommandsAsSystem]`. Use Chronicle 19.277.0 or later if the host embeds the Chronicle kernel.

Command, query and slice scenarios without a chosen caller keep the previous baseline. Choosing a caller, including an unauthenticated caller, uses the production default. An explicitly configured value wins in either case.

Set `Cratis:Arc:RequireAuthenticationByDefault` to `true` in Arc 25 to check these paths before upgrading. In Arc 26, set it to `false` to restore the previous open baseline without changing explicit authorization.

## WebSockets trust the application’s own origin

Observable query WebSockets no longer accept every browser origin by default. A different scheme, host or port requires an entry in `Cratis:Arc:Query:AllowedWebSocketOrigins`. In Development, an unset list also accepts loopback origins. Non-browser clients that omit `Origin` are unaffected.

Test the upgrade from each browser front end, including requests through reverse proxies. Behind a proxy that terminates TLS or rewrites the host, configure trusted forwarded headers or list the public origin. Cratis AuthProxy is such a proxy: it sends the public host to your application only in `X-Forwarded-Host`. An origin mismatch receives `403` before the upgrade.

To check the policy before upgrading, configure your allowlist in Arc 25. In Arc 26, set `Cratis:Arc:Query:AllowedWebSocketOrigins` to `["*"]` to restore the previous accept-any-origin behavior.

## Read-model key providers require an identified caller

Commands using `[LookUpBy<TKeyProvider>]` now fail authorization before running an unmarked provider for a System or unauthenticated caller. That includes background commands run under `AsSystem()`. Calls with no caller still fail.

Set `Cratis:Arc:Command:RefuseUnidentifiedKeyProviderCallers` to `true` in Arc 25 and test commands that use a custom provider, including background and anonymous paths. Implement `IAcceptsAnyCaller` on a provider that intentionally handles these callers. To restore the previous behavior for all providers in Arc 26, set the option to `false`.

## Rebuild packages that use the authorization options

`ArcOptions.RequireAuthenticationByDefault` and `CommandOptions.RefuseUnidentifiedKeyProviderCallers` changed from `bool?` to `bool`. Remove assignments of `null` to use the default, or assign an explicit `true` or `false`. Rebuild packages that read or write either property against Arc 26.

## Keep Cratis.Arc.Availability on the same version

Another package can bring in an Arc 25 version of `Cratis.Arc.Availability`. `Cratis.Choreography` built against Arc 25 does this. The build still succeeds, but the availability gate in that version reads attributes that Arc 26 removed and fails with a `TypeLoadException` when it runs.

If your application uses the availability gate, add a direct reference to `Cratis.Arc.Availability` with the same version as your other Arc packages.

## Removed members

| Old name | Replacement |
| --- | --- |
| `ArcAvailabilityOptions.GateNamespace` | Put an `AvailabilityScope` with a typed gate in the namespace. |
| `AvailabilityExpression.For`, `.With`, `.When`, `.AllOf`, `.AnyOf` | Use `For<T>()`, `With<T>()`, `When`, `&` and `\|` in an `AvailabilityBlock`. |
| `AvailabilityModel.From(overrides, declared, manifest)` | Pass the `AvailabilityOverrideManifest` as the fourth argument. Use `AvailabilityOverrideManifest.Empty` if there are no override entries. |
| `[AvailableFor("Plus", "Preview")]` | Define `Plus` and `Preview` as `Audience` types and use `[AvailableFor<Plus, Preview>]`. |
| `[AvailableWith("DataQuality")]` | Define `DataQuality` as an `AvailabilityBlock` and use `[Available<DataQuality>]`. |
| `ConnectionResolutionInterceptor.SqlServerLoginFailed`, `.PostgreSqlAuthenticationFailed` | `SqlServerDatabaseProvider.SqlServerLoginFailed` and `PostgreSqlDatabaseProvider.PostgreSqlAuthenticationFailed`, from the [provider packages](#entity-framework-core-database-providers). |
| `IDatabaseProvider.CreateChangeNotifier(connectionString, loggerFactory, serviceBrokerManager)` | `CreateChangeNotifier(connectionString, services)`, where `services` is an `IServiceProvider`. |
| `DatabaseChangeNotifierFactory(loggerFactory, serviceBrokerManager)` | `DatabaseChangeNotifierFactory(services)`, where `services` is an `IServiceProvider`. |
| `CommandContext.GetResolvedKey(serviceProvider)` | Use `GetResolvedKey()`. Build the context with `ICommandContextValuesBuilder` so it contains the resolved key; the lookup no longer resolves a missing value. |
| .NET `IdentityProvider.IdentityCookieName`, TypeScript `IdentityProvider.CookieName` | Get identity from `/.cratis/me` or use `IdentityProvider.getCurrent()` in the frontend. |
| TypeScript `IdentityProvider.clearIdentityCookie()` | `IdentityProvider.clearCache()`. |
| `IntrospectionEndpointMapper.MapIntrospectionEndpoints(mapper)` | Call `MapIntrospectionEndpoints` with the configured `IntrospectionOptions`. |
| `IntrospectionOptions.TrustForwardedIdentityHeaders` | Set `ArcOptions.TrustForwardedIdentityHeaders`. |
| `ISwitchingPolicy.CanSelectRehearsal(principal, rehearsal)` | Call and implement `AccessTo(principal, rehearsal, cancellationToken)`. Only `Selectable` permits selection. |
| `ISwitchingPolicy.OverridePermissionFor(principal)` | Call and implement `OverridePermissionFor(principal, rehearsal, cancellationToken)`. Use `None` when there is no rehearsal. |
| `SwitchingOptions.RehearsalRoles` | Declare who may select each rehearsal with `AvailableFor` or `Authorize`. Preserve any role restrictions in the new gates. |
| `SwitchingOptions.OverridePermission`, `.OverrideRoles` | Declare permissions on each rehearsal with `AllowsOverrides`. The old settings no longer granted anything. |
| `TenancyOptions.DevelopmentTenantId` | Set `FixedTenantId`. |
| String `McpBuilder.ExposeQuery` and `McpExposure.ExposeQuery` overloads | Use `ExposeQuery<TReadModel>(nameof(TReadModel.Method), name, description)` or put `[ExposeOverMcp]` on the query method. The typed overload requires a method on the named type. |
| `MapCratisArcMcp()` | `MapArcMcp()`. |
| `HostBuilderExtensions.DefaultArcSectionPaths` | Use `HostBuilderExtensions.DefaultSectionPaths` from Arc Core. |
| `MicrosoftIDentityPlatformAuthHandler` constructor without Arc options | Pass `IOptionsMonitor<ArcOptions>` to the remaining constructor. |
| `CommandScenario.UseDecisionReads()` | Let Arc select decision reads from the command declaration. Use `EnableDecisionReads()` when Arc cannot infer the mode. |
| `EventsForEventSourceIdCommandResponseValueHandler`, `EventsWithConcurrencyScopesCommandResponseValueHandler`, `SingleEventForEventSourceIdCommandResponseValueHandler` constructors without event sources | Pass `IEventSources` to the remaining constructors for event routing validation. |
| `GeneratedIdentifierEventsCannotBeSplit` | Remove the catch. Arc no longer throws this exception. |
| `ReadRegionsCannotBeSuspended` | Remove the catch. Arc uses `IUnitOfWork.SuspendReadRegions()` for nested commands. |
| `UnsupportedDatabaseType(connectionString)` | Use `UnsupportedDatabaseType()`. |
| `WellKnownTypeNames.AvailableForAttribute`, `.AvailableWithAttribute` | Match typed availability attributes instead. |
| `ProtectedIdentityAnnotations` | Remove the pass. The Screenplay generator now withholds annotations where it emits identity positions. |
| React `<Arc basePath={…}>` and `ArcContext.basePath` | Use `apiBasePath` for requests and configure your router's basename for client routes. The old prop did neither. |
| TypeScript standalone `formatValidationResult` | Use `createValidationFormatter` from `@cratis/arc/localization/catalog` with an application catalog registry. |

An audience's name is now its type name. If the old name was not a valid C# identifier, such as `Plus tier`, it changes in code and in the generated availability manifest. Your `IAudienceSource` must grant the new name. Until it does, the gate stays closed. A block name now also comes from its type. If the old name was not a valid C# identifier, it changes in code and in the generated availability manifest. Update any references to the old block name.

Arc refuses to start for these removed configuration settings when their values had an effect:

- `Cratis:Arc:Introspection:TrustForwardedIdentityHeaders` with a non-empty value other than `false`: use `Cratis:Arc:TrustForwardedIdentityHeaders`.
- `Cratis:Arc:Tenancy:DevelopmentTenantId` with any value, including a blank one: use `Cratis:Arc:Tenancy:FixedTenantId`.
- `Cratis:Arc:Switching:RehearsalRoles` with any roles: move the restriction to the rehearsal declarations with `AvailableFor` or `Authorize`.

If you bind Arc under a custom section, use that section instead of `Cratis:Arc`.

## Entity Framework Core database providers

`Cratis.Arc.EntityFrameworkCore` no longer includes the SQLite, SQL Server and PostgreSQL drivers. Add the package for each database you use, in the same version as `Cratis.Arc.EntityFrameworkCore`, and register it:

| Database | Package | Registration |
| --- | --- | --- |
| SQLite | `Cratis.Arc.EntityFrameworkCore.Sqlite` | `services.AddSqliteDatabaseProvider()` |
| SQL Server | `Cratis.Arc.EntityFrameworkCore.SqlServer` | `services.AddSqlServerDatabaseProvider()` |
| PostgreSQL | `Cratis.Arc.EntityFrameworkCore.PostgreSql` | `services.AddPostgreSqlDatabaseProvider()` |

Before:

```csharp
builder.AddCratisArc(configureBuilder: arc => arc.WithEntityFrameworkCore(options =>
    options.ConnectionString = "Data Source=app.db"));
```

After, with the package added:

```bash
dotnet add package Cratis.Arc.EntityFrameworkCore.Sqlite
```

```csharp
using Cratis.Arc.EntityFrameworkCore;

builder.Services.AddSqliteDatabaseProvider();
builder.AddCratisArc(configureBuilder: arc => arc.WithEntityFrameworkCore(options =>
    options.ConnectionString = "Data Source=app.db"));
```

A SQLite, SQL Server or PostgreSQL connection without its registered provider throws `MissingDatabaseProvider`, which names the package to add and the method to call. For a context Arc registers from a connection string, including a discovered context, the host does not start.

You also need the package and the call when you configure the driver yourself, for example with `UseSqlite`. The host starts, and `MissingDatabaseProvider` is thrown the first time Arc needs the provider, such as when it maps a Guid property of a `BaseDbContext`, runs a column helper in a migration, upserts, or observes.

Code that runs without your host's services, such as an `IDesignTimeDbContextFactory<TContext>`, registers the provider directly:

```csharp
DatabaseProviders.Register(new SqliteDatabaseProvider());
```

Use `SqlServerDatabaseProvider` or `PostgreSqlDatabaseProvider` for the other databases.

These public types moved. They keep their namespaces, so your `using` lines stay the same:

| Package | Types |
| --- | --- |
| `Cratis.Arc.EntityFrameworkCore.Sqlite` | `SqliteDatabaseProvider`, `SqliteChangeNotifier`, `MigrationsSqlGeneratorForSqlite` |
| `Cratis.Arc.EntityFrameworkCore.SqlServer` | `SqlServerDatabaseProvider`, `SqlServerChangeNotifier`, `IServiceBrokerManager`, `ServiceBrokerManager`, `MigrationsSqlGeneratorForSqlServer` |
| `Cratis.Arc.EntityFrameworkCore.PostgreSql` | `PostgreSqlDatabaseProvider`, `PostgreSqlChangeNotifier`, `PostgreSqlChangeSignal`, `MigrationsSqlGeneratorForPostgreSQL` |

`ConnectionResolutionInterceptor.IsAuthenticationFailure` recognizes only the failures of registered providers. Register the provider before you call it.

If your code uses a driver's own types, such as `SqliteConnection`, the provider package brings that driver with it. If you implement `IDatabaseProvider`, implement its new members.

## OpenAPI on .NET 11

If your `net11.0` application uses `Cratis.Arc.OpenApi`, update any explicit `Microsoft.AspNetCore.OpenApi` reference to 11.x. Custom transformers must use `IDictionary<string, IOpenApiMediaType>` for request and response content. To change the schema, replace the entry with an `OpenApiMediaType` that has the new schema, because `IOpenApiMediaType.Schema` is read-only. Applications targeting `net10.0` are unaffected.

## MongoDB naming policy conflicts

Arc 26 refuses to start a host whose MongoDB naming policy gives different names from the policy the process already uses. Arc 25 logged a warning and changed the names for every host. The first configured host sets the policy, including the default policy if it sets none. `AddCratisMongoDB`, `UseCratisMongoDB`, `WithMongoDB` and `MongoDBDefaults.Initialize` throw `MongoDBNamingPolicyConflict`. They throw when called, except on a generic `HostBuilder`, where registration runs, and throws, when the host is built:

```text
MongoDB naming policy '<requested policy type>' gives different names from '<process policy type>', which this process already uses. Examples: <up to five differences>. Set the same naming policy, with the same settings, on every host in the process.
```

Set the same naming policy, with the same settings, on every host in the process, or run hosts that need different names in separate processes. This also applies to test suites that start several hosts, and to a second MongoDB configuration call for one host after a call that bound the default policy. A later host that sets no policy uses the process policy. The comparison covers sample names and the read models Arc finds, so it does not catch every conflict. See [Configure MongoDB collection and field names](../backend/csharp/mongodb/naming-policies.md).

## HTTP connection resolution

Arc 26 uses its own transport for HTTP connection resolution and built-in OAuth client credentials token requests. Both endpoints require HTTPS and refuse redirects.

1. While still on Arc 25, set `Http:StrictTransport` and `Http:Authentication:StrictTransport` to `true` in each affected `ConnectionResolution` slot (`Connection` or `Identity`) and test both requests.
2. Replace any redirecting URL with the final HTTPS endpoint in `Http:Endpoint` or `Http:Authentication:TokenEndpoint`. For local HTTP, set `Http:AllowLoopbackHttp` for the resolution endpoint and `Http:Authentication:AllowLoopbackHttp` for the token endpoint. Enable only the settings you need; each allows direct loopback requests without proxies or redirects.
3. When upgrading, use the `HttpConnectionResolver` and `ClientCredentialsAccessTokenProvider` constructors without `HttpClient`. If you passed an `HttpClient` to trust a private CA, add that CA to the host or container trust store. If you cannot do that, implement a [custom `IConnectionResolver`](../backend/csharp/tenancy/connection-resolution.md#what-a-resolver-answers).
4. Remove both `StrictTransport` settings. Arc checks the `ConnectionResolution` tree under `Cratis:Arc` (or your custom Arc section), `Cratis:EntityFrameworkCore`, and `Cratis:MongoDB` and `Cratis:Neo4j` (or their custom paths). A leftover `true` is accepted, but `false` or an invalid value prevents startup and names the full key.

A plain-HTTP service name inside a cluster needs TLS. There is no opt-out for non-loopback HTTP. If your app never set `StrictTransport`, startup does not flag the plain-HTTP endpoint; the first connection resolution that uses it fails.
