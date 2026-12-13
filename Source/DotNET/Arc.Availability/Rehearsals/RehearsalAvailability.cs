// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Context;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Availability.Rehearsals;

/// <summary>
/// Represents the <see cref="IRehearsalAvailability"/> of the availability engine.
/// </summary>
/// <remarks>
/// The caller's audiences are resolved as in production: for its tenant and identity, without a rehearsal, so neither the
/// rehearsal's preset nor rehearsal-level grants count, and the caller's availability overrides do not apply. A gate that
/// cannot be decided, or that was not declared with the availability engine, does not hold.
/// </remarks>
/// <param name="evaluator">The <see cref="IAvailabilityEvaluator"/>.</param>
/// <param name="contextValues">The <see cref="ContextValueCatalog"/> conditions read from.</param>
/// <param name="audiences">The <see cref="IAudienceResolver"/>.</param>
/// <param name="tenants">The <see cref="ITenantIdAccessor"/> giving the caller's tenant.</param>
/// <param name="services">The <see cref="IServiceProvider"/> conditions are created with.</param>
[IgnoreConvention]
public class RehearsalAvailability(
    IAvailabilityEvaluator evaluator,
    ContextValueCatalog contextValues,
    IAudienceResolver audiences,
    ITenantIdAccessor tenants,
    IServiceProvider services) : IRehearsalAvailability
{
    /// <inheritdoc/>
    public async ValueTask<bool> IsAvailableTo(ClaimsPrincipal principal, IReadOnlyList<RehearsalAvailabilityGate> gates, CancellationToken cancellationToken = default)
    {
        if (gates.Count == 0 || gates.Any(_ => _ is not RehearsalAvailabilityTerm))
        {
            return false;
        }

        var conditions = TypedAvailability.ConditionFactory(services);
        var expressions = gates.Cast<RehearsalAvailabilityTerm>().Select(_ => _.Term.ToExpression(conditions)).ToArray();
        var subject = AvailabilitySubjectProvider.SubjectFor(TenantOf(), principal);
        var resolver = contextValues.CreateResolver(
            ContextScope.Application,
            AvailabilityRequestContext.AmbientValuesFor(subject),
            async token => await audiences.Resolve(subject, token));
        var result = await evaluator.EvaluatePath(expressions, resolver, cancellationToken);
        return result.IsAvailable;
    }

    TenantId TenantOf()
    {
        try
        {
            return tenants.Current;
        }
        catch (Exception exception) when (TenantMembershipDenied.IsCauseOf(exception))
        {
            // A caller outside the tenant holds none of its grants; the request itself is refused where the tenant is used.
            return TenantId.NotSet;
        }
    }
}
