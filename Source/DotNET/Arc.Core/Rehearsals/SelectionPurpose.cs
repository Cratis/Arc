// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines why AuthProxy asks what a caller may select.
/// </summary>
public enum SelectionPurpose
{
    /// <summary>
    /// The caller is selecting a rehearsal now. Confirmed and refused selections are audited.
    /// </summary>
    Select = 0,

    /// <summary>
    /// AuthProxy checks that an earlier selection still holds. Only refusals are audited.
    /// </summary>
    Revalidate = 1
}
