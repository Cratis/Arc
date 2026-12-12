// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents how the instances of a service are created per rehearsal.
/// </summary>
/// <typeparam name="TService">The type of the service.</typeparam>
/// <param name="Section">The configuration section the service is created from.</param>
/// <param name="Factory">Creates the service from the section as its rehearsal sees it.</param>
public record RehearsalInstanceRegistration<TService>(string Section, Func<IServiceProvider, IConfiguration, TService> Factory)
    where TService : class;
