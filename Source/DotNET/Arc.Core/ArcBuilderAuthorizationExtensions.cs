// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;

namespace Cratis.Arc;

/// <summary>
/// Extends <see cref="IArcBuilder"/> with its authorization part.
/// </summary>
public static class ArcBuilderAuthorizationExtensions
{
    extension(IArcBuilder builder)
    {
        /// <summary>
        /// Gets the <see cref="ArcAuthorizationBuilder"/> for declaring the application's roles.
        /// </summary>
        /// <example>
        /// <code>
        /// builder.AddCratisArc(configureBuilder: arc => arc.Authorization.DeclareRole(new("Maintainer", "Runs the workspace")));
        /// </code>
        /// </example>
        public ArcAuthorizationBuilder Authorization => new(builder.Services);
    }
}
