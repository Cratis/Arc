// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.Configuration.for_RehearsalConfiguration;

public class when_reading_in_a_rehearsal : given.a_rehearsal_configuration
{
    IConfiguration _staging;
    IConfiguration _production;

    void Because()
    {
        var configuration = _services.GetRequiredService<IRehearsalConfiguration>();
        InStaging();
        _staging = configuration.Current;
        _production = configuration.For(null);
    }

    [Fact] void should_use_the_value_set_for_the_rehearsal() => _staging["PartnerApi:BaseUrl"].ShouldEqual("https://sandbox.partner.com");
    [Fact] void should_fall_back_to_production_for_a_value_it_does_not_set() => _staging["PartnerApi:Timeout"].ShouldEqual("30");
    [Fact] void should_leave_production_as_it_is() => _production["PartnerApi:BaseUrl"].ShouldEqual("https://api.partner.com");
    [Fact] void should_list_both_in_a_section() => _staging.GetSection("PartnerApi").GetChildren().Select(_ => _.Key).ShouldContainOnly("BaseUrl", "Timeout");
}
