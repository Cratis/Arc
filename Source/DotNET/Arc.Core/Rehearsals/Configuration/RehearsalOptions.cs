// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents the default <see cref="IRehearsalOptions{TOptions}"/>, reading the named options of each rehearsal.
/// </summary>
/// <typeparam name="TOptions">The type of the options.</typeparam>
/// <param name="monitor">The <see cref="IOptionsMonitor{TOptions}"/> holding the named options.</param>
/// <param name="rehearsals">The <see cref="IRehearsalAccessor"/> giving the rehearsal of the current work.</param>
[IgnoreConvention]
public class RehearsalOptions<TOptions>(IOptionsMonitor<TOptions> monitor, IRehearsalAccessor rehearsals) : IRehearsalOptions<TOptions>
    where TOptions : class
{
    /// <inheritdoc/>
    public TOptions Current => For(rehearsals.Current.Name);

    /// <inheritdoc/>
    public TOptions For(RehearsalName? rehearsal) => monitor.Get(RehearsalOptionsNames.For(rehearsal));
}
