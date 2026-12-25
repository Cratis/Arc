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

    AuthorizationRequirement[] RequirementsFor(MemberInfo target) =>
        options.Value.RequireAuthenticationByDefault == true && !ExemptFromAuthenticationByDefaultAttribute.AppliesTo(target)
            ? [AuthorizationRequirement.FromRoles(null)]
            : [];
}
