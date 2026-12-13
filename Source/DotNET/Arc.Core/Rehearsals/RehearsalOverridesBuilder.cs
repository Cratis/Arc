// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Builds who may override availability inside a rehearsal.
/// </summary>
/// <remarks>
/// A caller is given the permission when it passes every declared gate: availability first, then the authorization policy.
/// Declaring no gate gives the permission to nobody outside Development.
/// </remarks>
public class RehearsalOverridesBuilder
{
    readonly RehearsalGatesCollector _gates = new();

    /// <summary>
    /// Adds an availability gate the caller must pass. Every gate added must hold.
    /// </summary>
    /// <param name="gate">The <see cref="RehearsalAvailabilityGate"/>.</param>
    /// <returns>The builder for continuation.</returns>
    /// <remarks>
    /// The availability engine adds <c>AvailableFor&lt;TAudience&gt;()</c>, <c>Available&lt;TBlock&gt;()</c> and
    /// <c>AvailableWhen&lt;TCondition&gt;()</c>, which call this.
    /// </remarks>
    public RehearsalOverridesBuilder Available(RehearsalAvailabilityGate gate)
    {
        _gates.Add(gate);
        return this;
    }

    /// <summary>
    /// Requires the caller to satisfy an authorization policy.
    /// </summary>
    /// <param name="policy">The name of the policy: an ASP.NET Core authorization policy, or an Arc policy on a host without ASP.NET Core.</param>
    /// <returns>The builder for continuation.</returns>
    public RehearsalOverridesBuilder Authorize(string policy)
    {
        _gates.Authorize(policy);
        return this;
    }

    /// <summary>
    /// Builds the gates.
    /// </summary>
    /// <returns>The <see cref="RehearsalGates"/>.</returns>
    internal RehearsalGates Build() => _gates.Build();
}
