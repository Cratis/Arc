// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;
using Microsoft.Extensions.DependencyInjection;
using static Cratis.Arc.Availability.given.TypedDeclarations;

namespace Cratis.Arc.Availability.for_RehearsalAvailability.given;

/// <summary>
/// A host declaring the rehearsal Staging, available for <see cref="Plus"/> and granting <see cref="Plus"/> in its own preset.
/// </summary>
public class a_rehearsal_available_for_plus : Availability.given.an_availability_host
{
    protected RehearsalDefinition _staging;
    protected bool _available;

    protected override string Environment => "Production";

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddRehearsal("Staging", _ => _.AvailableFor<Plus>().Grants("Plus"));

    protected ClaimsPrincipal Caller => new(new ClaimsIdentity([new Claim("sub", "alice")], "test"));

    void Establish() => _staging = _root.GetRequiredService<IRehearsals>().All.Single();

    protected async Task Decide() =>
        _available = await _scope.ServiceProvider.GetRequiredService<IRehearsalAvailability>().IsAvailableTo(Caller, _staging.Access.Availability);
}
