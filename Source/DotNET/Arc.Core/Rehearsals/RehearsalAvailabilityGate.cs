// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents an availability gate deciding whom a rehearsal, or its availability overrides, are available for.
/// </summary>
/// <remarks>
/// The availability engine declares and evaluates the gates: with it, use <c>AvailableFor&lt;TAudience&gt;()</c>,
/// <c>Available&lt;TBlock&gt;()</c> or <c>AvailableWhen&lt;TCondition&gt;()</c> on the rehearsal builder. A gate the
/// registered <see cref="IRehearsalAvailability"/> does not recognize is never satisfied.
/// </remarks>
public abstract record RehearsalAvailabilityGate;
