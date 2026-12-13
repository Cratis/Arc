// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Collects the <see cref="RehearsalGates"/> the rehearsal builders declare.
/// </summary>
internal sealed class RehearsalGatesCollector
{
    readonly List<RehearsalAvailabilityGate> _availability = [];
    string? _policy;

    /// <summary>
    /// Adds an availability gate.
    /// </summary>
    /// <param name="gate">The <see cref="RehearsalAvailabilityGate"/>.</param>
    internal void Add(RehearsalAvailabilityGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        _availability.Add(gate);
    }

    /// <summary>
    /// Sets the authorization policy.
    /// </summary>
    /// <param name="policy">The name of the policy.</param>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    internal void Authorize(string policy)
    {
        if (string.IsNullOrWhiteSpace(policy))
        {
            throw new ArgumentException("An authorization policy needs a name.", nameof(policy));
        }

        _policy = policy.Trim();
    }

    /// <summary>
    /// Builds the gates.
    /// </summary>
    /// <returns>The <see cref="RehearsalGates"/>.</returns>
    internal RehearsalGates Build() => _availability.Count == 0 && _policy is null ? RehearsalGates.None : new([.. _availability], _policy);
}
