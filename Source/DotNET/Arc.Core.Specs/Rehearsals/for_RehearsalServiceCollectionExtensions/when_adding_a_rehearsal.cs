// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals.for_RehearsalServiceCollectionExtensions;

public class when_adding_a_rehearsal : Specification
{
    IServiceCollection _services;
    RehearsalDefinition _rehearsal;

    void Establish() => _services = new ServiceCollection();

    void Because()
    {
        _services.AddRehearsal("Staging", _ => _
            .Description("Against partners' test systems")
            .Grants("Preview")
            .Suspends("Payments/Settlement")
            .Chronicle(c => c.AllowMerge()));
        _services.AddRehearsalServices();
        _services.BuildServiceProvider().GetRequiredService<IRehearsals>().TryGet("STAGING", out _rehearsal);
    }

    [Fact] void should_find_the_rehearsal_without_regard_to_case() => _rehearsal.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_keep_the_description() => _rehearsal.Description.ShouldEqual("Against partners' test systems");
    [Fact] void should_keep_the_granted_audiences() => _rehearsal.Grants.ShouldContainOnly("Preview");
    [Fact] void should_keep_the_suspended_parts() => _rehearsal.Suspends.ShouldContainOnly("Payments/Settlement");
    [Fact] void should_allow_merging() => _rehearsal.Chronicle.AllowMerge.ShouldBeTrue();
}
