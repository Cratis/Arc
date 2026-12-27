// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability;

namespace Cratis.Arc.ProxyGenerator.Specs.AvailabilityManifestFixture;

/// <summary>
/// The Paid availability block.
/// </summary>
public class Paid : AvailabilityBlock
{
    /// <inheritdoc/>
    protected override IReadOnlyList<AvailabilityTerm> Lines => [];
}
