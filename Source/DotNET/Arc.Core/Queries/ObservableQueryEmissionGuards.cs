// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.DependencyInjection;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries;

/// <summary>
/// Represents an implementation of <see cref="IObservableQueryEmissionGuards"/>.
/// </summary>
/// <param name="types">The <see cref="ITypes"/> used to discover <see cref="IGuardObservableQueryEmission"/> implementations.</param>
/// <param name="arcOptions">The Arc options that provide the configured JSON serializer.</param>
/// <param name="logger">The logger.</param>
/// <remarks>
/// The guard types are discovered once; the instances are created per emission from the <em>per-subscription</em>
/// service provider carried on the <see cref="ObservableQueryEmissionContext"/>. Resolving them from the root provider
/// instead would hand a guard whatever scoped collaborator happened to be cached there first, which for a
/// tenant-resolving or session-reading guard is the wrong answer rather than a missing one.
/// </remarks>
[Singleton]
public class ObservableQueryEmissionGuards(
    ITypes types,
    IOptions<ArcOptions> arcOptions,
    ILogger<ObservableQueryEmissionGuards> logger) : IObservableQueryEmissionGuards
{
    readonly Type[] _guardTypes = [.. types.FindMultiple<IGuardObservableQueryEmission>()];

    /// <summary>
    /// Initializes a new instance of the <see cref="ObservableQueryEmissionGuards"/> class with Arc's default serializer options.
    /// </summary>
    /// <param name="types">The types used to discover guards.</param>
    /// <param name="logger">The logger.</param>
    public ObservableQueryEmissionGuards(ITypes types, ILogger<ObservableQueryEmissionGuards> logger)
        : this(types, Options.Create(new ArcOptions()), logger)
    {
    }

    /// <inheritdoc/>
    public bool HasGuards => _guardTypes.Length > 0;

    /// <inheritdoc/>
    public async Task<ObservableQueryEmissionVerdict> Guard(ObservableQueryEmissionContext context)
    {
        var aggregate = ObservableQueryEmissionVerdict.Allow;
        var principalSnapshot = ClonePrincipal(context.Principal);
        var argumentsSnapshot = new ObservableQueryArgumentsSnapshot(
            context.Arguments,
            arcOptions.Value.JsonSerializerOptions);
        var scopeSnapshot = context.SubscriptionScopeSnapshot;

        foreach (var guardType in _guardTypes)
        {
            ObservableQueryEmissionVerdict verdict;

            IGuardObservableQueryEmission guard;

            try
            {
                guard = (IGuardObservableQueryEmission)ActivatorUtilities.GetServiceOrCreateInstance(context.ServiceProvider, guardType);
            }
            catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
            {
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }
            catch (ObjectDisposedException) when (context.CancellationToken.IsCancellationRequested)
            {
                // The per-subscription provider was disposed during subscription teardown.
                // This is ordinary teardown, not an application guard failure.
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }
            catch (Exception error) when (!IsFatal(error))
            {
                logger.EmissionGuardFailed(context.QueryName, guardType, error);
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }

            try
            {
                // External callers supply a scope value; Arc transports already carry the validated snapshot.
                // Keep validation inside this try so an unrepresentable value fails closed like a guard failure.
                scopeSnapshot ??= context.SubscriptionScope is { } scope
                    ? new ObservableQuerySubscriptionScopeSnapshot(scope, arcOptions.Value.JsonSerializerOptions)
                    : null;
                var guardContext = context with
                {
                    Arguments = argumentsSnapshot.CreateArguments(),
                    Principal = ClonePrincipal(principalSnapshot),
                    SubscriptionScope = scopeSnapshot?.CreateScope()
                };
                verdict = await guard.Guard(guardContext);
            }
            catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
            {
                // The subscription ended while the guard was running — a closed tab, not a security failure. The
                // guard is told to observe this token and the documentation tells its author to, so logging an
                // ordinary teardown as "your authorization guard failed" would turn every disconnect into an Error.
                // The verdict is still the closed one: there is nothing left to write to.
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }
            catch (Exception error) when (!IsFatal(error))
            {
                // Fail closed. A guard that cannot answer must not become an implicit allow — the application would
                // believe the stream is protected while it keeps flowing. Non-fatal failures are swallowed here on
                // purpose: the callers are async void emission callbacks, where anything escaping is unobserved.
                logger.EmissionGuardFailed(context.QueryName, guardType, error);
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }

            if (verdict == ObservableQueryEmissionVerdict.DenyAndTerminate)
            {
                return ObservableQueryEmissionVerdict.DenyAndTerminate;
            }

            // Keep the strongest remaining verdict without treating the published numbers as precedence.
            if (PrecedenceOf(verdict) > PrecedenceOf(aggregate))
            {
                aggregate = verdict;
            }
        }

        return aggregate;
    }

    static int PrecedenceOf(ObservableQueryEmissionVerdict verdict) => verdict switch
    {
        ObservableQueryEmissionVerdict.DenyAndTerminate => 3,
        ObservableQueryEmissionVerdict.Unavailable => 2,
        ObservableQueryEmissionVerdict.Suppress => 1,
        _ => 0
    };

    static ClaimsPrincipal? ClonePrincipal(ClaimsPrincipal? principal) =>
        principal is null
            ? null
            : new ClaimsPrincipal(principal.Identities.Select(identity => identity.Clone()));

    static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or
            StackOverflowException or
            AccessViolationException or
            AppDomainUnloadedException or
            BadImageFormatException or
            CannotUnloadAppDomainException or
            InvalidProgramException;
}
