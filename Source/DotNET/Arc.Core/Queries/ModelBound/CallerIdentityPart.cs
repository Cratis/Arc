// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.ModelBound;

/// <summary>
/// Specifies which part of the authenticated caller's identity a <see cref="CallerIdentityAttribute"/> parameter receives.
/// </summary>
public enum CallerIdentityPart
{
    /// <summary>
    /// The caller's identity id, taken from the <c>sub</c> claim.
    /// </summary>
    Id = 0,

    /// <summary>
    /// The caller's user name, taken from the <c>preferred_username</c> claim, falling back to the principal's identity name.
    /// </summary>
    UserName = 1
}
