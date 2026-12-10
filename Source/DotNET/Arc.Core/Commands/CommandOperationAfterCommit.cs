// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Describes what happened to an operation's optional AfterCommit method.
/// </summary>
public enum CommandOperationAfterCommit
{
    /// <summary>The operation declares no AfterCommit method.</summary>
    NotDeclared = 0,

    /// <summary>AfterCommit is declared but was not run because the command did not commit and succeed.</summary>
    Skipped = 1,

    /// <summary>AfterCommit ran and returned successfully.</summary>
    Completed = 2,

    /// <summary>AfterCommit threw. The committed outcome is unchanged.</summary>
    Failed = 3,

    /// <summary>The shared AfterCommit budget expired before this call started.</summary>
    BudgetExpired = 4
}
