// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_ReadModelKeyProviders.when_resolving;

public class and_there_is_nothing_to_warn_about : given.a_key_lookup
{
    void Because()
    {
        Resolve<OptedOutKey>(_system, false);
        Resolve<MarkedKey>(_system, null);
        Resolve<RefusingKey>(_system, null);
        Resolve<OrdinaryCallerKey>(_ordinary, null);
    }

    [Fact] void should_not_warn() => _logger.Warnings.ShouldBeEmpty();

    public sealed class OptedOutKey : SuppliesKey;

    public sealed class MarkedKey : SuppliesKey, IAcceptsAnyCaller;

    public sealed class OrdinaryCallerKey : SuppliesKey;

    public sealed class RefusingKey : IReadModelKeyProvider
    {
        public ReadModelKeyLookup Resolve(ReadModelKeyContext context) => ReadModelKeyLookup.Missing;
    }
}
