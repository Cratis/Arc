// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using VerifyCS = Cratis.Arc.Chronicle.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.Chronicle.CodeAnalysis.ReactorCommandPipelineExecuteOnceOnlyAnalyzer>;

namespace Cratis.Arc.Chronicle.CodeAnalysis.for_ReactorCommandPipelineExecuteOnceOnlyAnalyzer.when_analyzing_reactor_methods;

public class and_a_handler_calls_execute_received_at : Specification
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(async () => await VerifyCS.VerifyAnalyzerAsync(@"
using System;
using System.Threading.Tasks;
using Cratis.Arc.Chronicle.Reactors;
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
    public Task Reserve(BookReserved @event, EventContext context) =>
        {|#0:pipeline.ExecuteReceivedAt(new DecreaseStock(@event.Isbn), context.Occurred)|};
}

[ExecuteCommandsAtEventTime]
public class StockKeepingAtEventTime(ICommandPipeline pipeline, IServiceProvider services) : IReactor
{
    public Task ReserveAtEventTime(BookReserved @event, EventContext context) =>
        {|#1:CommandPipelineReceiptExtensions.ExecuteReceivedAt(pipeline, new DecreaseStock(@event.Isbn), services, context.Occurred)|};

    public DecreaseStock Sell(BookSold @event) => new(@event.Isbn);
}
",
        [MetadataReference.CreateFromFile(typeof(IServiceProvider).Assembly.Location)],
        VerifyCS.Diagnostic("ARCCHR0006").WithSeverity(DiagnosticSeverity.Warning).WithLocation(0).WithArguments("Reserve"),
        VerifyCS.Diagnostic("ARCCHR0006").WithSeverity(DiagnosticSeverity.Warning).WithLocation(1).WithArguments("ReserveAtEventTime")));

    [Fact] void should_warn_on_manual_calls_regardless_of_the_event_time_opt_in() => _result.ShouldBeNull();
}
