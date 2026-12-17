// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET11_0_OR_GREATER
namespace Cratis.Arc.Commands.for_CommandPipeline;

public class when_a_tuple_contains_a_native_union_that_selects_a_tuple : given.a_native_union_pipeline
{
    Recorded _inner = new("inner");

    async Task Because() => await Run(new TupleWithNested(_recorded, new Nested((_receipt, _inner))));

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_unhandled_element_of_the_selected_tuple() => _result.ResponseValue.ShouldEqual(_receipt);
    [Fact] void should_handle_the_outer_event_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _recorded);
    [Fact] void should_handle_the_inner_event_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _inner);
}
#endif
