// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Model;

/// <summary>
/// The conditions under which a capture appends an event.
/// </summary>
public enum CaptureConditionKind
{
    /// <summary>The key was not captured before.</summary>
    Added = 0,

    /// <summary>The key was captured before and a field changed.</summary>
    Changed = 1,

    /// <summary>The key was captured before and a field moved from one value to another.</summary>
    Transition = 2
}
