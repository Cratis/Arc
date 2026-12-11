// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents the default <see cref="IRehearsalInstances{TService}"/>, creating each instance once from the configuration of its rehearsal.
/// </summary>
/// <typeparam name="TService">The type of the service.</typeparam>
/// <param name="services">The <see cref="IServiceProvider"/> handed to the factory.</param>
/// <param name="registration">The <see cref="RehearsalInstanceRegistration{TService}"/> holding the section and the factory.</param>
/// <param name="configuration">The <see cref="IRehearsalConfiguration"/>.</param>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="accessor">The <see cref="IRehearsalAccessor"/> giving the rehearsal of the current work.</param>
[IgnoreConvention]
public sealed class RehearsalInstances<TService>(
    IServiceProvider services,
    RehearsalInstanceRegistration<TService> registration,
    IRehearsalConfiguration configuration,
    IRehearsals rehearsals,
    IRehearsalAccessor accessor) : IRehearsalInstances<TService>, IAsyncDisposable, IDisposable
    where TService : class
{
    const string ProductionKey = "";

    readonly ConcurrentDictionary<string, Instance> _instances = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public TService Current => For(accessor.Current.Name);

    /// <inheritdoc/>
    public TService For(RehearsalName? rehearsal)
    {
        if (rehearsal is not null && !rehearsals.TryGet(rehearsal.Value, out _))
        {
            throw new RehearsalNotAllowed(RehearsalRefusal.Undeclared, rehearsal.Value);
        }

        return _instances.GetOrAdd(rehearsal?.Value ?? ProductionKey, static (_, state) => new(() => state.Owner.Create(state.Rehearsal)), (Owner: this, Rehearsal: rehearsal)).Value;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var instance in Created())
        {
            (instance as IDisposable)?.Dispose();
        }

        _instances.Clear();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var instance in Created())
        {
            switch (instance)
            {
                case IAsyncDisposable asyncDisposable:
                    await asyncDisposable.DisposeAsync();
                    break;
                case IDisposable disposable:
                    disposable.Dispose();
                    break;
            }
        }

        _instances.Clear();
    }

    TService[] Created() => [.. _instances.Values.Where(_ => _.IsValueCreated).Select(_ => _.Value)];

    TService Create(RehearsalName? rehearsal) =>
        registration.Factory(services, configuration.For(rehearsal).GetSection(registration.Section));

    /// <summary>
    /// Holds one instance, created once on first use. Used instead of <see cref="Lazy{T}"/>, whose type parameter
    /// requires a public parameterless constructor to be kept for trimming.
    /// </summary>
    /// <param name="factory">The factory creating the instance.</param>
    sealed class Instance(Func<TService> factory)
    {
        readonly Lock _lock = new();
        TService? _value;

        /// <summary>
        /// Gets a value indicating whether the instance has been created.
        /// </summary>
        public bool IsValueCreated => Volatile.Read(ref _value) is not null;

        /// <summary>
        /// Gets the instance, creating it on first use.
        /// </summary>
        public TService Value
        {
            get
            {
                var value = Volatile.Read(ref _value);
                if (value is not null)
                {
                    return value;
                }

                lock (_lock)
                {
                    value = _value ?? factory();
                    Volatile.Write(ref _value, value);
                    return value;
                }
            }
        }
    }
}
