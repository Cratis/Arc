// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryEmissionGuards.when_guarding;

public class and_a_guard_is_unavailable : given.all_dependencies
{
    [Theory]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable, null, ObservableQueryEmissionVerdict.Unavailable)]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable, ObservableQueryEmissionVerdict.Suppress, ObservableQueryEmissionVerdict.Unavailable)]
    [InlineData(ObservableQueryEmissionVerdict.Suppress, ObservableQueryEmissionVerdict.Unavailable, ObservableQueryEmissionVerdict.Unavailable)]
    [InlineData(ObservableQueryEmissionVerdict.Unavailable, ObservableQueryEmissionVerdict.DenyAndTerminate, ObservableQueryEmissionVerdict.DenyAndTerminate)]
    async Task should_resolve_the_strongest_verdict(ObservableQueryEmissionVerdict first, ObservableQueryEmissionVerdict? second, ObservableQueryEmissionVerdict expected)
    {
        _first.Verdict = first;
        if (second is { } verdict)
        {
            _second.Verdict = verdict;
            DiscoverGuards(typeof(FirstGuard), typeof(SecondGuard));
        }
        else
        {
            DiscoverGuards(typeof(FirstGuard));
        }

        (await _guards.Guard(_context)).ShouldEqual(expected);
    }
}
