// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET11_0_OR_GREATER
namespace Cratis.Arc.Commands.for_CommandPipeline;

public class when_a_tuple_contains_a_native_union_that_selects_a_tuple : given.a_native_union_pipeline
{
    readonly List<object> _handled = [];
    Recorded _inner;

    void Establish()
    {
        _inner = new("inner");
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>())
            .Returns(call =>
            {
                _handled.Add(call[1]);
                return CommandResult.Success(_correlationId);
            });
    }

    async Task Because() => await Run(new TupleWithNested(_recorded, new Nested((_receipt, _inner))));

    [Fact] void should_return_the_unhandled_element_of_the_selected_tuple() => _result.ResponseValue.ShouldEqual(_receipt);
    [Fact] void should_handle_the_outer_and_the_inner_value_in_order() => _handled.ShouldContainOnly(_recorded, _inner);
    [Fact] void should_handle_the_outer_value_first() => _handled[0].ShouldEqual(_recorded);
    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
}
#endif
