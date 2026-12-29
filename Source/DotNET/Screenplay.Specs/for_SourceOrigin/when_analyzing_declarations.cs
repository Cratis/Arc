// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_SourceOrigin;

public class when_analyzing_declarations : Specification
{
    const string Declarations = """
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Events;

        namespace Library.Ordering.Placing;

        [EventType]
        public partial record OrderPlaced(string Reference);

        [Command]
        public record PlaceOrder(string Reference)
        {
            public OrderPlaced Handle() => new(Reference);
        }
        """;

    const string OtherPart = """
        namespace Library.Ordering.Placing;

        public partial record OrderPlaced;
        """;

    ApplicationModelAnalysis _analysis;
    CommandModel _command;
    EventModel _event;

    void Because()
    {
        _analysis = Analyzed.Source(("Library/Ordering/Placing/Placing.cs", Declarations), ("Library/Ordering/Placing/Also.cs", OtherPart));
        _command = _analysis.Slice().Commands.Single();
        _event = _analysis.Slice().Events.Single();
    }

    [Fact] void should_keep_the_symbol_of_the_command() => _command.DeclaredAt.Identity.ShouldEqual("T:Library.Ordering.Placing.PlaceOrder");
    [Fact] void should_keep_the_file_of_the_command() => _command.DeclaredAt.Tree!.FilePath.ShouldEqual("Library/Ordering/Placing/Placing.cs");
    [Fact] void should_keep_the_symbol_of_the_event() => _event.DeclaredAt.Identity.ShouldEqual("T:Library.Ordering.Placing.OrderPlaced");
    [Fact] void should_take_the_part_in_the_first_path_of_a_partial_event() => _event.DeclaredAt.Tree!.FilePath.ShouldEqual("Library/Ordering/Placing/Also.cs");
    [Fact] void should_not_make_a_model_differ_from_one_without_an_origin() => (_event with { DeclaredAt = default }).ShouldEqual(_event);
    [Fact] void should_not_change_the_hash_of_a_model() => (_event with { DeclaredAt = default }).GetHashCode().ShouldEqual(_event.GetHashCode());
    [Fact] void should_equal_the_origin_of_another_declaration() => _command.DeclaredAt.ShouldEqual(_event.DeclaredAt);
}
