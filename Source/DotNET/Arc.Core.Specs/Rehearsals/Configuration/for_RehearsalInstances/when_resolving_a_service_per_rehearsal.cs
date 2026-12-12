// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.Configuration.for_RehearsalInstances;

public class when_resolving_a_service_per_rehearsal : given.a_rehearsal_configuration
{
    PartnerClient _production;
    PartnerClient _staging;
    PartnerClient _stagingAgain;
    Exception _undeclared;

    protected override void Register(IServiceCollection services) =>
        services.AddPerRehearsal("PartnerApi", (_, section) => new PartnerClient(section["BaseUrl"]!));

    void Because()
    {
        _production = _services.GetRequiredService<PartnerClient>();
        InStaging();
        _staging = _services.GetRequiredService<PartnerClient>();
        _stagingAgain = _services.GetRequiredService<IRehearsalInstances<PartnerClient>>().For("staging");
        _undeclared = Catch.Exception(() => _services.GetRequiredService<IRehearsalInstances<PartnerClient>>().For("Unknown"));
    }

    [Fact] void should_create_production_from_production_configuration() => _production.BaseUrl.ShouldEqual("https://api.partner.com");
    [Fact] void should_create_the_rehearsal_from_its_configuration() => _staging.BaseUrl.ShouldEqual("https://sandbox.partner.com");
    [Fact] void should_keep_one_instance_per_rehearsal() => _stagingAgain.ShouldBeSame(_staging);
    [Fact] void should_refuse_an_undeclared_rehearsal() => _undeclared.ShouldBeOfExactType<RehearsalNotAllowed>();
}
