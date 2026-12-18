// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

/// <summary>
/// A signal with no prior signal within the interval invokes the callback at once.
/// </summary>
public class and_the_interval_has_elapsed : given.a_debouncer
{
    void Because() => _debouncer.Signal();

    [Fact] void should_invoke_the_callback_once() => Invocations.ShouldEqual(1);
}
