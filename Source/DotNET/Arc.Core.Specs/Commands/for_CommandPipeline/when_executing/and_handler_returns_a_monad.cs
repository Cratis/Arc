// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;
using MonadCatch = Cratis.Monads.Catch;
using None = OneOf.Types.None;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_monad : given.a_command_pipeline_and_a_handler_for_command
{
    [Theory]
    [InlineData("result success with no value")]
    [InlineData("result error without a success value")]
    [InlineData("result success with a value")]
    [InlineData("result error with a success value")]
    [InlineData("option some")]
    [InlineData("option none")]
    [InlineData("catch success with no value")]
    [InlineData("catch fault with no value")]
    [InlineData("catch success with a value")]
    [InlineData("catch fault with a value")]
    [InlineData("catch success with a value and error type")]
    [InlineData("catch typed error")]
    [InlineData("catch fault with a typed error alternative")]
    [InlineData("monad contract without OneOf")]
    public async Task should_return_the_active_case_as_the_typed_response(string scenario)
    {
        var exception = new InvalidOperationException("Operation failed");
        (object Monad, object Expected) response = scenario switch
        {
            "result success with no value" => (Result<string>.Success(), default(None)),
            "result error without a success value" => (Result<string>.Failed("error"), "error"),
            "result success with a value" => (Result<int, string>.Success(42), 42),
            "result error with a success value" => (Result<int, string>.Failed("error"), "error"),
            "option some" => (Option<int>.Some(42), 42),
            "option none" => (Option<int>.None(), default(None)),
            "catch success with no value" => (MonadCatch.Success(), default(None)),
            "catch fault with no value" => (MonadCatch.Faulted(exception), exception),
            "catch success with a value" => (Catch<int>.Success(42), 42),
            "catch fault with a value" => (Catch<int>.Faulted(exception), exception),
            "catch success with a value and error type" => (Catch<int, string>.Success(42), 42),
            "catch typed error" => (Catch<int, string>.Failed("error"), "error"),
            "catch fault with a typed error alternative" => (Catch<int, string>.Faulted(exception), exception),
            "monad contract without OneOf" => (new MonadValue(42), 42),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(response.Monad);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), response.Expected).Returns(false);

        var result = await _commandPipeline.Execute(_command, _serviceProvider, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.CorrelationId.ShouldEqual(_correlationId);
        result.GetType().ShouldEqual(typeof(CommandResult<>).MakeGenericType(response.Expected.GetType()));
        result.ResponsePayload.ShouldEqual(response.Expected);
    }

    sealed record MonadValue(object Value) : IMonadValue
    {
        public int CaseIndex => 0;
    }
}
