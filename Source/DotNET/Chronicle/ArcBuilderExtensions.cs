// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;
using Cratis.Arc.Chronicle.Auditing;
using Cratis.Arc.Chronicle.Identities;
using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Arc.Chronicle.Rehearsals;
using Cratis.Arc.Chronicle.Tenancy;
using Cratis.Arc.Http;
using Cratis.Chronicle;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc;

/// <summary>
/// Extension methods for <see cref="IArcBuilder"/> for adding Chronicle support.
/// </summary>
public static class ArcBuilderExtensions
{
    /// <summary>
    /// Adds the Chronicle event store client to an Arc application, so commands and queries can append and read
    /// events. Chronicle becomes tenant-aware automatically, scoping every event store to the active tenant.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This wires the Chronicle client only — it connects (over gRPC, using the connection string from
    /// configuration) to a Chronicle instance that runs on its own, typically the <c>cratis/chronicle</c>
    /// container. It does not start an event store inside your process.
    /// </para>
    /// <para>
    /// Call this on the <see cref="IArcBuilder"/> from <c>AddCratisArc</c> when you want event sourcing but are
    /// wiring authentication yourself. <c>AddCratis</c> composes it for you as part of the all-in-one setup. Once
    /// added, activate it with <c>UseCratisChronicle</c> on the built application (or <c>UseCratis</c>, which
    /// activates both halves).
    /// </para>
    /// </remarks>
    /// <param name="builder">The <see cref="IArcBuilder"/> to add to.</param>
    /// <param name="configureOptions">Optional callback for configuring <see cref="ChronicleClientOptions"/>.</param>
    /// <param name="configureChronicleBuilder">Optional callback for configuring the <see cref="IChronicleBuilder"/>.</param>
    /// <returns><see cref="IArcBuilder"/> for continuation.</returns>
    public static IArcBuilder WithChronicle(
        this IArcBuilder builder,
        Action<ChronicleClientOptions>? configureOptions = default,
        Action<IChronicleBuilder>? configureChronicleBuilder = default)
    {
        builder.Services.AddAggregateRoots(builder.Types);

        // Chronicle creates its connection from options unless the application supplies one explicitly.
        // A convention binding bypasses that factory and cannot supply the connection's constructor values.
        builder.Services.RemoveArcServiceBindingsFor(typeof(IChronicleConnection));

        var beforeChronicle = new HashSet<ServiceDescriptor>(builder.Services, ReferenceEqualityComparer.Instance);
        var applicationBindings = new HashSet<ServiceDescriptor>(ReferenceEqualityComparer.Instance);
        IChronicleBuilder chronicle = null!;
        builder.AppBuilder.AddCratisChronicle(
            configureOptions: options =>
            {
                options.EventStoreNamespaceResolverType = typeof(TenantNamespaceResolver);
                var beforeCallback = new HashSet<ServiceDescriptor>(builder.Services, ReferenceEqualityComparer.Instance);
                configureOptions?.Invoke(options);
                applicationBindings.UnionWith(builder.Services.Where(binding => !beforeCallback.Contains(binding)));
            },
            configure: chronicleBuilder =>
            {
                chronicle = chronicleBuilder;
                var beforeCallback = new HashSet<ServiceDescriptor>(builder.Services, ReferenceEqualityComparer.Instance);
                configureChronicleBuilder?.Invoke(chronicleBuilder);
                applicationBindings.UnionWith(builder.Services.Where(binding => !beforeCallback.Contains(binding)));
                builder.Services.AddReadModels(chronicleBuilder.ClientArtifactsProvider);
            });
        ProtectedValidatorReadBindings.RecordClientReaders(builder.Services, beforeChronicle, applicationBindings);

        builder.Services.AddArcIdentityProvider(
            chronicle,
            services => services.GetService<IIdentityProvider>() ?? new BaseIdentityProvider(),
            services => services.GetRequiredService<IHttpRequestContextAccessor>().Current is not null);

        // The event store owns the manager, including its lifecycle policy and namespace.
        // Replace only the convention binding, preserving explicit registrations and later convention passes.
        builder.Services.RemoveArcServiceBindingsFor(typeof(IUnitOfWorkManager));
        builder.Services.TryAddScoped(services => services.GetRequiredService<IEventStore>().UnitOfWorkManager);

        // Register after Chronicle: its own IDecisionReads registration otherwise replaces the command-aware one.
        builder.Services.AddCommandAwareDecisionReads();

        // Every audited action is also appended to the event log, on top of the default log and span event.
        builder.Services.RemoveAll<IAudit>();
        builder.Services.AddScoped<IAudit>(services => new ChronicleAudit(
            new LoggingAudit(services.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance),
            services.GetProductionEventStore));

        // Work in a rehearsal appends to the rehearsal's event store, and deliveries run in the rehearsal of their events.
        builder.Services.AddChronicleRehearsals();

        return builder;
    }
}
