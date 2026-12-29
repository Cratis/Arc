// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given;

/// <summary>
/// A rendered scenario whose values are named by static readonly fields.
/// </summary>
public class a_scenario_with_hoisted_values : for_ScreenplayGenerator.given.a_generated_document
{
    protected const string NameField = "static readonly BookingName _name = new BookingName(\"Summer trip\");";
    protected const string ReferenceField = "static readonly Guid _reference = Guid.Parse(\"9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d\");";
    protected const string TagsField = "static readonly string[] _tags = [\"sun\", \"sea\"];";
    protected const string NameConcept = "public record BookingName(string Value) : ConceptAs<string>(Value);";

    protected string Scenario = """
        using System.Collections.Generic;
        using System.Globalization;
        using System.Linq;
        using Bookings.Common;
        using Cratis.Arc.Chronicle.Testing.Commands;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Specifications;
        using Xunit;

        namespace Bookings.Trips.Booking.Book.when_a_trip_is_booked;

        public class when_a_trip_is_booked : Specification
        {
            readonly CommandScenario<Book> _scenario = new();
            static readonly BookingId _id = new BookingId(Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"));
        """ + $"\n    {NameField}\n    {ReferenceField}\n    {TagsField}\n" + """
            static readonly DateOnly _starts = DateOnly.Parse("2026-07-01", CultureInfo.InvariantCulture);
            static readonly DateTimeOffset _due = DateTimeOffset.Parse("2026-06-01T12:00:00Z", CultureInfo.InvariantCulture);
            CommandResult _result = null!;

            async Task Because() => _result = await _scenario.Execute(new Book(_id, _name, _reference, _starts, _due, _tags));

            [Fact] void should_succeed() => _result.ShouldBeSuccessful();
            [Fact] async Task should_have_appended_trip_booked() => await _scenario.ShouldHaveAppendedEvent<Book, TripBooked>(_id, @event => @event.Name == _name && @event.Reference == _reference && @event.Starts == _starts && @event.Due == _due && (@event.Tags is { } actualTags && actualTags.SequenceEqual(_tags)));
        }
        """;

    protected string Common = """
        using System.Collections.Generic;

        namespace Bookings.Common;

        public record BookingId(Guid Value) : EventSourceId<Guid>(Value);
        """ + $"\n{NameConcept}\n";

    protected string Slice = """
        using System.Collections.Generic;
        using Bookings.Common;

        namespace Bookings.Trips.Booking.Book;

        [Command]
        public record Book(BookingId Id, BookingName Name, Guid Reference, DateOnly Starts, DateTimeOffset Due, IEnumerable<string> Tags)
        {
            public TripBooked Handle() => new(Name, Reference, Starts, Due, Tags);
        }

        [EventType]
        public record TripBooked(BookingName Name, Guid Reference, DateOnly Starts, DateTimeOffset Due, IEnumerable<string> Tags);
        """;

    protected MarkedScenarioValues? MarkedValues;
    protected SpecificationModel? Specification;

    protected void GenerateScenario()
    {
        Generate(
            new ScreenplayOptions { Domain = "Bookings", Module = "Bookings", SegmentsToSkip = 1, AuthoringOnlyConstructs = true, MarkedScenarioValues = MarkedValues },
            [
                ("Library/Common/Types.cs", Common),
                ("Library/Trips/Booking/Book/Book.cs", Slice),
                ("Library/Trips/Booking/Book/when_a_trip_is_booked.cs", Scenario),
                ("Library/Support.cs", RenderedEnumCommandSources.Support),
                (IntegrationTesting.Path, IntegrationTesting.Source)
            ]);
        Specification = Result.Model.Slices.SelectMany(slice => slice.Specifications).SingleOrDefault();
    }

    protected bool IsUnread => Specification is null && Result.Diagnostics.Any(diagnostic => diagnostic.Code == "SP0039");
}
