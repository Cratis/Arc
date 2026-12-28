// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Http;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Features.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Cratis.Arc.AspNetCore.Http;

/// <summary>Builds an isolated request for comparing authentication with and without one bearer presentation.</summary>
internal static class AuthenticationRetry
{
    const string AccessToken = "access_token";
    const string OpenIddictAssembly = "OpenIddict.Validation.AspNetCore";
    const string OpenIddictFeature = OpenIddictAssembly + ".OpenIddictValidationAspNetCoreFeature";
    const string OpenIddictHandler = OpenIddictAssembly + ".OpenIddictValidationAspNetCoreHandler";

    /// <summary>Checks whether the request is already an isolated retry.</summary>
    /// <param name="context">The request context.</param>
    /// <returns>Whether authentication is being retried.</returns>
    internal static bool IsRetry(HttpContext context) => context.Features.Get<IAuthenticateResultFeature>() is RetryAuthenticateResultFeature;

    /// <summary>Builds the isolated retry for verified PAT checks.</summary>
    /// <param name="context">The original request context.</param>
    /// <param name="services">The isolated service scope.</param>
    /// <returns>The request without the Authorization header.</returns>
    internal static DefaultHttpContext WithoutAuthorization(HttpContext context, IServiceProvider services) =>
        Create(context, services, BearerPresentation.Authorization, new FeatureCollection(context.Features));

    /// <summary>Finds a single, unambiguous bearer presentation.</summary>
    /// <param name="context">The original request context.</param>
    /// <returns>The presentation, or null if it is absent or ambiguous.</returns>
    internal static BearerPresentation? PresentationOn(HttpContext context)
    {
        var header = context.Request.Headers.Authorization;
        var query = context.Request.Query[AccessToken];
        return (header.Count, query.Count) switch
        {
            (1, 0) when header[0] is { } value && value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && !value.Contains(',') => BearerPresentation.Authorization,
            (0, 1) => BearerPresentation.Query,
            _ => null
        };
    }

    /// <summary>Reauthenticates a scheme against an isolated request lacking the bearer presentation.</summary>
    /// <param name="context">The original request context.</param>
    /// <param name="scheme">The selected scheme name.</param>
    /// <param name="presentation">The sole bearer presentation.</param>
    /// <returns>The retry result, or null when it could not be determined.</returns>
    internal static async Task<AuthenticateResult?> WithoutBearer(HttpContext context, string scheme, BearerPresentation presentation)
    {
        long? bodyPosition = null;
        try
        {
            if (IsRetry(context))
            {
                return null;
            }

            bodyPosition = KeepBody(context);
            await using var scope = context.RequestServices.CreateAsyncScope();
            var features = CopyFeatures(context, out var resetOpenIddict);
            var retry = Create(context, scope.ServiceProvider, presentation, features);
            using var accessible = (scope.ServiceProvider.GetService<IHttpContextAccessor>() as OperationHttpContextAccessor)?.Begin(retry);
            if (resetOpenIddict && !await InitializeOpenIddict(retry))
            {
                return null;
            }

            return await retry.AuthenticateAsync(scheme);
        }
        catch (Exception exception) when (RejectedCredential.CanRefuse(exception))
        {
            return null;
        }
        finally
        {
            if (bodyPosition is { } position)
            {
                context.Request.Body.Position = position;
            }
        }
    }

    static long? KeepBody(HttpContext context)
    {
        // Without a bearer, a scheme can look for a token in the form. The operation must still get the whole body.
        // A started response belongs to a connection, which overlapping operations share.
        if (context.Response.HasStarted || context.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
        {
            return null;
        }

        context.Request.EnableBuffering();
        return context.Request.Body.Position;
    }

    static FeatureCollection CopyFeatures(HttpContext context, out bool resetOpenIddict)
    {
        // A layered FeatureCollection would still find the original feature in its defaults.
        var features = new FeatureCollection();
        resetOpenIddict = false;
        foreach (var (featureType, feature) in context.Features)
        {
            if (IsOpenIddictType(featureType, OpenIddictFeature))
            {
                resetOpenIddict = true;
            }
            else
            {
                features[featureType] = feature;
            }
        }

        return features;
    }

    static async Task<bool> InitializeOpenIddict(HttpContext retry)
    {
        // The middleware normally creates the validation transaction. Initialize only that handler
        // against the isolated request, even if the applicable scheme forwards to OpenIddict.
        var provider = retry.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
        var handlers = retry.RequestServices.GetRequiredService<IAuthenticationHandlerProvider>();
        foreach (var candidate in await provider.GetRequestHandlerSchemesAsync())
        {
            if (IsOpenIddictType(candidate.HandlerType, OpenIddictHandler))
            {
                return await handlers.GetHandlerAsync(retry, candidate.Name) is IAuthenticationRequestHandler handler && !await handler.HandleRequestAsync();
            }
        }

        return false;
    }

    static bool IsOpenIddictType(Type type, string fullName) => type.FullName == fullName && type.Assembly.GetName().Name == OpenIddictAssembly;

    static string WithoutAccessToken(string query)
    {
        if (query.Length == 0)
        {
            return query;
        }

        // Keep every other field's encoding and order: a different handler can read those bytes.
        var prefix = query[0] == '?' ? "?" : string.Empty;
        var fields = query.AsSpan(prefix.Length).ToString().Split('&');
        var remaining = fields.Where(field => !IsAccessToken(field)).ToArray();
        return remaining.Length == 0 ? string.Empty : prefix + string.Join('&', remaining);
    }

    static bool IsAccessToken(string field)
    {
        var parameters = new QueryStringEnumerable("?" + field).GetEnumerator();
        return parameters.MoveNext() && parameters.Current.DecodeName().Span.Equals(AccessToken, StringComparison.OrdinalIgnoreCase);
    }

    static string WithoutRawAccessToken(string target)
    {
        var delimiter = target.IndexOf('?');
        return delimiter < 0 ? target : target[..delimiter] + WithoutAccessToken(target[delimiter..]);
    }

    static DefaultHttpContext Create(HttpContext context, IServiceProvider services, BearerPresentation presentation, FeatureCollection features)
    {
        var original = context.Features.Get<IHttpRequestFeature>()!;
        var removeQuery = presentation == BearerPresentation.Query;
        features.Set<IHttpRequestFeature>(new HttpRequestFeature
        {
            Protocol = original.Protocol,
            Scheme = original.Scheme,
            Method = original.Method,
            PathBase = original.PathBase,
            Path = original.Path,
            QueryString = removeQuery ? WithoutAccessToken(original.QueryString) : original.QueryString,
            RawTarget = removeQuery ? WithoutRawAccessToken(original.RawTarget) : original.RawTarget,
            Headers = CopyHeaders(original.Headers, removeAuthorization: !removeQuery),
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

    static HeaderDictionary CopyHeaders(IHeaderDictionary original, bool removeAuthorization)
    {
        var headers = new HeaderDictionary();
        foreach (var (name, value) in original)
        {
            if (!removeAuthorization || !name.Equals(HeaderNames.Authorization, StringComparison.OrdinalIgnoreCase))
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
