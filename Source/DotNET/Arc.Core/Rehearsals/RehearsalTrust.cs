// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines why the rehearsal context of a request was accepted.
/// </summary>
public enum RehearsalTrust
{
    /// <summary>
    /// The request asked for nothing: it runs in production with no overrides.
    /// </summary>
    Default = 0,

    /// <summary>
    /// The AuthProxy forwarded identity proof covers the rehearsal and overrides.
    /// </summary>
    Proof = 1,

    /// <summary>
    /// The host runs in Development, where tooling may select a rehearsal and send overrides directly.
    /// </summary>
    Development = 2,

    /// <summary>
    /// The application's switching policy allowed the caller, on a host reached without AuthProxy.
    /// </summary>
    Policy = 3,

    /// <summary>
    /// The context was set in code for work outside a request, such as a reactor running in a rehearsal.
    /// </summary>
    Scope = 4
}
