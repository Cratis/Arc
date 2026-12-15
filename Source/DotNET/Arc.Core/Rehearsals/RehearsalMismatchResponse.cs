// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the body of a <c>409</c> answering a request whose expected rehearsal differs from the one it would run in. No handler ran.
/// </summary>
/// <param name="Refusal">Always <c>rehearsal-mismatch</c>.</param>
/// <param name="Effective">The rehearsal the request would have run in: its name, or <c>production</c>.</param>
public record RehearsalMismatchResponse(string Refusal, string Effective);
