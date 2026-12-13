// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cratis.Arc.Http;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;
using Cratis.DependencyInjection;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Identity;

/// <summary>
/// Represents an implementation of <see cref="IIdentityProvider"/>.
/// </summary>
/// <param name="httpRequestContextAccessor">The <see cref="IHttpRequestContextAccessor"/>.</param>
/// <param name="options">The <see cref="IOptions{ArcOptions}"/>.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
[Singleton]
public class IdentityProvider(
    IHttpRequestContextAccessor httpRequestContextAccessor,
    IOptions<ArcOptions> options,
    IActivitySource<IdentityProvider> activitySource) : IIdentityProvider
{
    /// <summary>
    /// The name of the identity cookie earlier versions of Arc wrote.
    /// </summary>
    /// <remarks>
    /// Arc neither reads nor writes this cookie: the identity is always derived from the authenticated request, and
    /// frontends get it from the <c>/.cratis/me</c> endpoint.
    /// </remarks>
    [Obsolete("Arc no longer reads or writes the identity cookie. Get the identity from the /.cratis/me endpoint instead.")]
    public const string IdentityCookieName = LegacyIdentityCookieName;

    const string LegacyIdentityCookieName = ".cratis-identity";

    readonly JsonSerializerOptions _serializerOptions = IdentityJsonSerializerOptions.CreateFrom(options.Value.JsonSerializerOptions);

    /// <inheritdoc/>
    public async Task<IdentityProviderResult> Get()
    {
        using var span = activitySource.Resolve();
        var context = httpRequestContextAccessor.Current;
        if (context is null)
        {
            return IdentityProviderResult.Anonymous;
        }

        return await CreateFromCurrentContext(context);
    }

    /// <inheritdoc/>
    public async Task<IdentityProviderResult<TDetails>> Get<TDetails>()
    {
        using var span = activitySource.Resolve();
        var context = httpRequestContextAccessor.Current;
        if (context is null)
        {
            return new IdentityProviderResult<TDetails>(IdentityId.Empty, IdentityName.Empty, false, false, [], default!);
        }

        var result = await CreateFromCurrentContext(context);
        var details = ConvertDetails<TDetails>(result.Details);

        return new IdentityProviderResult<TDetails>(
            result.Id,
            result.Name,
            result.IsAuthenticated,
            result.IsAuthorized,
            result.Roles,
            details);
    }

    /// <inheritdoc/>
    public async Task SetCookieForHttpResponse(IdentityProviderResult result)
    {
        var context = httpRequestContextAccessor.Current;
        if (context is null)
        {
            return;
        }

        context.SetNoStoreResponseHeaders();
        context.ContentType = "application/json; charset=utf-8";

        ExpireLegacyCookie(context);

        var json = JsonSerializer.Serialize(result, TypeInfoFor<IdentityProviderResult>());
        await context.Write(await WithSwitching(context, json));
    }

    /// <inheritdoc/>
    public async Task ModifyDetails<TDetails>(Func<TDetails, TDetails> details)
    {
        var context = httpRequestContextAccessor.Current;
        if (context is null)
        {
            return;
        }

        var result = await Get();
        if (result.Details is TDetails typedDetails)
        {
            var modifiedDetails = details(typedDetails);
            var modifiedResult = new IdentityProviderResult(
                result.Id,
                result.Name,
                result.IsAuthenticated,
                result.IsAuthorized,
                result.Roles,
                modifiedDetails);

            await SetCookieForHttpResponse(modifiedResult);
        }
    }

    /// <summary>
    /// Expires a readable identity cookie left by an earlier version of Arc.
    /// </summary>
    /// <param name="context">The request whose response should expire the cookie.</param>
    internal static void ExpireLegacyCookie(IHttpRequestContext context)
    {
        // A readable identity cookie written by an earlier version would otherwise linger in the browser, and a
        // frontend that still reads it would keep showing it instead of asking for the identity again.
        if (context.Cookies.ContainsKey(LegacyIdentityCookieName))
        {
            context.RemoveCookie(LegacyIdentityCookieName);
        }
    }

    /// <summary>
    /// Adds the current rehearsal and what the caller can switch to the identity, when the host offers it.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="json">The serialized identity, a JSON object.</param>
    /// <returns>The identity with <c>rehearsal</c> and <c>switching</c>, or as it was.</returns>
    static async Task<string> WithSwitching(IHttpRequestContext context, string json)
    {
        if (context.RequestServices?.GetService(typeof(SwitchingDiscovery)) is not SwitchingDiscovery discovery ||
            json.Length < 2 || json[^1] != '}')
        {
            return json;
        }

        var resolution = await RehearsalResolutions.For(context);
        var status = await discovery.Describe(context.User, resolution.Context);

        // The rehearsal name and the switching values are restricted to letters, digits and dashes, so they need no escaping.
        var rehearsal = resolution.Context?.Name is { } name ? $"\"{name.Value}\"" : "null";
        var switching = $"{{\"tenant\":\"{status.Tenant}\",\"rehearsal\":\"{status.Rehearsal}\",\"user\":\"{status.User}\",\"overrides\":\"{status.Overrides}\"}}";
        var separator = json.Length > 2 ? "," : string.Empty;
        return $"{json[..^1]}{separator}\"rehearsal\":{rehearsal},\"switching\":{switching}}}";
    }

    /// <summary>
    /// Unions the roles the principal holds with the roles the identity details provider grants.
    /// </summary>
    /// <param name="principalRoles">The roles the principal holds.</param>
    /// <param name="detailsRoles">The roles the identity details provider grants, if any.</param>
    /// <returns>Every distinct, non-blank role, ordinally ordered.</returns>
    static string[] UnionOf(IEnumerable<string> principalRoles, IReadOnlyList<string>? detailsRoles) =>
        [.. principalRoles
            .Concat(detailsRoles ?? [])
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    async Task<IdentityProviderResult> CreateFromCurrentContext(IHttpRequestContext context)
    {
        if (!context.User?.Identity?.IsAuthenticated ?? true)
        {
            return IdentityProviderResult.Anonymous;
        }

        var claimsPrincipal = context.User;
        var identityId = claimsPrincipal.Claims.FirstOrDefault(c => c.Type == "sub")?.Value ?? "unknown";
        var identityName = ResolveIdentityName(context, claimsPrincipal);
        var claims = claimsPrincipal.Claims.Select(claim => new KeyValuePair<string, string>(claim.Type, claim.Value));
        var roles = claimsPrincipal.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value);

        var providerContext = new IdentityProviderContext(identityId, identityName, claims);
        var identityProvider = context.RequestServices.GetRequiredService<IProvideIdentityDetails>();
        var details = await identityProvider.Provide(providerContext);

        if (details.IsUserAuthorized)
        {
            return new IdentityProviderResult(providerContext.Id, providerContext.Name, true, true, UnionOf(roles, details.Roles), details.Details);
        }

        return IdentityProviderResult.Unauthorized;
    }

    string ResolveIdentityName(IHttpRequestContext context, ClaimsPrincipal claimsPrincipal)
    {
        var identityName = claimsPrincipal.Identity?.Name;
        if (string.IsNullOrEmpty(identityName) && UsesLegacyForwardedHeaders())
        {
            identityName = ForwardedIdentityName(context);
        }

        return string.IsNullOrEmpty(identityName) ? "unknown" : identityName;
    }

    bool UsesLegacyForwardedHeaders() =>
        options.Value.TrustForwardedIdentityHeaders && options.Value.ForwardedIdentity?.Enabled != true;

    string? ForwardedIdentityName(IHttpRequestContext context)
    {
        var hop = ForwardedIdentityHop.Admit(context, options.Value);
        if (hop is ForwardedIdentityHopAdmission.NotRequired or ForwardedIdentityHopAdmission.Authenticated)
        {
            context.Headers.TryGetValue(MicrosoftIdentityPlatformHeaders.IdentityNameHeader, out var identityName);
            return identityName;
        }

        if (ForwardedIdentityHeaders.ArePresent(context))
        {
            var logger = context.RequestServices?.GetService<Microsoft.Extensions.Logging.ILogger<IdentityProvider>>() ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<IdentityProvider>.Instance;
            ForwardedIdentityHopLogging.Shared.Report(logger, hop, context);
        }

        return null;
    }

    TDetails ConvertDetails<TDetails>(object details)
    {
        if (details is TDetails typedDetails)
        {
            return typedDetails;
        }

        if (details is JsonElement jsonElement)
        {
            return jsonElement.Deserialize(TypeInfoFor<TDetails>())!;
        }

        var serializedDetails = JsonSerializer.Serialize(details, TypeInfoFor<object>());
        return JsonSerializer.Deserialize(serializedDetails, TypeInfoFor<TDetails>())!;
    }

    /// <summary>
    /// Gets the contract for a type from the identity serializer options: Arc's own identity types come from
    /// <see cref="IdentityJsonSerializerContext"/>, the application's identity details from its own resolver chain.
    /// </summary>
    /// <typeparam name="T">The type to get the contract for.</typeparam>
    /// <returns>The <see cref="JsonTypeInfo{T}"/>.</returns>
#if NET11_0_OR_GREATER
    JsonTypeInfo<T> TypeInfoFor<T>() => _serializerOptions.GetTypeInfo<T>();
#else
    JsonTypeInfo<T> TypeInfoFor<T>() => (JsonTypeInfo<T>)_serializerOptions.GetTypeInfo(typeof(T));
#endif
}
