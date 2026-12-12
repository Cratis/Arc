// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// The forms an argument of a published public event takes, which are the only forms Stage renders that are recovered.
/// </summary>
public enum PublicationValueKind
{
    /// <summary>
    /// A property of the event being published from, written <c>@event.Property</c>.
    /// </summary>
    EventProperty = 0,

    /// <summary>
    /// A text constant, either a string literal or a concept over text wrapping one.
    /// </summary>
    Text = 1,

    /// <summary>
    /// The value of the last public fact for a property nothing maps, written <c>previous?.Property</c>.
    /// </summary>
    Previous = 2
}
