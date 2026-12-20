// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET11_0_OR_GREATER
using Cratis.Arc.Commands.ModelBound;

namespace Cratis.Arc.Commands.for_CommandPipeline;

public class when_a_tuple_contains_a_native_union_that_selects_a_tuple_with_reflection_disabled : given.a_native_union_pipeline
{
    Recorded _inner;

    async Task Because()
    {
        if (CommandUnionFeatureSwitches.ReflectionIsSupported)
        {
            await for_CommandUnionMetadata.given.union_reflection_disabled_process.Run(GetType());
            return;
        }

        _inner = new("inner");
        await Run(new Command(_recorded, new Nested((_receipt, _inner))));
    }

    [Fact]
    void should_return_the_generated_result_of_the_remaining_value()
    {
        if (CommandUnionFeatureSwitches.ReflectionIsSupported) return; // The isolated process runs the assertions.
        _result.ShouldBeOfExactType<CommandResult<Receipt>>();
        CommandResultFactories.For(typeof(Receipt))!.Method.DeclaringType!.Namespace.ShouldEqual("Cratis.Arc.Commands.Generated");
    }

    [Fact]
    void should_handle_the_inner_value_once()
    {
        if (CommandUnionFeatureSwitches.ReflectionIsSupported) return;
        _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _inner);
    }

    [Fact]
    void should_succeed()
    {
        if (CommandUnionFeatureSwitches.ReflectionIsSupported) return;
        _result.IsSuccess.ShouldBeTrue();
    }

    [Command]
    public record Command(Recorded Event, Nested Value)
    {
        public (Recorded, Nested) Handle() => (Event, Value);
    }
}
#endif
