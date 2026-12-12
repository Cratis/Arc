// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.Configuration.for_RehearsalConfigurationReport;

public class when_reporting_at_startup : given.a_rehearsal_configuration
{
    IEnumerable<(RehearsalName Rehearsal, RehearsalIntegration Integration)> _fallingBack;

    protected override void Register(IServiceCollection services)
    {
        services.AddPerRehearsal("PartnerApi", (_, section) => new PartnerClient(section["BaseUrl"]!));
        services.AddRehearsalOptions<PartnerApiOptions>("Mail", (_, _) => { });
    }

    void Because() => _fallingBack = [.. _services.GetRequiredService<RehearsalConfigurationReport>().FallingBackToProduction()];

    [Fact]
    void should_list_each_integration_without_a_value_of_its_own_in_each_rehearsal() =>
        _fallingBack.Select(_ => $"{_.Rehearsal.Value}:{_.Integration.Section}").ShouldContainOnly("Demo:PartnerApi", "Demo:Mail", "Staging:Mail");
}
