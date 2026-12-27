// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Reports an unauthenticated refusal by Arc's authorization baseline once per target.
/// </summary>
/// <param name="options">The configured Arc options.</param>
/// <param name="logger">The logger.</param>
[IgnoreConvention]
internal sealed class UndeclaredAuthorizationWarnings(IOptions<ArcOptions> options, ILogger<UndeclaredAuthorizationWarnings> logger)
{
    readonly ConcurrentDictionary<MemberInfo, bool> _refused = new();

    /// <summary>
    /// Reports a refusal if Arc's baseline applies to the undeclared target.
    /// </summary>
    /// <param name="services">The service provider holding the warnings.</param>
    /// <param name="target">The refused command type, query method or read model type.</param>
    internal static void WarnWhenRefused(IServiceProvider services, MemberInfo target)
    {
        try
        {
            services.GetService<UndeclaredAuthorizationWarnings>()?.ReportRefusal(target);
        }
        catch
        {
            // A diagnostic must not change the outcome of an execution.
        }
    }

    void ReportRefusal(MemberInfo target)
    {
        if (RequireAuthenticationByDefaultEvaluator.AppliesTo(options.Value, target) && _refused.TryAdd(target, true))
        {
            logger.UndeclaredTargetRefused(target is Type type ? type.FullName ?? type.Name : $"{target.DeclaringType?.FullName}.{target.Name}");
        }
    }
}
