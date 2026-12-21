// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using Cratis.Arc.Commands;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Http;

/// <summary>
/// Provides shared helpers for building endpoint routes and mapping result status codes.
/// </summary>
public static class EndpointRouteHelper
{
    /// <summary>
    /// Selects a command status, preserving built-in failures ahead of an exception response mapping.
    /// </summary>
    /// <param name="result">The command result.</param>
    /// <returns>The HTTP status.</returns>
    public static HttpStatusCode GetStatusCode(CommandResult result) =>
        ExceptionResponseMapping.ResponseFor(result)?.StatusCode ?? GetStatusCode(result.IsSuccess, result.IsAuthorized, result.IsValid, isRetryable: result.IsRetryable);

    /// <summary>
    /// Selects a query status, preserving built-in failures ahead of an exception response mapping.
    /// </summary>
    /// <param name="result">The query result.</param>
    /// <returns>The HTTP status.</returns>
    public static HttpStatusCode GetStatusCode(QueryResult result) =>
        ExceptionResponseMapping.ResponseFor(result)?.StatusCode ?? GetStatusCode(result.IsSuccess, result.IsAuthorized, result.IsValid, result.IsReady, result.IsRetryable);

    /// <summary>
    /// Builds a sanitized route URL from the given endpoint location and options.
    /// </summary>
    /// <param name="options">The <see cref="ApiEndpointOptions"/>.</param>
    /// <param name="location">The namespace segments for the endpoint.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <param name="endpointName">The name of the endpoint (command type name or query name).</param>
    /// <param name="includeNameInRoute">Whether to include the endpoint name as the last route segment.</param>
    /// <returns>A sanitized, kebab-cased, lowercase route URL.</returns>
#pragma warning disable CA1055 // URI-like return values should not be strings
    public static string BuildRouteUrl(
        ApiEndpointOptions options,
        IEnumerable<string> location,
        int segmentsToSkip,
        string endpointName,
        bool includeNameInRoute) => BuildRouteUrl(options.RoutePrefix, location, segmentsToSkip, endpointName, includeNameInRoute);
#pragma warning restore CA1055 // URI-like return values should not be strings

    /// <summary>
    /// Builds a sanitized route URL with an explicit route prefix.
    /// </summary>
    /// <param name="routePrefix">The route prefix.</param>
    /// <param name="location">The namespace segments for the endpoint.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <param name="endpointName">The name of the endpoint (command type name or query name).</param>
    /// <param name="includeNameInRoute">Whether to include the endpoint name as the last route segment.</param>
    /// <returns>A sanitized, kebab-cased, lowercase route URL.</returns>
#pragma warning disable CA1055 // URI-like return values should not be strings
    public static string BuildRouteUrl(
        string routePrefix,
        IEnumerable<string> location,
        int segmentsToSkip,
        string endpointName,
        bool includeNameInRoute)
    {
        var prefix = routePrefix.Trim('/');
        var segments = location.Skip(segmentsToSkip).Select(segment => segment.ToKebabCase());
        var baseUrl = $"/{prefix}/{string.Join('/', segments)}";

        var typeName = includeNameInRoute ? endpointName : string.Empty;
        var url = includeNameInRoute ? $"{baseUrl}/{typeName.ToKebabCase()}" : baseUrl;

        return url.ToLowerInvariant().SanitizeUrl();
    }
#pragma warning restore CA1055 // URI-like return values should not be strings

    /// <summary>
    /// Determines whether the endpoint name should be included in the route,
    /// based on the configured option and whether there are conflicting endpoints in the same namespace.
    /// </summary>
    /// <typeparam name="T">The type of endpoint descriptor (command handler, query performer, etc.).</typeparam>
    /// <param name="includeNameOption">The configured option for including the name (e.g. <see cref="ApiEndpointOptions.IncludeCommandNameInRoute"/>).</param>
    /// <param name="location">The namespace segments for the endpoint.</param>
    /// <param name="endpointsByNamespace">The endpoints grouped by namespace key.</param>
    /// <returns>True if the endpoint name should be included in the route.</returns>
    public static bool ShouldIncludeNameInRoute<T>(
        bool includeNameOption,
        IEnumerable<string> location,
        IReadOnlyDictionary<string, List<T>> endpointsByNamespace)
    {
        var namespaceKey = string.Join('.', location);
        var hasConflict = endpointsByNamespace.TryGetValue(namespaceKey, out var endpointsInNamespace) && endpointsInNamespace.Count > 1;
        return includeNameOption || hasConflict;
    }

    /// <summary>
    /// Groups endpoint descriptors by their namespace key (location segments joined by '.').
    /// </summary>
    /// <typeparam name="T">The type of endpoint descriptor.</typeparam>
    /// <param name="endpoints">The endpoints to group.</param>
    /// <param name="locationSelector">A function to get the location segments from an endpoint.</param>
    /// <param name="segmentsToSkip">The number of leading namespace segments to skip.</param>
    /// <returns>A dictionary mapping namespace keys to lists of endpoints.</returns>
    public static IReadOnlyDictionary<string, List<T>> GroupByNamespace<T>(
        IEnumerable<T> endpoints,
        Func<T, IEnumerable<string>> locationSelector,
        int segmentsToSkip)
    {
        return endpoints
            .GroupBy(e => string.Join('.', locationSelector(e).Skip(segmentsToSkip)))
            .ToDictionary(g => g.Key, g => g.ToList());
    }

    /// <summary>
    /// Determines the HTTP status code for a result that has success, authorization, validation, and readiness state.
    /// </summary>
    /// <param name="isSuccess">Whether the operation succeeded.</param>
    /// <param name="isAuthorized">Whether the operation was authorized.</param>
    /// <param name="isValid">Whether the input was valid.</param>
    /// <param name="isReady">Whether the result is ready; defaults to <see langword="true"/> for results that have no readiness concept (for example command results).</param>
    /// <param name="isRetryable">Whether a failure is temporary and can succeed when retried; maps to <c>503 Service Unavailable</c>.</param>
    /// <returns>The appropriate <see cref="HttpStatusCode"/>.</returns>
    /// <remarks>
    /// A not-ready result (an observable query that has not yet produced its first result) maps to <c>202 Accepted</c>
    /// rather than a server error. Not-ready and error are mutually exclusive by construction — a not-ready result
    /// carries no exception — so mapping readiness before the error fall-through cannot hide a genuine failure.
    /// </remarks>
    public static HttpStatusCode GetStatusCode(bool isSuccess, bool isAuthorized, bool isValid, bool isReady = true, bool isRetryable = false)
    {
        return (isSuccess, isAuthorized, isValid, isReady, isRetryable) switch
        {
            (true, _, _, _, _) => HttpStatusCode.OK,
            (_, false, _, _, _) => HttpStatusCode.Forbidden,
            (_, _, false, _, _) => HttpStatusCode.BadRequest,
            (_, _, _, false, _) => HttpStatusCode.Accepted,
            (_, _, _, _, true) => HttpStatusCode.ServiceUnavailable,
            _ => HttpStatusCode.InternalServerError
        };
    }

    /// <summary>
    /// Formats a command's retry delay as an HTTP delta-seconds value, rounded up.
    /// </summary>
    /// <param name="result">The command result.</param>
    /// <returns>The header value, or null if there is no valid retry delay.</returns>
    internal static string? GetRetryAfterHeader(CommandResult result) =>
        result.IsRetryable && result.RetryAfter is { } delay && delay >= TimeSpan.Zero
            ? ((long)Math.Ceiling(delay.TotalSeconds)).ToString(CultureInfo.InvariantCulture)
            : null;
}
