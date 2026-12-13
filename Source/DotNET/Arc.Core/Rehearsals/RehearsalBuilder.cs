// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Builds the <see cref="RehearsalDefinition"/> of a rehearsal.
/// </summary>
/// <param name="name">The name of the rehearsal.</param>
public class RehearsalBuilder(RehearsalName name)
{
    readonly List<string> _grants = [];
    readonly List<string> _suspends = [];
    readonly RehearsalChronicleBuilder _chronicle = new();
    readonly RehearsalGatesCollector _access = new();
    RehearsalOverrides _overrides = RehearsalOverrides.None;
    string _description = string.Empty;

    /// <summary>
    /// Describes what the rehearsal is for.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Description(string description)
    {
        _description = description ?? string.Empty;
        return this;
    }

    /// <summary>
    /// Grants audiences to every caller in the rehearsal, on top of the real grants.
    /// </summary>
    /// <param name="audiences">The audiences to grant.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Grants(params string[] audiences)
    {
        _grants.AddRange(audiences.Where(_ => !string.IsNullOrWhiteSpace(_)).Select(_ => _.Trim()));
        return this;
    }

    /// <summary>
    /// Suspends modules, features or slices in the rehearsal. A suspension can never be overridden.
    /// </summary>
    /// <param name="partPaths">The part paths, separated by '/', for example <c>Payments/Settlement</c>.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Suspends(params string[] partPaths)
    {
        _suspends.AddRange(partPaths.Where(_ => !string.IsNullOrWhiteSpace(_)).Select(_ => _.Trim().Trim('/')));
        return this;
    }

    /// <summary>
    /// Adds an availability gate a caller must pass to select the rehearsal. Every gate added must hold.
    /// </summary>
    /// <param name="gate">The <see cref="RehearsalAvailabilityGate"/>.</param>
    /// <returns>The builder for continuation.</returns>
    /// <remarks>
    /// The caller's audiences are evaluated as in production, never with the rehearsal's own grants. The availability engine
    /// adds <c>AvailableFor&lt;TAudience&gt;()</c>, <c>Available&lt;TBlock&gt;()</c> and <c>AvailableWhen&lt;TCondition&gt;()</c>,
    /// which call this. Without any gate or policy, nobody may select the rehearsal outside Development.
    /// </remarks>
    public RehearsalBuilder Available(RehearsalAvailabilityGate gate)
    {
        _access.Add(gate);
        return this;
    }

    /// <summary>
    /// Requires a caller to satisfy an authorization policy to select the rehearsal.
    /// </summary>
    /// <param name="policy">The name of the policy: an ASP.NET Core authorization policy, or an Arc policy on a host without ASP.NET Core.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Authorize(string policy)
    {
        _access.Authorize(policy);
        return this;
    }

    /// <summary>
    /// Allows callers inside the rehearsal to override availability for their own requests.
    /// </summary>
    /// <param name="permission">How far they may: <see cref="AvailabilityOverridePermission.Narrow"/> switches off only, <see cref="AvailabilityOverridePermission.Widen"/> on and off.</param>
    /// <param name="configure">The callback declaring who may, through the <see cref="RehearsalOverridesBuilder"/>.</param>
    /// <returns>The builder for continuation.</returns>
    /// <remarks>
    /// Outside Development, overrides are only possible inside a rehearsal that allows them; production always runs as declared.
    /// Suspensions are never overridable.
    /// </remarks>
    public RehearsalBuilder AllowsOverrides(AvailabilityOverridePermission permission, Action<RehearsalOverridesBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new RehearsalOverridesBuilder();
        configure(builder);
        _overrides = new(permission, builder.Build());
        return this;
    }

    /// <summary>
    /// Configures how Chronicle treats the rehearsal.
    /// </summary>
    /// <param name="configure">The callback configuring the <see cref="RehearsalChronicleBuilder"/>.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalBuilder Chronicle(Action<RehearsalChronicleBuilder> configure)
    {
        configure(_chronicle);
        return this;
    }

    /// <summary>
    /// Builds the definition.
    /// </summary>
    /// <returns>The <see cref="RehearsalDefinition"/>.</returns>
    internal RehearsalDefinition Build() => new(
        name,
        _description,
        [.. _grants.Distinct(StringComparer.Ordinal)],
        [.. _suspends.Distinct(StringComparer.Ordinal)],
        _chronicle.Build())
    {
        Access = _access.Build(),
        Overrides = _overrides
    };
}
