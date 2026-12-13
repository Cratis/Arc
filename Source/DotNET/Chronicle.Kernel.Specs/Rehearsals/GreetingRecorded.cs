// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// A greeting was recorded.
/// </summary>
/// <param name="Text">The greeting.</param>
[EventType]
public record GreetingRecorded(string Text);
