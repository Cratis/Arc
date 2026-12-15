// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.ModelBound;

/// <summary>
/// The exception that is thrown when a query needs the caller's identity but there is no authenticated caller. The query is refused as unauthorized.
/// </summary>
/// <param name="query">The query that needs the caller's identity.</param>
/// <param name="parameter">The parameter that would receive it.</param>
public sealed class CallerIdentityUnavailable(FullyQualifiedQueryName query, string parameter)
    : Exception($"The query '{query}' needs the authenticated caller's identity for parameter '{parameter}', but there is none.")
{
    /// <summary>
    /// Checks whether an exception or one of its nested causes is a missing caller identity.
    /// </summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns>True if a missing caller identity is found within sixteen nesting levels.</returns>
    public static bool IsCauseOf(Exception? exception) => IsCauseOf(exception, 16);

    static bool IsCauseOf(Exception? exception, int remaining) => remaining > 0 && exception switch
    {
        CallerIdentityUnavailable => true,
        AggregateException aggregate => aggregate.InnerExceptions.Any(inner => IsCauseOf(inner, remaining - 1)),
        { InnerException: { } inner } => IsCauseOf(inner, remaining - 1),
        _ => false
    };
}
