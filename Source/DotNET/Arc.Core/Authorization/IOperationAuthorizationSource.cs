// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Defines a source of commands or queries for the <see cref="IAuthorizationManifest"/>.
/// </summary>
internal interface IOperationAuthorizationSource
{
    /// <summary>
    /// Gets the authorization of the operations this source knows.
    /// </summary>
    /// <param name="services">The services of the scope the manifest is built in.</param>
    /// <param name="declarations">The <see cref="AuthorizationDeclarations"/> to resolve declarations with.</param>
    /// <returns>The <see cref="OperationAuthorization"/> of each operation.</returns>
    IEnumerable<OperationAuthorization> OperationsFrom(IServiceProvider services, AuthorizationDeclarations declarations);
}
