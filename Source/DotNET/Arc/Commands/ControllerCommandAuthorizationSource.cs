// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Cratis.Arc.Commands;

/// <summary>
/// Provides the authorization of controller-based commands for the <see cref="IAuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// A controller-based command is named by its controller's full name and its action, the way controller-based queries are.
/// </remarks>
internal sealed class ControllerCommandAuthorizationSource : IOperationAuthorizationSource
{
    /// <inheritdoc/>
    public IEnumerable<OperationAuthorization> OperationsFrom(IServiceProvider services, AuthorizationDeclarations declarations) =>
        (services.GetService<IActionDescriptorCollectionProvider>()?.ActionDescriptors.Items ?? [])
            .OfType<ControllerActionDescriptor>()
            .Where(action => action.MethodInfo.IsCommand())
            .Select(action => AuthorizationManifestComposition.OperationFrom(
                OperationAuthorization.CommandKind,
                $"{action.ControllerTypeInfo.FullName}.{action.MethodInfo.Name}",
                ControllerAuthorizationDeclaration.DescribeCommand(declarations, action.MethodInfo, action.ControllerTypeInfo.AsType())))
            .ToArray();
}
