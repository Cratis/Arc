// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// The exception that is thrown when a request asks for a rehearsal it is not allowed to run in. The request is refused with 403.
/// </summary>
/// <param name="refusal">Why the rehearsal was refused.</param>
/// <param name="rehearsal">The rehearsal the request asked for.</param>
public sealed class RehearsalNotAllowed(RehearsalRefusal refusal, string? rehearsal)
    : Exception($"The request may not run in the rehearsal '{rehearsal}' ({refusal}).")
{
    /// <summary>
    /// Gets why the rehearsal was refused.
    /// </summary>
    public RehearsalRefusal Refusal { get; } = refusal;

    /// <summary>
    /// Checks whether an exception or one of its nested causes is a refused rehearsal.
    /// </summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns>True if a refused rehearsal is found within sixteen nesting levels.</returns>
    public static bool IsCauseOf(Exception? exception) => IsCauseOf(exception, 16);

    static bool IsCauseOf(Exception? exception, int remaining) => remaining > 0 && exception switch
    {
        RehearsalNotAllowed => true,
        AggregateException aggregate => aggregate.InnerExceptions.Any(inner => IsCauseOf(inner, remaining - 1)),
        { InnerException: { } inner } => IsCauseOf(inner, remaining - 1),
        _ => false
    };
}
