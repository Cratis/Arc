// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// The exception that is thrown when a rehearsal is declared with a name that cannot name a rehearsal.
/// </summary>
/// <param name="name">The name that was declared.</param>
public class InvalidRehearsalName(string? name)
    : Exception($"'{name}' cannot name a rehearsal. A name starts with a letter, followed by up to 31 letters, digits or dashes, and is not one of {string.Join(", ", RehearsalName.Reserved)}.");
