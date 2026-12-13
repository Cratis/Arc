// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;
using Cratis.Types;

namespace Cratis.Arc;

/// <summary>
/// Internal properties.
/// </summary>
internal static class Internals
{
    /// <summary>
    /// Gets the name of the meter used by the Arc.
    /// </summary>
    internal const string MeterName = WellKnownDiagnostics.MeterName;

    /// <summary>
    /// Gets the name of the activity source used by the Arc.
    /// </summary>
    internal const string ActivitySourceName = WellKnownDiagnostics.ActivitySourceName;
    static IServiceProvider? _serviceProvider;
    static ITypes? _types;
    static IDerivedTypes? _derivedTypes;

    /// <summary>
    /// Internal: The service provider.
    /// </summary>
    /// <exception cref="ServiceProviderNotConfigured">Thrown if the service provider has not been configured.</exception>
    internal static IServiceProvider ServiceProvider
    {
        get => _serviceProvider ?? throw new ServiceProviderNotConfigured();
        set => _serviceProvider = value;
    }

    /// <summary>
    /// Internal: The types.
    /// </summary>
    /// <exception cref="TypeDiscoverySystemNotConfigured">Thrown if the type discovery system has not been configured.</exception>
    internal static ITypes Types
    {
        get => _types ?? throw new TypeDiscoverySystemNotConfigured();
        set => _types = value;
    }

    /// <summary>
    /// Gets the types or default if not configured.
    /// </summary>
    internal static ITypes? TypesOrDefault => _types;

    /// <summary>
    /// Internal: The derived types.
    /// </summary>
    /// <exception cref="DerivedTypesSystemNotConfigured">Thrown if the derived types system has not been configured.</exception>
    internal static IDerivedTypes DerivedTypes
    {
        get => _derivedTypes ?? throw new DerivedTypesSystemNotConfigured();
        set => _derivedTypes = value;
    }

    /// <summary>
    /// Gets the derived types or default if not configured.
    /// </summary>
    internal static IDerivedTypes? DerivedTypesOrDefault => _derivedTypes;
}