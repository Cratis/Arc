// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Defines why availability overrides could not be decoded. Overrides that cannot be decoded are dropped, never failing the request.
/// </summary>
public enum OverrideDecodeFailure
{
    /// <summary>
    /// The value is not <c>v1.&lt;manifestVersion&gt;.&lt;base64url bits&gt;</c>, or the bits do not fit the entries.
    /// </summary>
    Malformed = 0,

    /// <summary>
    /// The value is encoded with a version of the encoding that is not supported.
    /// </summary>
    UnsupportedEncoding = 1,

    /// <summary>
    /// The value is encoded against another manifest version than the application's.
    /// </summary>
    ManifestVersionMismatch = 2,

    /// <summary>
    /// An entry uses the reserved bits <c>11</c>.
    /// </summary>
    UnassignedSwitchValue = 3
}
