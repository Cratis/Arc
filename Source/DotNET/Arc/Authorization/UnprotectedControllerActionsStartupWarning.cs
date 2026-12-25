// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.AspNetCore.EndpointGroups;
using Cratis.Arc.Capabilities;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ControllerBased;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Warns once at startup about controller-based commands and queries that ASP.NET Core leaves open, while
/// <see cref="ArcOptions.RequireAuthenticationByDefault"/> is on and suggests that they are protected.
/// </summary>
/// <remarks>
/// It only reports: it never takes part in authorizing a request, and a failure never stops the host from starting.
/// </remarks>
/// <param name="services">The application's service provider.</param>
/// <param name="options">The configured Arc options.</param>
/// <param name="logger">The logger to warn with.</param>
internal sealed class UnprotectedControllerActionsStartupWarning(
    IServiceProvider services,
    IOptions<ArcOptions> options,
    ILogger<UnprotectedControllerActionsStartupWarning> logger) : IHostedLifecycleService
{
    /// <summary>
    /// The number of controller actions the warning names.
    /// </summary>
    internal const int MaximumNames = 10;

    static readonly TimeSpan _policyTimeout = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task StartedAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Every hosted service has started, including the web server, so the endpoints and their conventions are final.
            await WarnAboutUnprotectedActions(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The host is giving up on starting, so there is nothing to report.
        }
        catch (Exception exception)
        {
            ReportFailure(exception);
        }
    }

    /// <inheritdoc/>
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    static bool IsUnprotectedOperation(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action &&
        (action.MethodInfo.IsCommand() || action.MethodInfo.IsQuery()) &&
        !HasAuthorizationMetadata(endpoint.Metadata) &&
        !IsDeclaredOpen(endpoint.Metadata, action) &&
        !action.FilterDescriptors.Any(descriptor =>
            descriptor.Filter is IAllowAnonymousFilter ||
            MayAuthorize(descriptor));

    static bool HasAuthorizationMetadata(EndpointMetadataCollection metadata) =>
        metadata.Any(item => item is IAuthorizeData or IAllowAnonymous or AuthorizationPolicy or IAuthorizationRequirementData);

    /// <summary>
    /// Checks whether the action is open on purpose.
    /// </summary>
    /// <param name="metadata">The metadata of the action's endpoint.</param>
    /// <param name="action">The controller action.</param>
    /// <returns>True when Arc's own attributes declare it open. MVC does not enforce Arc's own [Authorize], so that does not count as protection.</returns>
    static bool IsDeclaredOpen(EndpointMetadataCollection metadata, ControllerActionDescriptor action) =>
        metadata.LastOrDefault(item => item is AllowAnonymousAttribute or AuthorizeAttribute) is AllowAnonymousAttribute ||
        ExemptFromAuthenticationByDefaultAttribute.AppliesTo(action.ControllerTypeInfo);

    /// <summary>
    /// Checks whether a filter could refuse a caller. A filter that cannot be judged counts, so the warning never claims too much.
    /// </summary>
    /// <param name="descriptor">The MVC filter descriptor.</param>
    /// <returns>True unless the filter is known not to authorize. [RequireHttps] is an authorization filter, but never looks at the caller.</returns>
    static bool MayAuthorize(FilterDescriptor descriptor)
    {
        var type = descriptor.Filter.GetType();
        if (type == typeof(RequireHttpsAttribute))
        {
            return false;
        }

        if (descriptor.Filter is TypeFilterAttribute typeFilter && IsPlainTypeFilter(type))
        {
            return typeFilter.ImplementationType != typeof(RequireHttpsAttribute) &&
                ControllerQueryAuthorizationFilters.RequiresMvcAuthorization(new FilterDescriptor(new TypeFilterAttribute(typeFilter.ImplementationType), descriptor.Scope));
        }

        return ControllerQueryAuthorizationFilters.RequiresMvcAuthorization(descriptor);
    }

    static bool IsPlainTypeFilter(Type type) =>
        type == typeof(TypeFilterAttribute) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TypeFilterAttribute<>));

    async Task WarnAboutUnprotectedActions(CancellationToken cancellationToken)
    {
        if (options.Value.RequireAuthenticationByDefault != true)
        {
            return;
        }

        var names = GetUnprotectedActions();
        if (names.Length == 0 || await HasFallbackPolicy(cancellationToken))
        {
            return;
        }

        var listed = string.Join(", ", names.Take(MaximumNames));
        logger.UnprotectedControllerActions(names.Length, names.Length > MaximumNames ? $"{listed} and {names.Length - MaximumNames} more" : listed);
    }

    string[] GetUnprotectedActions() =>
        (services.GetService<EndpointDataSource>()?.Endpoints ?? [])
            .Where(endpoint => IsUnprotectedOperation(endpoint) && !IsBehindCapabilityGate(endpoint))
            .Select(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!)
            .Select(action => $"{action.ControllerTypeInfo.FullName}.{action.MethodInfo.Name}")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

    bool IsBehindCapabilityGate(Endpoint endpoint) =>
        services.HasCapabilities() &&
        endpoint.Metadata.GetMetadata<EndpointGroupMetadata>()?.Name == services.GetRequiredService<IOptions<CapabilitiesOptions>>().Value.EndpointGroup &&
        !services.GetRequiredService<CapabilityEndpointSelection>().IsOutside(endpoint);

    void ReportFailure(Exception exception)
    {
        try
        {
            logger.CheckFailed(exception);
        }
        catch
        {
            // Logging can be what failed, and a diagnostic must not prevent the host from starting.
        }
    }

    async Task<bool> HasFallbackPolicy(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider.GetService<IAuthorizationPolicyProvider>();

        // The host waits for this check, so a policy provider that never answers must not keep it from starting.
        return provider is not null && await provider.GetFallbackPolicyAsync().WaitAsync(_policyTimeout, cancellationToken) is not null;
    }
}
