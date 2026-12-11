// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Arc.Authorization;
using Cratis.Arc.DependencyInjection;
using Cratis.Arc.Observability;
using Cratis.DependencyInjection;
using Cratis.Traces;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Commands;

/// <summary>
/// Represents an instance of <see cref="ICommandFilters"/>.
/// </summary>
/// <param name="filters">The collection of <see cref="ICommandFilter"/> to use for filtering commands.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
[Singleton]
public class CommandFilters(IInstancesOf<ICommandFilter> filters, IActivitySource<CommandFilters> activitySource) : ICommandFilters
{
    /// <inheritdoc/>
    public async Task<CommandResult> OnExecution(CommandContext context)
    {
        var result = CommandResult.Success(context.CorrelationId);
        using var span = activitySource.OnExecution(context.Type.FullName ?? context.Type.Name);
        OperationActivity.AddCommandType(span.Activity, context.Type);

        // Filters are resolved from the command's own scope rather than the provider that constructed this singleton,
        // so a filter depending on a scoped service is created in the scope the command runs in instead of the root.
        var discoveredFilters = DiscoveredInstances.ResolvedFrom(context.ServiceProvider, filters);

        // Framework pre-validation filters (key resolution) run after authorization and before every ordinary filter, so an
        // unauthorized caller never reaches them and validators can rely on their output.
        // Evaluate authorization filters before ordinary filters, independent of the order IInstancesOf yields them.
        // Without this the short-circuit below could return on a validation failure before the authorization filter
        // runs, leaving the authorization verdict at its default (authorized) and reporting a forbidden caller as
        // authorized. Within a group filters are ordered by full type name (ordinal), not discovery order, so which blocking filter
        // short-circuits the chain, and hence the refusal the caller sees, does not depend on undefined discovery order.
        foreach (var filter in discoveredFilters.OrderBy(filter => filter is IAvailabilityCommandFilter ? 0 : filter is IAuthorizationCommandFilter ? 1 : filter is IPreValidationCommandFilter ? 2 : 3).ThenBy(filter => filter.GetType().FullName, StringComparer.Ordinal))
        {
            using var authorizationSpan = filter is IAuthorizationCommandFilter
                ? OperationActivity.StartCommandChild(activitySource.ActualSource, WellKnownTelemetryNames.CommandAuthorizeSpan, context.Type)
                : null;
            try
            {
                var filterResult = await filter.OnExecution(context);
                if (filterResult is not null)
                {
                    result.MergeWith(filterResult);
                }
            }
            catch (InvalidAuthorizationConfiguration ex)
            {
                context.ServiceProvider?.GetService<ILogger<CommandFilters>>()?.AuthorizationConfigurationFailed(ex);
                result.MergeWith(CommandResult.AuthorizationConfigurationFailure(context.CorrelationId));
            }
            catch (Exception ex)
            {
                // A throwing filter must not abort the chain and discard the verdicts of the filters that already
                // ran (e.g. a clean Unauthorized from an authorization filter). Merge the failure into the running
                // result so prior verdicts are preserved. FromException maps an IValidationFailure (invalid client
                // input) to a validation failure (400) and anything else to an error (500). The short-circuit below
                // respects the severity of validation failures.
                result.MergeWith(CommandResult.FromException(context.CorrelationId, ex));
                OperationActivity.RecordFailure(authorizationSpan, ex, context.CancellationToken);
            }

            if (authorizationSpan is { IsAllDataRequested: true } authorizationActivity && !result.IsAuthorized)
            {
                authorizationActivity.AddEvent(new ActivityEvent(WellKnownTelemetryNames.AuthorizationDeniedEvent));
            }

            // Preserve non-blocking validation results while still running later filters that may reject the command.
            // Authorization denials, exceptions and validation failures above the effective threshold stop the chain.
            if (CommandValidationResults.IsBlocking(result, context.AllowedSeverity, context.BlockUnknownValidationSeverity))
            {
                return result;
            }
        }

        return result;
    }
}