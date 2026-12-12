// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents the <see cref="IConfigureNamedOptions{TOptions}"/> that binds options from a section as production or a rehearsal sees it.
/// </summary>
/// <typeparam name="TOptions">The type of the options.</typeparam>
/// <param name="section">The configuration section the options are bound from.</param>
/// <param name="bind">Binds the options from the section.</param>
/// <param name="configuration">The <see cref="IRehearsalConfiguration"/>.</param>
[IgnoreConvention]
public class ConfigureRehearsalOptions<TOptions>(string section, Action<TOptions, Microsoft.Extensions.Configuration.IConfiguration> bind, IRehearsalConfiguration configuration) : IConfigureNamedOptions<TOptions>
    where TOptions : class
{
    /// <inheritdoc/>
    public void Configure(TOptions options) => Configure(Options.DefaultName, options);

    /// <inheritdoc/>
    public void Configure(string? name, TOptions options)
    {
        var rehearsal = RehearsalOptionsNames.RehearsalOf(name);
        if (rehearsal is null && !string.Equals(name ?? Options.DefaultName, Options.DefaultName, StringComparison.Ordinal))
        {
            return;
        }

        bind(options, configuration.For(rehearsal).GetSection(section));
    }
}
