// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = Cratis.Arc.Chronicle.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.Chronicle.CodeAnalysis.ReactorCommandPipelineExecuteOnceOnlyAnalyzer>;

namespace Cratis.Arc.Chronicle.CodeAnalysis.for_ReactorCommandPipelineExecuteOnceOnlyAnalyzer.when_replay_is_handled_deliberately;

public class and_a_handler_calls_execute_received_at : Specification
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(async () => await VerifyCS.VerifyAnalyzerAsync(@"
using System.Threading.Tasks;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reactors;

[EventType]
public record BookReserved(string Isbn);
[EventType]
public record BookSold(string Isbn);
public record DecreaseStock(string Isbn);

public class StockKeeping(ICommandPipeline pipeline) : IReactor
{
    [OnceOnly]
    public Task Reserve(BookReserved @event, EventContext context) =>
        pipeline.ExecuteReceivedAt(new DecreaseStock(@event.Isbn), context.Occurred);

    public Task Sell(BookSold @event, EventContext context) =>
        pipeline.ExecuteReceivedAt(new DecreaseStock(@event.Isbn), context.Occurred);

    [Replay]
    public Task ReplaySale(BookSold @event) => Task.CompletedTask;
}
"));

    [Fact] void should_not_warn_when_a_handler_declares_what_replay_should_do() => _result.ShouldBeNull();
}
