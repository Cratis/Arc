// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;

/// <summary>
/// Runs an action once, right after an observation's re-query has read its rows. Lets a spec commit a change after
/// a snapshot was read but before the observation is ready for the next notification, without sleeping.
/// </summary>
public class CommitAfterFirstReadInterceptor : DbCommandInterceptor
{
    Action? _action;

    /// <summary>
    /// Arms the interceptor with the action to run after the next matching read.
    /// </summary>
    /// <param name="action">The action to run.</param>
    public void Arm(Action action) => Volatile.Write(ref _action, action);

    /// <inheritdoc/>
    public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
    {
        // The read is complete here and its locks are released, so the action can write without blocking on the reader.
        if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) &&
            command.CommandText.Contains("TestEntities", StringComparison.Ordinal) &&
            !command.CommandText.Contains("COUNT(", StringComparison.OrdinalIgnoreCase))
        {
            Interlocked.Exchange(ref _action, null)?.Invoke();
        }

        return result;
    }
}
