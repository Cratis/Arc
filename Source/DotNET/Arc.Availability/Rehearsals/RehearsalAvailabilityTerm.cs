// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Availability.Rehearsals;

/// <summary>
/// Represents a <see cref="RehearsalAvailabilityGate"/> declared with the availability engine: the term of an availability gate.
/// </summary>
/// <param name="Term">The <see cref="AvailabilityTerm"/>, as an <c>[AvailableFor]</c>, <c>[Available]</c> or <c>[AvailableWhen]</c> attribute would declare it.</param>
public sealed record RehearsalAvailabilityTerm(AvailabilityTerm Term) : RehearsalAvailabilityGate;
