---
title: Upgrade to Arc 26
description: Replace removed Arc members and configuration settings before upgrading to Arc 26.
---

## Removed members

| Old name | Replacement |
| --- | --- |
| `ArcAvailabilityOptions.GateNamespace` | Put an `AvailabilityScope` with a typed gate in the namespace. |
| `AvailabilityExpression.For`, `.With`, `.When`, `.AllOf`, `.AnyOf` | Use `For<T>()`, `With<T>()`, `When`, `&` and `\|` in an `AvailabilityBlock`. |
| `AvailabilityModel.From(overrides, declared, manifest)` | Pass the `AvailabilityOverrideManifest` as the fourth argument. Use `AvailabilityOverrideManifest.Empty` if there are no override entries. |
| `[AvailableFor("Plus", "Preview")]` | Define `Plus` and `Preview` as `Audience` types and use `[AvailableFor<Plus, Preview>]`. |
| `[AvailableWith("DataQuality")]` | Define `DataQuality` as an `AvailabilityBlock` and use `[Available<DataQuality>]`. |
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
