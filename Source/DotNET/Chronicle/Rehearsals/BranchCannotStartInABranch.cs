// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// The exception that is thrown when work running in a branch starts another branch; Chronicle has no branch on a branch.
/// </summary>
/// <param name="name">The <see cref="BranchName"/> of the branch that was to be started.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> of the branch the work runs in.</param>
public class BranchCannotStartInABranch(BranchName name, EventStoreNamespaceName @namespace)
    : Exception($"The branch '{name}' cannot be started from '{@namespace}': work running in a branch cannot start another branch.");
