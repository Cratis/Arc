// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines how the rehearsal context of a request is resolved from its headers, its forwarded identity proof and the switching policy.
/// </summary>
public interface IRehearsalResolver
{
    /// <summary>
    /// Resolves the rehearsal context of a request. Resolve after authentication: the caller and the proof decide.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The <see cref="RehearsalResolution"/>.</returns>
    ValueTask<RehearsalResolution> Resolve(IHttpRequestContext request);
}
