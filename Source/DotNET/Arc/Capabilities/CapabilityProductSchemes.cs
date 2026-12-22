// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Identity.Callers;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Features.Authentication;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Cratis.Arc.Capabilities;

/// <summary>Separates the verified PAT of a capability request from the credentials the product's own schemes read.</summary>
internal static class CapabilityProductSchemes
{
    static readonly object _verifiedRawPatKey = new();

    /// <summary>Identifies a PAT presentation distinct from JWT syntax.</summary>
    /// <param name="presentation">The credential presentation.</param>
    /// <returns>Whether the presented bearer is in the PAT namespace and cannot be a compact JWT.</returns>
    internal static bool IsRawPat(CredentialPresentation presentation) =>
        presentation is { Refusal: null, Shape: PresentedCredentialShape.PatBearer } &&
        presentation.Authorization.Count == 1 && !presentation.Authorization[0].Contains('.');

    /// <summary>Records the capability caller's verified raw PAT for later endpoint admission checks.</summary>
    /// <param name="context">The capability request.</param>
    internal static void MarkVerifiedRawPat(HttpContext context) => context.Items[_verifiedRawPatKey] = true;

    /// <summary>Checks whether the capability gate verified the only bearer on the request as a raw PAT.</summary>
    /// <param name="context">The capability request.</param>
    /// <returns>Whether the bearer is a verified raw PAT.</returns>
    internal static bool HasVerifiedRawPat(HttpContext context) => context.Items.ContainsKey(_verifiedRawPatKey);

    /// <summary>Checks whether a scheme that rejected the request did so for another credential than the verified raw PAT.</summary>
    /// <param name="context">The request the scheme rejected.</param>
    /// <param name="scheme">The configured scheme name.</param>
    /// <returns>True unless the bearer is a verified raw PAT and the scheme rejects nothing else on the request.</returns>
    /// <remarks>
    /// The second ask can identify a rejection unrelated to the PAT. A handler caching its rejection in a forwarded
    /// feature or reading the original request through <see cref="IHttpContextAccessor"/> can still repeat the rejection.
    /// </remarks>
    internal static async Task<bool> RejectsAnotherCredential(HttpContext context, string scheme)
    {
        if (!HasVerifiedRawPat(context) || context.Features.Get<IAuthenticateResultFeature>() is RetryAuthenticateResultFeature)
        {
            return true;
        }

        try
        {
            // The new scope gets a fresh handler. Its response callbacks are discarded with the isolated response.
            await using var scope = context.RequestServices.CreateAsyncScope();
            var retry = WithoutAuthorization(context, scope.ServiceProvider);
            return (await retry.AuthenticateAsync(scheme)).Failure is not null;
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return true;
        }
    }

    static DefaultHttpContext WithoutAuthorization(HttpContext context, IServiceProvider services)
    {
        var original = context.Features.Get<IHttpRequestFeature>()!;
        var features = new FeatureCollection(context.Features);
        features.Set<IHttpRequestFeature>(new HttpRequestFeature
        {
            Protocol = original.Protocol,
            Scheme = original.Scheme,
            Method = original.Method,
            PathBase = original.PathBase,
            Path = original.Path,
            QueryString = original.QueryString,
            RawTarget = original.RawTarget,
            Headers = CopyHeadersWithoutAuthorization(original.Headers),
            Body = original.Body
        });
        features.Set<IHttpResponseFeature>(new HttpResponseFeature());
        features.Set<IHttpResponseBodyFeature>(new StreamResponseBodyFeature(Stream.Null));
        features.Set<IServiceProvidersFeature>(new ServicesFeature(services));
        features.Set<IItemsFeature>(CopyItems(context.Items));
        features.Set<IHttpAuthenticationFeature>(new HttpAuthenticationFeature { User = context.Features.Get<IHttpAuthenticationFeature>()?.User });
        features.Set<IAuthenticateResultFeature>(new RetryAuthenticateResultFeature());
        features.Set<IResponseCookiesFeature>(new ResponseCookiesFeature(features));
        if (context.Features.Get<IHttpResponseTrailersFeature>() is not null)
        {
            features.Set<IHttpResponseTrailersFeature>(new DiscardedTrailersFeature());
        }

        var retry = new DefaultHttpContext(features);
        SetRequestCaches(context, retry);
        return retry;
    }

    static ItemsFeature CopyItems(IDictionary<object, object?> original)
    {
        // The feature's own dictionary gives null for a missing key. A plain dictionary would throw in the handler.
        var copy = new ItemsFeature();
        foreach (var (key, value) in original)
        {
            copy.Items[key] = value;
        }

        return copy;
    }

    static HeaderDictionary CopyHeadersWithoutAuthorization(IHeaderDictionary original)
    {
        var headers = new HeaderDictionary();
        foreach (var (name, value) in original)
        {
            if (!name.Equals(HeaderNames.Authorization, StringComparison.OrdinalIgnoreCase))
            {
                headers[name] = value.Count switch
                {
                    0 => StringValues.Empty,
                    1 => new StringValues(value[0]),
                    _ => new StringValues((string[])value.ToArray().Clone())
                };
            }
        }

        return headers;
    }

    static void SetRequestCaches(HttpContext context, DefaultHttpContext retry)
    {
        // These features can retain references to the original request, including its headers.
        var features = retry.Features;
        var form = context is DefaultHttpContext { FormOptions: { } options }
            ? new FormFeature(retry.Request, options)
            : new FormFeature(retry.Request);
        if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: false })
        {
            form.Form = context.Features.Get<IFormFeature>()?.Form;
        }
        features.Set<IFormFeature>(form);
        features.Set<IQueryFeature>(new QueryFeature(features));
        features.Set<IRequestCookiesFeature>(new RequestCookiesFeature(features));
        features.Set<IRequestBodyPipeFeature>(new RequestBodyPipeFeature(retry));
        features.Set<IRouteValuesFeature>(new RouteValuesFeature
        {
            RouteValues = new RouteValueDictionary(context.Features.Get<IRouteValuesFeature>()?.RouteValues)
        });
        if (context.Features.Get<IHttpRequestIdentifierFeature>() is { } identifier)
        {
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature { TraceIdentifier = identifier.TraceIdentifier });
        }
        if (context.Features.Get<ISessionFeature>() is { } session)
        {
            features.Set<ISessionFeature>(new SessionFeature(session.Session));
        }
    }

    sealed class ServicesFeature(IServiceProvider services) : IServiceProvidersFeature
    {
        public IServiceProvider RequestServices { get; set; } = services;
    }

    sealed class RetryAuthenticateResultFeature : IAuthenticateResultFeature
    {
        public AuthenticateResult? AuthenticateResult { get; set; }
    }

    sealed class DiscardedTrailersFeature : IHttpResponseTrailersFeature
    {
        public IHeaderDictionary Trailers { get; set; } = new HeaderDictionary();
    }

    sealed class SessionFeature(ISession session) : ISessionFeature
    {
        public ISession Session { get; set; } = session;
    }
}
