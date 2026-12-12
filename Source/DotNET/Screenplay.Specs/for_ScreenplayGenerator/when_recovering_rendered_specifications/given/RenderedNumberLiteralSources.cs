// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;

/// <summary>Captures both rendered specifications of NumberLiteralsCorpus.ExactLiteralsV11 and their authored document.</summary>
public static class RenderedNumberLiteralSources
{
    public const string Document = """
        domain Numbers

        concept RecordId : Uuid
        module Numbers
          feature Recording
            slice StateChange Record
              command RecordLiterals
                id RecordId identifier
                produces event NumbersRecorded
                  for id
                  largest Int = 9007199254740991
                  smallest Int = -9007199254740991
                  whole Int = 1234567890123456
                  fraction Decimal = 0.10000000000000002
              command RecordInputs
                id RecordId identifier
                largest Int
                smallest Int
                whole Int
                fraction Decimal
                produces NumbersRecorded
                  for id
                  largest = largest
                  smallest = smallest
                  whole = whole
                  fraction = fraction
              specification LiteralValues
                when RecordLiterals
                  id = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                then NumbersRecorded
                  for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                  largest = 9007199254740991
                  smallest = -9007199254740991
                  whole = 1234567890123456
                  fraction = 0.10000000000000002
              specification InputValues
                when RecordInputs
                  id = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                  largest = 9007199254740991
                  smallest = -9007199254740991
                  whole = 1234567890123456
                  fraction = 0.10000000000000002
                then NumbersRecorded
                  for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                  largest = 9007199254740991
                  smallest = -9007199254740991
                  whole = 1234567890123456
                  fraction = 0.10000000000000002
        """;

    public const string Common = """
        using Cratis.Chronicle.Keys;

        namespace Numbers.Common;

        /// <summary>
        /// Represents record id.
        /// </summary>
        /// <param name="Value">The underlying value.</param>
        public record RecordId(Guid Value) : EventSourceId<Guid>(Value), IGeneratable<RecordId>
        {
            /// <summary>
            /// Represents an unset record id.
            /// </summary>
            public static readonly RecordId NotSet = new(Guid.Empty);

            /// <summary>
            /// Creates a record id using its modeled generation rule.
            /// </summary>
            /// <returns>The generated concept.</returns>
            public static RecordId New() => new(GenerateValue.Uuid());

            /// <summary>
            /// Converts a value to RecordId.
            /// </summary>
            /// <param name="value">The underlying value.</param>
            /// <returns>The concept wrapping the value.</returns>
            public static implicit operator RecordId(Guid value) => new(value);
        }
        """;

    public const string Slice = """
        using Numbers.Common;

        namespace Numbers.Numbers.Recording.Record;

        /// <summary>
        /// Represents the RecordLiterals command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [AllowAnonymous]
        public record RecordLiterals(RecordId Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the RecordLiterals command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public NumbersRecorded Handle() => new(9007199254740991L, -9007199254740991L, 1234567890123456L, 0.10000000000000002m);
        }

        /// <summary>
        /// Represents the RecordInputs command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Largest">The largest.</param>
        /// <param name="Smallest">The smallest.</param>
        /// <param name="Whole">The whole.</param>
        /// <param name="Fraction">The fraction.</param>
        [Command]
        [AllowAnonymous]
        public record RecordInputs(RecordId Id, long Largest, long Smallest, long Whole, decimal Fraction) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the RecordInputs command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public NumbersRecorded Handle() => new(Largest, Smallest, Whole, Fraction);
        }

        /// <summary>
        /// Records that numbers recorded.
        /// </summary>
        /// <param name="Largest">The largest.</param>
        /// <param name="Smallest">The smallest.</param>
        /// <param name="Whole">The whole.</param>
        /// <param name="Fraction">The fraction.</param>
        [EventType]
        public record NumbersRecorded(long Largest, long Smallest, long Whole, decimal Fraction);
        """;

    public const string InputValues = """
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Numbers.Common;
        using Xunit;

        namespace Numbers.Numbers.Recording.Record.when_input_values;

        /// <summary>
        /// Specifies input values.
        /// </summary>
        public class when_input_values : Specification, IDisposable
        {
            readonly CommandScenario<RecordInputs> _scenario = new();
            static readonly RecordId _id = new RecordId(Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"));
            static readonly long _largest = 9007199254740991L;
            static readonly long _smallest = -9007199254740991L;
            static readonly long _whole = 1234567890123456L;
            static readonly decimal _fraction = 0.10000000000000002m;
            CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RecordInputs(_id, _largest, _smallest, _whole, _fraction));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] async Task should_have_appended_numbers_recorded() => await _scenario.ShouldHaveAppendedEvent<RecordInputs, NumbersRecorded>(_id, @event => true);
            [Fact] async Task should_have_appended_numbers_recorded_with_largest() => await _scenario.ShouldHaveAppendedEvent<RecordInputs, NumbersRecorded>(_id, @event => @event.Largest == _largest);
            [Fact] async Task should_have_appended_numbers_recorded_with_smallest() => await _scenario.ShouldHaveAppendedEvent<RecordInputs, NumbersRecorded>(_id, @event => @event.Smallest == _smallest);
            [Fact] async Task should_have_appended_numbers_recorded_with_whole() => await _scenario.ShouldHaveAppendedEvent<RecordInputs, NumbersRecorded>(_id, @event => @event.Whole == _whole);
            [Fact] async Task should_have_appended_numbers_recorded_with_fraction() => await _scenario.ShouldHaveAppendedEvent<RecordInputs, NumbersRecorded>(_id, @event => @event.Fraction == _fraction);

            /// <inheritdoc/>
            public void Dispose() => _scenario.Dispose();
        }
        """;

    public const string LiteralValues = """
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Numbers.Common;
        using Xunit;

        namespace Numbers.Numbers.Recording.Record.when_literal_values;

        /// <summary>
        /// Specifies literal values.
        /// </summary>
        public class when_literal_values : Specification, IDisposable
        {
            readonly CommandScenario<RecordLiterals> _scenario = new();
            static readonly RecordId _id = new RecordId(Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"));
            CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RecordLiterals(_id));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] async Task should_have_appended_numbers_recorded() => await _scenario.ShouldHaveAppendedEvent<RecordLiterals, NumbersRecorded>(_id, @event => true);
            [Fact] async Task should_have_appended_numbers_recorded_with_largest() => await _scenario.ShouldHaveAppendedEvent<RecordLiterals, NumbersRecorded>(_id, @event => @event.Largest == 9007199254740991L);
            [Fact] async Task should_have_appended_numbers_recorded_with_smallest() => await _scenario.ShouldHaveAppendedEvent<RecordLiterals, NumbersRecorded>(_id, @event => @event.Smallest == -9007199254740991L);
            [Fact] async Task should_have_appended_numbers_recorded_with_whole() => await _scenario.ShouldHaveAppendedEvent<RecordLiterals, NumbersRecorded>(_id, @event => @event.Whole == 1234567890123456L);
            [Fact] async Task should_have_appended_numbers_recorded_with_fraction() => await _scenario.ShouldHaveAppendedEvent<RecordLiterals, NumbersRecorded>(_id, @event => @event.Fraction == 0.10000000000000002m);

            /// <inheritdoc/>
            public void Dispose() => _scenario.Dispose();
        }
        """;

    public static (string Path, string Text)[] Sources(string inputValues = InputValues, string slice = Slice) =>
    [
        ("Library/Common/RecordId.cs", Common),
        ("Library/Numbers/Recording/Record/Record.cs", slice),
        ("Library/Numbers/Recording/Record/when_input_values.cs", inputValues),
        ("Library/Numbers/Recording/Record/when_literal_values.cs", LiteralValues),
        ("Library/Support.cs", RenderedEnumCommandSources.Support),
        (IntegrationTesting.Path, IntegrationTesting.Source)
    ];
}
