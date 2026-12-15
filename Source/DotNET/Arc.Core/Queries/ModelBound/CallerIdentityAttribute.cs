// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.ModelBound;

/// <summary>
/// Marks a model-bound query parameter as filled from the authenticated caller's identity instead of the request.
/// </summary>
/// <remarks>
/// The parameter is never bound from the request, is not a query argument and is not part of the generated client.
/// The query is refused as unauthorized, before it runs, when there is no authenticated caller or the requested
/// part of the identity is empty. The parameter must be a <see cref="string"/>, <see cref="Identity.IdentityId"/>
/// (for <see cref="CallerIdentityPart.Id"/>) or <see cref="Identity.IdentityUserName"/> (for <see cref="CallerIdentityPart.UserName"/>).
/// </remarks>
/// <param name="part">The part of the caller's identity to provide.</param>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class CallerIdentityAttribute(CallerIdentityPart part) : Attribute
{
    /// <summary>
    /// Gets the part of the caller's identity to provide.
    /// </summary>
    public CallerIdentityPart Part { get; } = part;
}
