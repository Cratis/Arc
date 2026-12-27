// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Http;

/// <summary>Exposes the host authentication failures applicable to an operation.</summary>
internal interface ICheckRejectedCredential
{
    /// <summary>Checks for a presented credential rejected by a scheme applicable to the operation.</summary>
    /// <param name="target">The operation whose authentication schemes are relevant.</param>
    /// <param name="hostPolicyOnly">Whether only the host's policy requires authorization.</param>
    /// <param name="cancellationToken">The cancellation token for the check.</param>
    /// <returns>Whether an applicable scheme rejected a credential.</returns>
    Task<bool> HasRejectedCredential(MemberInfo target, bool hostPolicyOnly, CancellationToken cancellationToken);
}
