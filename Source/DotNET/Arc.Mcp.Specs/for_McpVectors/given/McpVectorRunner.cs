// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Arc.Capabilities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Mcp.for_McpVectors.given;

/// <summary>
/// Classifies every pinned vector and checks the ones that describe the resource server against Arc's MCP surface.
/// </summary>
public static class McpVectorRunner
{
    const string Verifier = "Credential verification and verifier selection belong to the identity verifiers, not the MCP endpoint.";
    const string Client = "Describes how the MCP client consumes discovery or performs retry and PKCE.";
    const string AuthorizationServer = "Describes authorization server resource selection, token issuance, or PKCE enforcement.";

    const string CallerBinding = "Arc caller construction and credential verification are not exercised by these response checks.";
    const string Audience = "OAuth verifier audience and branch selection are not exercised by the MCP response runner.";

    static readonly string[] _unauthorized = ["pat-only-missing-credential", "oauth-only-missing-credential", "combined-missing-credential", "mcp-errors-never-redirect"];
    static readonly string[] _metadata = ["pat-only-no-oauth-discovery", "oauth-only-resource-discovery", "combined-resource-discovery"];
    static readonly string[] _insufficientScope = ["oauth-only-scope-step-up", "combined-scope-step-up"];
    static readonly string[] _forbidden = ["pat-policy-denial-no-oauth-step-up", "oauth-scopes-do-not-grant-product-roles"];
    static readonly string[] _invalidRequest = ["cookie-plus-bearer-is-ambiguous", "unbound-envelope-plus-bearer-is-ambiguous", "multiple-credentials-rejected", "query-credential-rejected"];

    static readonly Dictionary<string, string> _notReplayed = new(StringComparer.Ordinal)
    {
        ["pat-only-accepts-pat"] = Verifier,
        ["pat-only-rejects-oauth"] = Verifier,
        ["oauth-only-accepts-oauth"] = Verifier,
        ["oauth-only-rejects-pat"] = Verifier,
        ["combined-accepts-pat"] = Verifier,
        ["combined-accepts-oauth"] = Verifier,
        ["combined-invalid-pat-no-fallback"] = Verifier,
        ["oauth-only-audience-mismatch"] = Audience,
        ["combined-audience-mismatch-no-fallback"] = Audience,
        ["authorization-resource-inferred"] = AuthorizationServer,
        ["token-resource-inherited"] = AuthorizationServer,
        ["token-resource-must-match"] = AuthorizationServer,
        ["oauth-only-step-up-retry-limit"] = Client,
        ["combined-step-up-retry-limit"] = Client,
        ["client-requires-pkce-metadata"] = Client,
        ["client-selects-s256"] = Client,
        ["unbound-client-does-not-require-dpop"] = Verifier,
        ["bound-token-requires-proof"] = Verifier,
        ["bound-token-requires-matching-key"] = Verifier,
        ["dpop-rejects-replayed-jti"] = Verifier,
        ["dpop-requires-matching-target"] = Verifier,
        ["dpop-requires-matching-token-hash"] = Verifier,
        ["unknown-bearer-rejected-before-verification"] = CallerBinding,
        ["dpop-requires-fresh-iat"] = Verifier,
        ["dpop-requires-matching-method"] = Verifier,
        ["discovery-resource-must-match"] = Client,
        ["authorization-requires-registered-resource"] = AuthorizationServer,
        ["authorization-rejects-plain-pkce"] = AuthorizationServer,
        ["authorization-requires-pkce"] = AuthorizationServer,
        ["bound-envelope-builds-caller-from-bearer"] = CallerBinding,
        ["envelope-kind-must-match-bearer"] = CallerBinding,
        ["revoked-pat-envelope-no-oauth-fallback"] = CallerBinding,
        ["envelope-subject-must-match-bearer"] = CallerBinding
    };

    /// <summary>
    /// Gets the IDs of the vectors that describe the resource server.
    /// </summary>
    public static IEnumerable<string> Applicable =>
        _unauthorized.Concat(_metadata).Concat(_insufficientScope).Concat(_forbidden).Concat(_invalidRequest);

    /// <summary>
    /// Gets the excluded IDs and the surface outside this response runner.
    /// </summary>
    public static IReadOnlyDictionary<string, string> NotReplayed => _notReplayed;

    /// <summary>
    /// Checks one applicable vector.
    /// </summary>
    /// <param name="id">The vector ID.</param>
    /// <param name="vector">The vector.</param>
    /// <param name="defaults">The fixture configuration from the case file.</param>
    /// <param name="publicRefusal">Whether to exercise the public refusal writer.</param>
    /// <returns>The mismatches found; empty when the vector holds.</returns>
    public static async Task<IEnumerable<string>> Check(string id, JsonNode vector, JsonNode defaults, bool publicRefusal = false)
    {
        var mismatches = new List<string>();
        foreach (var profile in Profiles(vector["given"]!))
        {
            var options = OptionsFor(profile, defaults);
            var context = publicRefusal ? await RespondPublic(id, vector, options) : await Respond(id, vector, options);
            if (publicRefusal)
            {
                var existing = await Respond(id, vector, options);
                if (!((MemoryStream)context.Response.Body).ToArray().SequenceEqual(((MemoryStream)existing.Response.Body).ToArray()))
                {
                    mismatches.Add($"{id}: public refusal body bytes differ from Arc's internal writer");
                }
            }
            mismatches.AddRange(Compare(vector["then"]!, context).Select(_ => $"{id} ({profile}): {_}"));
        }

        return mismatches;
    }

    static IEnumerable<McpProfile> Profiles(JsonNode given)
    {
        var names = given["profiles"] is JsonArray profiles
            ? profiles.Select(_ => _!.GetValue<string>())
            : [given["profile"]!.GetValue<string>()];
        return names.Select(_ => _ switch
        {
            "pat-only" => McpProfile.PatOnly,
            "oauth-only" => McpProfile.OAuthOnly,
            "combined" => McpProfile.Combined,
            _ => throw new ArgumentOutOfRangeException(nameof(given), _, "Unknown profile.")
        });
    }

    static McpOptions OptionsFor(McpProfile profile, JsonNode defaults)
    {
        var resource = defaults["resource"]!.GetValue<string>();
        var options = new McpOptions
        {
            Profile = profile,
            ApplicationName = "direct",
            Resource = resource,
            PublicOrigin = new Uri(resource).GetLeftPart(UriPartial.Authority),
            ReadScope = "direct:read",
            WriteScope = "direct:write"
        };
        options.AuthorizationServers.Add(defaults["issuer"]!.GetValue<string>());
        return options;
    }

    static async Task<HttpContext> RespondPublic(string id, JsonNode vector, McpOptions options)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        if (_insufficientScope.Contains(id, StringComparer.Ordinal))
        {
            var scopes = vector["when"]!["requiredScopes"]!.AsArray().Select(_ => _!.GetValue<string>());
            await McpRefusals.InsufficientScope(context, options, scopes, stepUp: true);
        }
        else if (_forbidden.Contains(id, StringComparer.Ordinal))
        {
            await McpRefusals.Forbidden(context);
        }
        else
        {
            await McpRefusals.Unauthorized(context, options);
        }

        return context;
    }

    static async Task<HttpContext> Respond(string id, JsonNode vector, McpOptions options)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(Options.Create(options)).BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();
        var writer = new McpRefusalWriter(Options.Create(options));

        if (_metadata.Contains(id, StringComparer.Ordinal))
        {
            await McpProtectedResourceMetadata.Serve(context);
        }
        else if (_insufficientScope.Contains(id, StringComparer.Ordinal))
        {
            var scopes = vector["when"]!["requiredScopes"]!.AsArray().Select(_ => _!.GetValue<string>());
            var challenge = McpChallenge.InsufficientScope(options, scopes, stepUp: true);
            await McpChallenge.Write(context, StatusCodes.Status403Forbidden, "insufficient_scope", challenge);
        }
        else
        {
            var status = _forbidden.Contains(id, StringComparer.Ordinal) ? StatusCodes.Status403Forbidden
                : _invalidRequest.Contains(id, StringComparer.Ordinal) ? StatusCodes.Status400BadRequest
                : StatusCodes.Status401Unauthorized;
            await writer.Write(context, new CapabilityRefusal(status, null));
        }

        return context;
    }

    static IEnumerable<string> Compare(JsonNode then, HttpContext context)
    {
        var response = context.Response;
        var challenge = response.Headers.WWWAuthenticate.ToString();
        if (then["status"] is { } status && status.GetValue<int>() != response.StatusCode)
        {
            yield return $"status {response.StatusCode}, expected {status}";
        }

        if (then["contentType"] is { } contentType && contentType.GetValue<string>() != response.ContentType)
        {
            yield return $"content type {response.ContentType}, expected {contentType}";
        }

        if (then["html"]?.GetValue<bool>() == false && response.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true)
        {
            yield return "answered with HTML";
        }

        if (then["locationHeaderPresent"]?.GetValue<bool>() == false && response.Headers.Location.Count > 0)
        {
            yield return "answered with a Location header";
        }

        if (then["wwwAuthenticate"] is { } expected && expected.GetValue<string>() != challenge)
        {
            yield return $"challenge '{challenge}', expected '{expected}'";
        }

        var noMetadata = then["advertisesOAuthMetadata"]?.GetValue<bool>() == false || then["oauthStepUpSuggested"]?.GetValue<bool>() == false;
        if (noMetadata && challenge.Contains("resource_metadata", StringComparison.Ordinal))
        {
            yield return "advertised OAuth metadata";
        }

        if (then["body"] is { } body)
        {
            response.Body.Position = 0;
            using var actual = new MemoryStream();
            response.Body.CopyTo(actual);
            if (!actual.ToArray().SequenceEqual(Encoding.UTF8.GetBytes(body.ToJsonString())))
            {
                yield return $"body bytes did not match {body.ToJsonString()}";
            }
        }
    }
}
