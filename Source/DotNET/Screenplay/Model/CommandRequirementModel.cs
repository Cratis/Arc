// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>Represents a recovered command acceptance condition.</summary>
/// <param name="Condition">The condition that must hold.</param>
/// <param name="Message">The literal rejection message.</param>
public record CommandRequirementModel(ConditionModel Condition, string Message)
{
    /// <summary>Gets whether the requirement was proven from an unconditional command validator registration.</summary>
    internal bool FromValidator { get; init; }

    /// <summary>Gets whether the requirement was proven from a Stage-rendered protected read guard.</summary>
    internal bool FromRenderedReadGuard { get; init; }
}
