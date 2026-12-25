// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Availability;
using Cratis.Arc.Contexts;
using Cratis.Arc.Slices;
using Cratis.Arc.Tenancy;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries;

/// <summary>
/// Defines the context for a query.
/// </summary>
/// <param name="Name">The name of the query.</param>
/// <param name="CorrelationId">The <see cref="CorrelationId"/> for the query.</param>
/// <param name="Paging">The <see cref="Paging"/> information.</param>
/// <param name="Sorting">The <see cref="Sorting"/> information.</param>
/// <param name="Arguments">Optional arguments for the query.</param>
/// <param name="Dependencies">Optional dependencies required to handle the query.</param>
/// <param name="ServiceProvider">The <see cref="IServiceProvider"/> scoped to the query, used to resolve scoped collaborators such as validators during the query's lifetime.</param>
/// <param name="CancellationToken">The cancellation token for the query, so a cancelled request is not mistaken for invalid input.</param>
public record QueryContext(FullyQualifiedQueryName Name, CorrelationId CorrelationId, Paging Paging, Sorting Sorting, QueryArguments? Arguments = null, IEnumerable<object>? Dependencies = null, IServiceProvider? ServiceProvider = null, CancellationToken CancellationToken = default)
{
    /// <summary>
    /// Represents a query context that is not set.
    /// </summary>
    public static readonly QueryContext NotSet = new("[NotSet]", CorrelationId.NotSet, Paging.NotPaged, Sorting.None);

    readonly AvailabilityInvocationIdentity _invocations = new();
    ClaimsPrincipal? _authorizedPrincipal;

    /// <summary>
    /// Gets the time Arc received this query operation. Model-bound dispatch captures it before binding and authorization preparation;
    /// MVC action filters capture it after MVC binding. This is neither network arrival nor time before application middleware.
    /// A hand-constructed context has <see langword="default"/> unless the caller sets this property.
    /// </summary>
    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>
    /// Gets the values the model adds to <c>$context</c> with <c>provide</c>, resolved lazily, once, for the request.
    /// </summary>
    /// <remarks>
    /// Read them by name, such as <c>context.Values.Vessel</c>. An absent value is <see langword="null"/>, which is unknown.
    /// </remarks>
    public dynamic Values
    {
        [RequiresDynamicCode("Reading a value by name uses dynamic dispatch. Use ProvidedValues or ValuesAs where dynamic code is unavailable.")]
        get => ProvidedValues.AsDynamic();
    }

    /// <summary>
    /// Gets the provided values with the asynchronous and typed reads of <see cref="ContextValues"/>.
    /// </summary>
    public ContextValues ProvidedValues => ContextValues.ForExecution(ServiceProvider, FindPart, FindInvocation, CancellationToken);

    /// <summary>
    /// Gets the <see cref="Slices.SliceLocation"/> of the query, resolved from the same namespace mapping as its generated proxy.
    /// </summary>
    /// <remarks>
    /// Arc sets it from the read model type for model-bound queries and from the controller type for controller
    /// actions. A hand-constructed context has <see cref="SliceLocation.NotSet"/> unless the caller sets it.
    /// Unlike <see cref="Commands.CommandContext"/>, which carries the command type and resolves its location lazily,
    /// a query context carries only the query name; the type that owns the query is known to the pipeline and the
    /// action filter, so they resolve the location and set it here.
    /// </remarks>
    public SliceLocation SliceLocation { get; init; } = SliceLocation.NotSet;

    /// <summary>
    /// Gets or sets the total number of items in the query.
    /// </summary>
    public int TotalItems
    {
        get => Total.Value;
        set => Total = new(value, false);
    }

    /// <summary>
    /// Gets the principal selected during authorization, for a long-lived subscription's identity snapshot.
    /// </summary>
    public ClaimsPrincipal? AuthorizedPrincipal
    {
        get => _authorizedPrincipal;
        internal set
        {
            _authorizedPrincipal = value;
            AuthorizedPrincipalSnapshot = value is null ? null : AuthorizationPrincipalIdentity.Capture(value);
        }
    }

    /// <summary>
    /// Gets or sets the serializable effective scope selected by a query filter for this subscription.
    /// An absent scope is <see langword="null"/>.
    /// </summary>
    public object? SubscriptionScope { get; set; }

    /// <summary>
    /// Gets <see cref="TotalItems"/> together with who published it.
    /// </summary>
    internal QueryTotal Total { get; private set; } = new(0, false);

    /// <summary>
    /// Gets the identity of <see cref="AuthorizedPrincipal"/> as it was when authorization selected it.
    /// </summary>
    internal PrincipalSnapshot? AuthorizedPrincipalSnapshot { get; private set; }

    /// <summary>
    /// Gets the operation-local authorization plan prepared by a host before creating a fresh execution scope.
    /// </summary>
    internal PreparedAuthorization? PreparedAuthorization { get; set; }

    /// <summary>
    /// Gets the successful asynchronous authorization verdict for the final pre-invocation identity check.
    /// </summary>
    internal AuthorizedExecution? AuthorizedExecution { get; set; }

    /// <summary>Gets or sets the immutable scope snapshot captured after filtering and before query execution.</summary>
    internal ObservableQuerySubscriptionScopeSnapshot? SubscriptionScopeSnapshot { get; set; }

    /// <summary>Gets or sets the captured tenant used after the direct query pipeline returns.</summary>
    internal TenantId? EmissionTenant { get; set; }

    /// <summary>Gets or sets the still-live direct request's native scope factory.</summary>
    internal Func<ClaimsPrincipal, IServiceProvider, IDisposable?>? NativeEmissionRequest { get; set; }

    /// <summary>
    /// Gets the provided values as a statically typed payload without dynamic dispatch.
    /// </summary>
    /// <typeparam name="T">A type whose public properties, or constructor parameters, are named after the provided values.</typeparam>
    /// <returns>The provided values as <typeparamref name="T"/>.</returns>
    /// <exception cref="ContextValuesTypeMismatch">The provided values do not fit <typeparamref name="T"/>.</exception>
    public T ValuesAs<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)] T>() => ProvidedValues.ValuesAs<T>();

    /// <summary>
    /// Publishes the total of an observation that also states the total on each emission.
    /// </summary>
    /// <param name="totalItems">The total number of items.</param>
    /// <remarks>
    /// Assigning <see cref="TotalItems"/> instead replaces the total for every emission, which is how an application
    /// states its own count for a composed result.
    /// </remarks>
    internal void PublishObservedTotal(int totalItems) => Total = new(totalItems, true);

    /// <summary>Gets the bound query's invocation identity for the pipeline-selected operation type.</summary>
    /// <param name="part">The operation type already selected by the query performer.</param>
    /// <returns>The identity shared by this query's gate and value readers.</returns>
    internal AvailabilityInvocation InvocationFor(Type part) => _invocations.For(part, Arguments, ReceivedAt);

    /// <summary>Gets the bound invocation when a performer or controller has identified its operation type.</summary>
    /// <returns>The invocation, or null when the operation type cannot be established.</returns>
    internal AvailabilityInvocation? FindInvocation() => (_invocations.Current?.Part ?? FindPart()) is { } part ? InvocationFor(part) : null;

    /// <summary>Gets an independent copy of the admitted subscription scope for an emission.</summary>
    /// <returns>A fresh scope copy, or null when none was supplied.</returns>
    internal object? CreateSubscriptionScope() => SubscriptionScopeSnapshot?.CreateScope();

    Type? FindPart() =>
        ServiceProvider?.GetService<IQueryPerformerProviders>() is { } providers && providers.TryGetPerformersFor(Name, out var performer) ? performer.Type : null;
}
