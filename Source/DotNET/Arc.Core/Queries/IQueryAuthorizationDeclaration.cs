// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;

namespace Cratis.Arc.Queries;

/// <summary>
/// Exposes a query performer's authorization declaration for the manifest.
/// </summary>
internal interface IQueryAuthorizationDeclaration
{
    /// <summary>
    /// Describes authorization on the query, without evaluating a caller's access.
    /// </summary>
    /// <param name="declarations">The Arc declaration resolver.</param>
    /// <returns>The query's authorization declaration.</returns>
    AuthorizationDeclaration DescribeAuthorization(AuthorizationDeclarations declarations);
}
