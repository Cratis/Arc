// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

/// <summary>
/// A typed gate on a read model gates its query.
/// </summary>
public class from_a_read_model_gated_to_an_availability : a_generated_document
{
    const string Declarations = """
        public class DataQuality : AvailabilityBlock
        {
            protected override IReadOnlyList<AvailabilityTerm> Lines => [];
        }

        [ReadModel]
        [Available<DataQuality>]
        public record QualityScores(Guid VesselId, int Score)
        {
            public static IEnumerable<QualityScores> All() => [];
        }
        """;

    void Because() => Generate(("Library/Hosts.cs", AvailabilitySources.TypedLibraries), (AvailabilitySources.Path, AvailabilitySources.With(Declarations)));

    [Fact] void should_declare_the_availability() => Result.Source.ShouldContain("availability DataQuality");
    [Fact] void should_gate_the_query() => Result.Source.ShouldContain("available with DataQuality");
    [Fact] void should_not_warn_about_the_block() => Result.Diagnostics.Where(_ => _.Code == "SP0081").ShouldBeEmpty();
    [Fact] void should_compile_round_trip_and_bind() => AssertDocument();
}
