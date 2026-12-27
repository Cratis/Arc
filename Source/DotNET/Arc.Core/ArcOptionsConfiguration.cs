// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.OptionsBinding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc;

/// <summary>
/// Binds Arc options without treating missing configuration values as explicit discovery overrides.
/// </summary>
internal static class ArcOptionsConfiguration
{
    /// <summary>
    /// Registers configuration binding and its reload notifications.
    /// </summary>
    /// <param name="services">The host services.</param>
    /// <param name="configuration">The Arc configuration section.</param>
    internal static void Configure(IServiceCollection services, IConfigurationSection configuration)
    {
        services.AddSingleton<IOptionsChangeTokenSource<ArcOptions>>(new ConfigurationChangeTokenSource<ArcOptions>(configuration));
        var arcOptions = services.AddOptions<ArcOptions>()
            .Configure<IServiceProvider>((options, provider) =>
                Bind(options, configuration, provider.GetService<ILoggerFactory>()?.CreateLogger(typeof(ArcOptions).FullName!)))
            .Validate(
                _ => !bool.TryParse(configuration["Introspection:TrustForwardedIdentityHeaders"], out var trust) || !trust,
                $"{configuration.Path}:Introspection:TrustForwardedIdentityHeaders was removed. Use {configuration.Path}:TrustForwardedIdentityHeaders instead.")
            .Validate(
                _ => configuration["Tenancy:DevelopmentTenantId"] is null,
                $"{configuration.Path}:Tenancy:DevelopmentTenantId was removed. Use {configuration.Path}:Tenancy:FixedTenantId instead.")
            .Validate(
                _ => (configuration["Switching:RehearsalRoles"] ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length == 0,
                $"{configuration.Path}:Switching:RehearsalRoles was removed. Declare who may select each rehearsal with AvailableFor or Authorize instead.");

        string[] slots = ["Connection", "Identity"];
        foreach (var slot in slots)
        {
            var http = configuration.GetSection($"ConnectionResolution:{slot}:Http");
            var authentication = http.GetSection("Authentication");
            arcOptions
                .Validate(
                    _ => IsStrictTransportAbsentOrEnabled(http),
                    $"{http.Path}:StrictTransport was removed. Remove this setting and use the final HTTPS resolution endpoint; enable {http.Path}:AllowLoopbackHttp only for local HTTP.")
                .Validate(
                    _ => IsStrictTransportAbsentOrEnabled(authentication),
                    $"{authentication.Path}:StrictTransport was removed. Remove this setting and use the final HTTPS token endpoint; enable {authentication.Path}:AllowLoopbackHttp only for local HTTP.");
        }
    }

    /// <summary>
    /// Binds configuration while preserving an existing override when its key is absent.
    /// </summary>
    /// <param name="options">The options to bind.</param>
    /// <param name="configuration">The Arc configuration section.</param>
    /// <param name="logger">Optional logger for the runtime subtype warning.</param>
    internal static void Bind(ArcOptions options, IConfiguration configuration, ILogger? logger = null)
    {
        var authenticationOverride = options.Introspection.AuthenticationOverride;
        var queryHealthAuthenticationOverride = options.QueryHealth.AuthenticationOverride;
        var exposeExceptionDetails = options.ExplicitExposeExceptionDetails;
        var localization = configuration.GetChildren().FirstOrDefault(section => section.Key.Equals("Localization", StringComparison.OrdinalIgnoreCase));
        if (localization is not null)
        {
            // A present but empty section is an invalid opt-in, not the absence of localization.
            options.Localization ??= new();
            if (localization.GetChildren().Any(section => section.Key.Equals("Providers", StringComparison.OrdinalIgnoreCase)))
            {
                options.Localization.Providers ??= [];
            }
        }

        ArcOptionsBinder.Bind(options, configuration, logger);
        if (configuration["ExposeExceptionDetails"] is null)
        {
            options.ExplicitExposeExceptionDetails = exposeExceptionDetails;
        }
        if (configuration["Introspection:RequireAuthentication"] is null)
        {
            options.Introspection.AuthenticationOverride = authenticationOverride;
        }
        if (configuration["QueryHealth:RequireAuthentication"] is null)
        {
            options.QueryHealth.AuthenticationOverride = queryHealthAuthenticationOverride;
        }
    }

    static bool IsStrictTransportAbsentOrEnabled(IConfigurationSection endpoint) =>
        endpoint.GetChildren()
            .Where(section => section.Key.Equals("StrictTransport", StringComparison.OrdinalIgnoreCase))
            .All(section => bool.TryParse(section.Value, out var enabled) && enabled);
}
