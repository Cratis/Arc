// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Warns about commands and queries that are open only because nobody declared otherwise, while <see cref="ArcOptions.RequireAuthenticationByDefault"/> is unset.
/// </summary>
/// <remarks>
/// It only reports: it never takes part in a verdict, and a missing or failing logger never fails the host or an execution.
/// </remarks>
/// <param name="options">The configured Arc options.</param>
/// <param name="logger">The logger.</param>
[IgnoreConvention]
internal sealed class UndeclaredAuthorizationWarnings(IOptions<ArcOptions> options, ILogger<UndeclaredAuthorizationWarnings> logger)
{
    /// <summary>
    /// The number of undeclared targets the startup warning names.
    /// </summary>
    internal const int MaximumNames = 20;

    readonly ConcurrentDictionary<MemberInfo, bool> _executed = new();

    /// <summary>
    /// Checks whether a target has neither an explicit declaration nor baseline requirements.
    /// </summary>
    /// <param name="declaration">The effective declaration.</param>
    /// <returns>True when nothing decides who may use the target.</returns>
    internal static bool IsUndeclared(AuthorizationDeclaration declaration) => !declaration.IsExplicit && declaration.Requirements.Count == 0;

    /// <summary>
    /// Logs one warning naming the undeclared targets of the catalog.
    /// </summary>
    /// <param name="services">The service provider holding the warnings.</param>
    /// <param name="catalog">Every discovered command and query with its effective declaration.</param>
    internal static void WarnAtStartup(IServiceProvider services, IEnumerable<(string Name, MemberInfo Target, AuthorizationDeclaration Declaration)> catalog)
    {
        try
        {
            services.GetService<UndeclaredAuthorizationWarnings>()?.ReportCatalog(catalog);
        }
        catch
        {
            // A diagnostic must not prevent the host from starting.
        }
    }

    /// <summary>
    /// Logs one warning per target when an undeclared target runs without an authenticated caller.
    /// </summary>
    /// <param name="services">The service provider holding the warnings.</param>
    /// <param name="target">The authorized command type, query method or read model type.</param>
    /// <param name="principal">The principal it runs with.</param>
    internal static void WarnWhenUnauthenticated(IServiceProvider services, MemberInfo target, ClaimsPrincipal? principal)
    {
        try
        {
            if (principal?.Identity?.IsAuthenticated != true)
            {
                services.GetService<UndeclaredAuthorizationWarnings>()?.ReportExecution(target);
            }
        }
        catch
        {
            // A diagnostic must not change the outcome of an execution.
        }
    }

    void ReportCatalog(IEnumerable<(string Name, MemberInfo Target, AuthorizationDeclaration Declaration)> catalog)
    {
        if (options.Value.RequireAuthenticationByDefault is not null)
        {
            return;
        }

        var names = catalog
            .Where(entry => IsUndeclared(entry.Declaration) && !ExemptFromAuthenticationByDefaultAttribute.AppliesTo(entry.Target))
            .Select(entry => entry.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (names.Length == 0)
        {
            return;
        }

        var listed = string.Join(", ", names.Take(MaximumNames));
        logger.UndeclaredTargets(names.Length, names.Length > MaximumNames ? $"{listed} and {names.Length - MaximumNames} more" : listed);
    }

    void ReportExecution(MemberInfo target)
    {
        if (options.Value.RequireAuthenticationByDefault is not null ||
            _executed.ContainsKey(target) ||
            !_executed.TryAdd(target, true) ||
            ExemptFromAuthenticationByDefaultAttribute.AppliesTo(target))
        {
            return;
        }

        logger.UndeclaredTargetExecuted(target is Type type ? type.FullName ?? type.Name : $"{target.DeclaringType?.FullName}.{target.Name}");
    }
}
