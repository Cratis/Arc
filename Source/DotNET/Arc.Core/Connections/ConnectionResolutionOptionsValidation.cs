// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Connections;

/// <summary>
/// Rejects removed strict transport settings in a connection resolution configuration section.
/// </summary>
/// <typeparam name="TOptions">The options type that owns the connection resolution settings.</typeparam>
/// <param name="configuration">The connection resolution configuration section.</param>
internal sealed class ConnectionResolutionOptionsValidation<TOptions>(IConfigurationSection configuration) : IValidateOptions<TOptions>
    where TOptions : class
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, TOptions options)
    {
        if (name is not null && name != Options.DefaultName)
        {
            return ValidateOptionsResult.Skip;
        }

        var failures = GetFailures(configuration);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>
    /// Validates the section when the integration binds its options eagerly.
    /// </summary>
    /// <param name="configuration">The connection resolution configuration section.</param>
    /// <exception cref="OptionsValidationException">A removed strict transport setting is disabled or invalid.</exception>
    internal static void EnsureValid(IConfigurationSection configuration)
    {
        var failures = GetFailures(configuration);
        if (failures.Count > 0)
        {
            throw new OptionsValidationException(Options.DefaultName, typeof(TOptions), failures);
        }
    }

    static List<string> GetFailures(IConfigurationSection configuration)
    {
        var failures = new List<string>();
        foreach (var slot in (string[])["Connection", "Identity"])
        {
            var http = configuration.GetSection($"{slot}:Http");
            AddFailure(http, "resolution", failures);
            AddFailure(http.GetSection("Authentication"), "token", failures);
        }

        return failures;
    }

    static void AddFailure(IConfigurationSection endpoint, string endpointKind, List<string> failures)
    {
        if (endpoint.GetChildren().Any(section => section.Key.Equals("StrictTransport", StringComparison.OrdinalIgnoreCase) &&
            (!bool.TryParse(section.Value, out var enabled) || !enabled)))
        {
            failures.Add($"{endpoint.Path}:StrictTransport was removed. Remove this setting and use the final HTTPS {endpointKind} endpoint; enable {endpoint.Path}:AllowLoopbackHttp only for local HTTP.");
        }
    }
}
