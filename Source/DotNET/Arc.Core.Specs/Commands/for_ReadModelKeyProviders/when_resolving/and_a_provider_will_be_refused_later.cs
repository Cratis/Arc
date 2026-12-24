// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_a_provider_will_be_refused_later : given.a_key_lookup
{
    void Because()
    {
        Resolve<UnmarkedKey>(_system, null);
        Resolve<UnmarkedKey>(_system, null);
        Resolve<UnmarkedKey>(_unauthenticated, null);
    }

    [Fact] void should_warn_once() => _logger.Warnings.Count.ShouldEqual(1);
    [Fact] void should_name_the_provider() => _logger.Warnings[0].ShouldContain(typeof(UnmarkedKey).FullName);
    [Fact] void should_name_the_command() => _logger.Warnings[0].ShouldContain(typeof(TheCommand).FullName);
    [Fact] void should_name_the_marker() => _logger.Warnings[0].ShouldContain(nameof(IAcceptsAnyCaller));
    [Fact] void should_name_the_setting() => _logger.Warnings[0].ShouldContain("Cratis:Arc:Command:RefuseUnidentifiedKeyProviderCallers");
    [Fact] void should_not_expose_the_key() => _logger.Warnings[0].Contains(Key, StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_not_expose_the_caller() => _logger.Warnings[0].Contains("[System]", StringComparison.Ordinal).ShouldBeFalse();

    public sealed class UnmarkedKey : SuppliesKey;
}
