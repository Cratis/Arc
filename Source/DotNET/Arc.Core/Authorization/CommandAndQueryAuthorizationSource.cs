// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Provides the authorization of the discovered command handlers and query performers, model-bound and controller-based
/// queries alike, for the <see cref="IAuthorizationManifest"/>.
/// </summary>
internal sealed class CommandAndQueryAuthorizationSource : IOperationAuthorizationSource
{
    /// <inheritdoc/>
    public IEnumerable<OperationAuthorization> OperationsFrom(IServiceProvider services, AuthorizationDeclarations declarations)
    {
        var operations = new List<OperationAuthorization>();
        foreach (var handler in services.GetService<ICommandHandlerProviders>()?.Handlers ?? [])
        {
            operations.Add(AuthorizationManifestComposition.OperationFrom(
                OperationAuthorization.CommandKind,
                handler.CommandType.FullName ?? handler.CommandType.Name,
                declarations.For(handler.CommandType)));
        }

        foreach (var performer in services.GetService<IQueryPerformerProviders>()?.Performers ?? [])
        {
            var declaration = QueryAuthorizationTarget.For(performer, declarations) switch
            {
                MethodInfo method => declarations.For(method),
                Type type => declarations.For(type),
                var target => throw new InvalidAuthorizationConfiguration($"Unsupported authorization target '{target}'.")
            };
            operations.Add(AuthorizationManifestComposition.OperationFrom(OperationAuthorization.QueryKind, performer.FullyQualifiedName.Value, declaration));
        }

        return operations;
    }
}
