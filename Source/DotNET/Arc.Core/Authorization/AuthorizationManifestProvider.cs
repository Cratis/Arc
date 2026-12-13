// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents an implementation of <see cref="IAuthorizationManifest"/> that builds the manifest once, on first use.
/// </summary>
/// <param name="scopeFactory">Creates the scope the operations are resolved in.</param>
/// <param name="registrations">The roles declared through <see cref="ArcAuthorizationBuilder"/>.</param>
/// <param name="assemblies">Gets the assemblies to read <see cref="DeclareRoleAttribute"/> from.</param>
internal sealed class AuthorizationManifestProvider(
    IServiceScopeFactory scopeFactory,
    IEnumerable<RoleDeclarationRegistration> registrations,
    Func<IEnumerable<Assembly>> assemblies) : IAuthorizationManifest
{
    readonly object _lock = new();
    AuthorizationManifest? _current;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthorizationManifestProvider"/> class, reading role declarations from
    /// the entry assembly and the assemblies Arc discovers types in.
    /// </summary>
    /// <param name="scopeFactory">Creates the scope the operations are resolved in.</param>
    /// <param name="registrations">The roles declared through <see cref="ArcAuthorizationBuilder"/>.</param>
    public AuthorizationManifestProvider(IServiceScopeFactory scopeFactory, IEnumerable<RoleDeclarationRegistration> registrations)
        : this(scopeFactory, registrations, DiscoveredAssemblies)
    {
    }

    /// <inheritdoc/>
    public AuthorizationManifest Current
    {
        get
        {
            if (_current is not null)
            {
                return _current;
            }

            lock (_lock)
            {
                return _current ??= Build();
            }
        }
    }

    static IEnumerable<Assembly> DiscoveredAssemblies()
    {
        var discovered = Internals.TypesOrDefault?.All.Select(type => type.Assembly) ?? [];
        return Assembly.GetEntryAssembly() is { } entry ? discovered.Append(entry) : discovered;
    }

    AuthorizationManifest Build()
    {
        using var scope = scopeFactory.CreateScope();
        var declarations = scope.ServiceProvider.GetRequiredService<AuthorizationDeclarations>();
        var operations = scope.ServiceProvider.GetServices<IOperationAuthorizationSource>()
            .SelectMany(source => source.OperationsFrom(scope.ServiceProvider, declarations))
            .ToArray();

        var declared = assemblies()
            .Distinct()
            .OrderBy(assembly => assembly.FullName, StringComparer.Ordinal)
            .SelectMany(assembly => assembly.GetCustomAttributes<DeclareRoleAttribute>())
            .Select(attribute => attribute.ToDeclaration())
            .Concat(registrations.Select(registration => registration.Declaration));

        return AuthorizationManifestComposition.Compose(declared, operations);
    }
}
