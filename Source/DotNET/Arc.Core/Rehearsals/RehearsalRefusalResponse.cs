// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the body of a <c>403</c> answering a request whose rehearsal was refused.
/// </summary>
/// <param name="Refusal">Why it was refused: <c>not-available</c>, <c>forbidden</c>, <c>switching-not-allowed</c>, <c>undeclared</c> or <c>not-proven</c>.</param>
public record RehearsalRefusalResponse(string Refusal);
