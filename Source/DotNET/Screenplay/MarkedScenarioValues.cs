// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Decides how generation handles scenarios that state personal or secret data.
/// </summary>
public enum MarkedScenarioValues
{
    /// <summary>Leave out the whole scenario when it states a marked value.</summary>
    LeaveOut = 0,

    /// <summary>Keep marked values when the scenario can otherwise be stated faithfully.</summary>
    Keep = 1
}
