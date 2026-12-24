// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Cratis.Arc.Calendar;
using Cratis.Arc.Commands;
using Cratis.Arc.Connections;
using Cratis.Arc.EndpointGroups;
using Cratis.Arc.Execution;
using Cratis.Arc.Identity;
using Cratis.Arc.Introspection;
using Cratis.Arc.Localization;
using Cratis.Arc.Queries;
using Cratis.Arc.Tenancy;
using Cratis.Execution;

namespace Cratis.Arc;

/// <summary>
/// Represents the options for Arc.
/// </summary>
public class ArcOptions
{
    bool _trustForwardedIdentityHeaders;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArcOptions"/> class.
    /// </summary>
    public ArcOptions()
    {
        JsonSerializerOptions = new JsonSerializerOptions().ConfigureArcDefaults(Internals.DerivedTypesOrDefault);
    }

    /// <summary>
    /// Gets the <see cref="JsonSerializerOptions"/> configured for Arc.
    /// </summary>
    public JsonSerializerOptions JsonSerializerOptions { get; }

    /// <summary>
    /// Gets or sets the options for the correlation ID.
    /// </summary>
    public CorrelationIdOptions CorrelationId { get; set; } = new();

    /// <summary>
    /// Gets or sets the options for the tenancy.
    /// </summary>
    public TenancyOptions Tenancy { get; set; } = new();

    /// <summary>
    /// Gets or sets how storage connections are resolved, for every storage integration that has no resolution of its own.
    /// </summary>
    /// <remarks>
    /// Configure it once here and both MongoDB and Entity Framework Core resolve through it. An integration's own
    /// connection resolution takes precedence when it is configured.
    /// </remarks>
    public ConnectionResolutionOptions ConnectionResolution { get; set; } = new();

    /// <summary>
    /// Gets or sets what type of identity details provider to use. If none is specified it will use type discovery to try to find one.
    /// </summary>
    public Type? IdentityDetailsProvider { get; set; }

    /// <summary>
    /// Gets or sets the options for generated API endpoints (commands and queries).
    /// </summary>
    public ApiEndpointOptions GeneratedApis { get; set; } = new();

    /// <summary>
    /// Gets or sets the exposure options for command and query introspection.
    /// </summary>
    public IntrospectionOptions Introspection { get; set; } = new();

    /// <summary>
    /// Gets or sets what <c>GET /.cratis/context</c> tells a development tool such as Lens: the headers to send with the
    /// selected user and tenant. The tenant header follows <see cref="Tenancy"/>.
    /// </summary>
    public DevelopmentContextOptions DevelopmentContext { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether the host trusts the Microsoft Identity Platform identity headers
    /// (<c>x-ms-client-principal</c>, <c>x-ms-client-principal-id</c> and <c>x-ms-client-principal-name</c>) that a
    /// trusted ingress forwards. Defaults to <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These headers are not signed: anyone who can reach the application directly can set them. Arc therefore
    /// ignores them, and treats the request as anonymous, unless the host opts in. Enable this only when every
    /// request reaches the application through an ingress that strips client-supplied identity headers and sets its
    /// own, such as Azure App Service or Container Apps authentication (EasyAuth) or Cratis AuthProxy.
    /// </para>
    /// <para>
    /// Bound from <c>Cratis:Arc:TrustForwardedIdentityHeaders</c>. The obsolete
    /// <c>Cratis:Arc:Introspection:TrustForwardedIdentityHeaders</c> setting also turns it on.
    /// </para>
    /// </remarks>
    public bool TrustForwardedIdentityHeaders
    {
#pragma warning disable CS0618 // Type or member is obsolete - the introspection setting is honored as an alias
        get => _trustForwardedIdentityHeaders || (Introspection?.TrustForwardedIdentityHeaders ?? false);
#pragma warning restore CS0618
        set => _trustForwardedIdentityHeaders = value;
    }

    /// <summary>
    /// Gets or sets the options for accepting on-behalf forwards from Cratis AuthProxy, bound from
    /// <c>Cratis:Arc:OnBehalfOf</c>. Off by default.
    /// </summary>
    public OnBehalfOfOptions OnBehalfOf { get; set; } = new();

    /// <summary>
    /// Gets or sets the opt-in signed forwarded identity settings. Disabled by default.
    /// </summary>
    public ForwardedIdentityOptions ForwardedIdentity { get; set; } = new();

    /// <summary>
    /// Gets or sets the options for the application calendar, bound from <c>Cratis:Arc:Calendar</c>.
    /// </summary>
    public CalendarOptions Calendar { get; set; } = new();

    /// <summary>
    /// Gets or sets request UI-culture negotiation, bound from <c>Cratis:Arc:Localization</c>. Off by default.
    /// </summary>
    public LocalizationOptions? Localization { get; set; }

    /// <summary>
    /// Gets or sets the command options, bound from <c>Cratis:Arc:Command</c>.
    /// Severity values can be configured by name or number.
    /// </summary>
    public Commands.CommandOptions Command { get; set; } = new();

    /// <summary>
    /// Gets or sets the options for observable queries.
    /// </summary>
    public QueryOptions Query { get; set; } = new();

    /// <summary>
    /// Gets or sets the access options for the query health diagnostic feed.
    /// </summary>
    public QueryHealthOptions QueryHealth { get; set; } = new();

    /// <summary>
    /// Gets or sets the hosting options for Arc, only used by Arc.Core.
    /// </summary>
    public HostingOptions Hosting { get; set; } = new();

    /// <summary>
    /// Gets or sets the local ports each named endpoint group is served on.
    /// </summary>
    /// <remarks>
    /// Commands and queries tagged with <see cref="EndpointGroupAttribute"/> are reachable only on the ports
    /// assigned to their group. Untagged commands and queries are not affected.
    /// </remarks>
    public EndpointGroupsOptions EndpointGroups { get; set; } = new();

    /// <summary>
    /// Gets or sets the code-only host opt-ins for assemblies marked with <see cref="ArtifactsRequireOptInAttribute"/>.
    /// </summary>
    public ArtifactsOptions Artifacts { get; set; } = new();

    /// <summary>
    /// Gets or sets whether commands and queries without an authorization declaration require an authenticated caller.
    /// Defaults to <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see langword="null"/>: undeclared commands and queries stay open, and Arc logs a warning at startup and the first time
    /// each one runs without an authenticated caller. <see langword="false"/>: they stay open without warnings.
    /// <see langword="true"/>: <see cref="Authorization.RequireAuthenticationByDefaultEvaluator"/> refuses them unless the caller is authenticated.
    /// </para>
    /// <para>
    /// The requirement adds to those of the application's own <see cref="Authorization.IFallbackAuthorizationEvaluator"/> implementations.
    /// Explicit declarations, including anonymous access, replace it. Background code has no caller, so it must use
    /// <see cref="Authorization.ISystemExecution"/>. Requests that MVC controller actions serve directly are not covered.
    /// </para>
    /// <para>
    /// Bound from <c>Cratis:Arc:RequireAuthenticationByDefault</c>.
    /// </para>
    /// </remarks>
    public bool? RequireAuthenticationByDefault { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether exception detail (messages and stack traces) is exposed
    /// to clients in serialized <see cref="Commands.CommandResult"/> and <see cref="Queries.QueryResult"/> responses.
    /// </summary>
    /// <remarks>
    /// Defaults to <see langword="true"/> only in the Development environment and <see langword="false"/> otherwise.
    /// The environment is the host's <c>IHostEnvironment</c> when there is one; otherwise <c>ASPNETCORE_ENVIRONMENT</c> or <c>DOTNET_ENVIRONMENT</c>.
    /// An explicit value, from configuration or code, always wins over that default.
    /// When <see langword="false"/>, exception messages and stack traces are redacted from responses (the full detail
    /// is still logged server-side and the correlation identifier is retained) to avoid leaking internal information.
    /// </remarks>
    public bool ExposeExceptionDetails
    {
        get => ExplicitExposeExceptionDetails ?? HostDevelopmentDefault;
        set => ExplicitExposeExceptionDetails = value;
    }

    /// <summary>
    /// Gets or sets the read-protection settings, mirrored from configuration.
    /// </summary>
    /// <remarks>
    /// The effective values are resolved from <c>IConfiguration</c> by the read-protection runtime (under <c>Cratis:Arc:ReadProtection</c>,
    /// or the original root <c>ReadProtection</c> section), so set them in configuration. Assigning them in code in <c>AddCratis(options =&gt; ...)</c> is not consulted.
    /// </remarks>
    public ReadProtectionOptions ReadProtection { get; set; } = new();

    /// <summary>
    /// Gets or sets what callers may switch: the tenant, the rehearsal and availability overrides. Everything is off by default.
    /// </summary>
    public Switching.SwitchingOptions Switching { get; set; } = new();

    /// <summary>
    /// Gets or sets the default for <see cref="ExposeExceptionDetails"/> when it has not been set explicitly; the host's development state.
    /// </summary>
    internal bool HostDevelopmentDefault { get; set; } = RuntimeEnvironment.IsDevelopment;

    /// <summary>
    /// Gets or sets the explicitly set <see cref="ExposeExceptionDetails"/> value, or null when only the host default applies.
    /// </summary>
    internal bool? ExplicitExposeExceptionDetails { get; set; }

    /// <summary>
    /// Add a type info resolver, typically the application's source-generated <see cref="JsonSerializerContext"/>, to the
    /// <see cref="JsonSerializerOptions"/> Arc serializes with.
    /// </summary>
    /// <param name="resolver">The <see cref="IJsonTypeInfoResolver"/> to add, for instance <c>MyJsonSerializerContext.Default</c>.</param>
    /// <returns>The <see cref="ArcOptions"/> for continuation.</returns>
    /// <remarks>
    /// <para>
    /// Resolvers added here are consulted first, so the application's contracts - including any it customizes for Arc's own
    /// types - win. That holds even after the application has wrapped <see cref="JsonSerializerOptions"/>'s
    /// <see cref="System.Text.Json.JsonSerializerOptions.TypeInfoResolver"/>, for instance with <c>WithAddedModifier</c>,
    /// or cleared it: the resolver then goes ahead of the wrapper, or ahead of Arc's resolver composed anew. Resolvers
    /// added while Arc's resolver is still in the chain are consulted in the order they were added; once the resolver has
    /// been wrapped, a resolver added later is consulted before earlier ones. Resolvers appended to <see cref="JsonSerializerOptions"/>'s
    /// <see cref="System.Text.Json.JsonSerializerOptions.TypeInfoResolverChain"/> come next, then Arc's source-generated
    /// metadata for its own wire types, and the reflection-based resolver comes last, only when reflection-based
    /// serialization is enabled. That lets an application that is trimmed or compiled with NativeAOT, where reflection is
    /// disabled, serialize its read models, query arguments and command responses through generated metadata. A command
    /// response is written as <c>CommandResult&lt;TResponse&gt;</c>, which Arc's metadata cannot cover, so the
    /// application's context has to include <c>CommandResult&lt;TResponse&gt;</c> for each response type.
    /// </para>
    /// <para>
    /// Add resolvers while configuring Arc, before the first serialization: <see cref="JsonSerializerOptions"/> become
    /// read-only once used.
    /// </para>
    /// </remarks>
    public ArcOptions AddJsonTypeInfoResolver(IJsonTypeInfoResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        JsonSerializerOptions.AddTypeInfoResolverBeforeArcDefaults(resolver);
        return this;
    }
}
