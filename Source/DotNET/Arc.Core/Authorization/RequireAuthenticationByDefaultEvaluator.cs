// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Requires an authenticated caller for undeclared commands and queries when <see cref="ArcOptions.RequireAuthenticationByDefault"/> is <see langword="true"/>.
/// </summary>
/// <remarks>
/// Discovered by convention together with the application's own <see cref="IFallbackAuthorizationEvaluator"/> implementations; all their
/// requirements must pass. The type is public so a host that runs its own commands without a caller can exclude it from the evaluators it uses for them.
/// </remarks>
/// <param name="options">The configured Arc options.</param>
public class RequireAuthenticationByDefaultEvaluator(IOptions<ArcOptions> options) : IFallbackAuthorizationEvaluator
{
    /// <inheritdoc/>
    public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(Type type) => RequirementsFor(type);

    /// <inheritdoc/>
    public IEnumerable<AuthorizationRequirement> GetAuthorizationRequirements(MethodInfo method) => RequirementsFor(method);

    /// <summary>
    /// Determines whether Arc's baseline applies to a target without an explicit authorization declaration.
    /// </summary>
    /// <param name="options">The configured Arc options.</param>
    /// <param name="target">The target to check.</param>
    /// <returns>Whether the target requires authentication under Arc's baseline.</returns>
    internal static bool AppliesTo(ArcOptions options, MemberInfo target) =>
        options.RequireAuthenticationByDefault && !ExemptFromAuthenticationByDefaultAttribute.AppliesTo(target);

    AuthorizationRequirement[] RequirementsFor(MemberInfo target) =>
        AppliesTo(options.Value, target) ? [AuthorizationRequirement.FromRoles(null)] : [];
}
