// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// The exception that is thrown when two rehearsals are declared with the same name, compared without regard to case.
/// </summary>
/// <param name="name">The name declared twice.</param>
public class DuplicateRehearsal(RehearsalName name)
    : Exception($"The rehearsal '{name}' is declared more than once. Rehearsal names are unique without regard to case.");
