// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// A command recording a greeting.
/// </summary>
/// <param name="Id">The event source the greeting is recorded for.</param>
/// <param name="Text">The greeting.</param>
[Command, AllowAnonymous]
public record RecordGreeting(EventSourceId Id, string Text)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <returns>The <see cref="GreetingRecorded"/> event.</returns>
    public GreetingRecorded Handle() => new(Text);
}
