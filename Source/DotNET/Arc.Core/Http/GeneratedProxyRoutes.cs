// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using Cratis.Arc.EndpointGroups;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Http;

/// <summary>
/// Represents the route settings the TypeScript proxies of an assembly were generated with, and compares them with the host's.
/// </summary>
/// <remarks>
/// The Arc build writes the settings as assembly metadata for a project that generates proxies. An assembly without
/// them generates no proxies, or was built by an older Arc, and is not reported.
/// </remarks>
/// <param name="AssemblyName">The name of the assembly the proxies are generated from.</param>
/// <param name="EndpointGroup">The endpoint group the proxies are generated for, or <see langword="null"/> for the default group.</param>
/// <param name="RoutePrefix">The route prefix in the proxies.</param>
/// <param name="SegmentsToSkip">The number of leading namespace segments left out of the routes.</param>
/// <param name="SkipCommandName">Whether command names are left out of the routes.</param>
/// <param name="SkipQueryName">Whether query names are left out of the routes.</param>
internal sealed record GeneratedProxyRoutes(
    string AssemblyName,
    string? EndpointGroup,
    string RoutePrefix,
    int SegmentsToSkip,
    bool SkipCommandName,
    bool SkipQueryName)
{
    const string KeyPrefix = "Cratis.Arc.Proxies.";
    const string EndpointGroupKey = $"{KeyPrefix}EndpointGroup";
    const string RoutePrefixKey = $"{KeyPrefix}ApiPrefix";
    const string SegmentsToSkipKey = $"{KeyPrefix}SegmentsToSkip";
    const string SkipCommandNameKey = $"{KeyPrefix}SkipCommandNameInRoute";
    const string SkipQueryNameKey = $"{KeyPrefix}SkipQueryNameInRoute";

    /// <summary>
    /// Reads the settings from an assembly.
    /// </summary>
    /// <param name="assembly">The assembly to read from.</param>
    /// <returns>The settings, or <see langword="null"/> when the assembly does not declare them.</returns>
    internal static GeneratedProxyRoutes? From(Assembly assembly)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (metadata.Key?.StartsWith(KeyPrefix, StringComparison.Ordinal) == true)
            {
                values[metadata.Key] = metadata.Value ?? string.Empty;
            }
        }

        if (!values.TryGetValue(RoutePrefixKey, out var routePrefix) ||
            !int.TryParse(values.GetValueOrDefault(SegmentsToSkipKey), NumberStyles.Integer, CultureInfo.InvariantCulture, out var segmentsToSkip))
        {
            return null;
        }

        return new(
            assembly.GetName().Name ?? string.Empty,
            values.GetValueOrDefault(EndpointGroupKey),
            routePrefix,
            segmentsToSkip,
            IsTrue(values.GetValueOrDefault(SkipCommandNameKey)),
            IsTrue(values.GetValueOrDefault(SkipQueryNameKey)));
    }

    /// <summary>
    /// Logs a warning for every route setting that makes generated command proxies call another URL than the host maps.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="options">The host's options.</param>
    /// <param name="mapped">The mapped commands that follow the route convention.</param>
    internal static void WarnAboutCommands(IServiceProvider services, ArcOptions options, IReadOnlyCollection<MappedEndpoint> mapped) =>
        Warn(services, options, mapped, "Command", static (routes, apis) => new(
            routes.SkipCommandName != apis.IncludeCommandNameInRoute,
            "CratisProxiesSkipCommandNameInRoute",
            TextOf(routes.SkipCommandName),
            nameof(ApiEndpointOptions.IncludeCommandNameInRoute),
            TextOf(apis.IncludeCommandNameInRoute)));

    /// <summary>
    /// Logs a warning for every route setting that makes generated query proxies call another URL than the host maps.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="options">The host's options.</param>
    /// <param name="mapped">The mapped queries that follow the route convention.</param>
    internal static void WarnAboutQueries(IServiceProvider services, ArcOptions options, IReadOnlyCollection<MappedEndpoint> mapped) =>
        Warn(services, options, mapped, "Query", static (routes, apis) => new(
            routes.SkipQueryName != apis.IncludeQueryNameInRoute,
            "CratisProxiesSkipQueryNameInRoute",
            TextOf(routes.SkipQueryName),
            nameof(ApiEndpointOptions.IncludeQueryNameInRoute),
            TextOf(apis.IncludeQueryNameInRoute)));

    static void Warn(
        IServiceProvider services,
        ArcOptions options,
        IReadOnlyCollection<MappedEndpoint> mapped,
        string kind,
        Func<GeneratedProxyRoutes, ApiEndpointOptions, SettingPair> compareName)
    {
        if (mapped.Count == 0 || services.GetService<ILoggerFactory>()?.CreateLogger(typeof(GeneratedProxyRoutes).FullName!) is not { } logger)
        {
            return;
        }

        var assemblies = mapped.Select(_ => _.Assembly).Append(Assembly.GetEntryAssembly()).OfType<Assembly>().Distinct();
        foreach (var routes in assemblies.Select(From).OfType<GeneratedProxyRoutes>().Where(routes => mapped.Any(_ => _.EndpointGroup == routes.EndpointGroup)))
        {
            foreach (var setting in routes.Compare(options, compareName).Where(_ => !_.Matches))
            {
                logger.ProxyRouteSettingDiffers(kind, routes.AssemblyName, setting.Property, setting.Generated, setting.Option, setting.Hosted);
            }
        }
    }

    static string TextOf(bool value) => value ? "true" : "false";

    static bool IsTrue(string? value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    IEnumerable<SettingPair> Compare(ArcOptions options, Func<GeneratedProxyRoutes, ApiEndpointOptions, SettingPair> compareName)
    {
        var apis = options.GeneratedApis;
        var hostedPrefix = options.EndpointGroups.RoutePrefixFor(EndpointGroup, apis.RoutePrefix);
        var prefixOption = EndpointGroup is not null && options.EndpointGroups.RoutePrefixes.ContainsKey(EndpointGroup)
            ? $"{nameof(ArcOptions.EndpointGroups)}:{nameof(EndpointGroupsOptions.RoutePrefixes)}:{EndpointGroup}"
            : $"{nameof(ArcOptions.GeneratedApis)}:{nameof(ApiEndpointOptions.RoutePrefix)}";

        // The host trims slashes from its prefix; the generator writes its prefix into the route unchanged.
        yield return new(
            string.Equals(RoutePrefix, hostedPrefix.Trim('/'), StringComparison.OrdinalIgnoreCase),
            "CratisProxiesApiPrefix",
            RoutePrefix,
            prefixOption,
            hostedPrefix);
        yield return new(
            SegmentsToSkip == apis.SegmentsToSkipForRoute,
            "CratisProxiesSegmentsToSkip",
            SegmentsToSkip.ToString(CultureInfo.InvariantCulture),
            $"{nameof(ArcOptions.GeneratedApis)}:{nameof(ApiEndpointOptions.SegmentsToSkipForRoute)}",
            apis.SegmentsToSkipForRoute.ToString(CultureInfo.InvariantCulture));

        var name = compareName(this, apis);
        yield return name with { Option = $"{nameof(ArcOptions.GeneratedApis)}:{name.Option}" };
    }

    /// <summary>
    /// Represents an endpoint the host mapped by the route convention.
    /// </summary>
    /// <param name="Assembly">The assembly that declares the command or query, if known.</param>
    /// <param name="EndpointGroup">The endpoint group, or <see langword="null"/> for the default group.</param>
    internal readonly record struct MappedEndpoint(Assembly? Assembly, string? EndpointGroup);

    sealed record SettingPair(bool Matches, string Property, string Generated, string Option, string Hosted);
}
