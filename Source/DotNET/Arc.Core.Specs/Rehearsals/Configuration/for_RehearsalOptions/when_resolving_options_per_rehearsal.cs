// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals.Configuration.for_RehearsalOptions;

public class when_resolving_options_per_rehearsal : given.a_rehearsal_configuration
{
    PartnerApiOptions _staging;
    PartnerApiOptions _demo;
    PartnerApiOptions _production;
    PartnerApiOptions _plain;

    protected override void Register(IServiceCollection services) =>
        services.AddRehearsalOptions<PartnerApiOptions>("PartnerApi", (options, section) =>
        {
            options.BaseUrl = section["BaseUrl"] ?? string.Empty;
            options.Timeout = int.Parse(section["Timeout"] ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        });

    void Because()
    {
        var options = _services.GetRequiredService<IRehearsalOptions<PartnerApiOptions>>();
        _production = options.Current;
        InStaging();
        _staging = options.Current;
        _demo = options.For("Demo");
        _plain = _services.GetRequiredService<IOptions<PartnerApiOptions>>().Value;
    }

    [Fact] void should_override_for_the_rehearsal() => _staging.BaseUrl.ShouldEqual("https://sandbox.partner.com");
    [Fact] void should_fall_back_to_production_for_what_the_rehearsal_does_not_set() => _staging.Timeout.ShouldEqual(30);
    [Fact] void should_use_production_in_a_rehearsal_that_sets_nothing() => _demo.BaseUrl.ShouldEqual("https://api.partner.com");
    [Fact] void should_bind_production_without_a_rehearsal() => _production.BaseUrl.ShouldEqual("https://api.partner.com");
    [Fact] void should_keep_plain_options_on_production() => _plain.BaseUrl.ShouldEqual("https://api.partner.com");
}
