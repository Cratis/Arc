// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

/// <summary>
/// An attribute the application wrote composes its gate in code, so it is reported instead of being dropped silently.
/// </summary>
public class from_a_gate_attribute_the_application_wrote : a_generated_document
{
    const string Declarations = """
        public class Plus : Audience;

        [AttributeUsage(AttributeTargets.Class)]
        public sealed class ScopeGateAttribute(string scope) : Attribute, IAvailabilityAttribute
        {
            public string Scope { get; } = scope;

            public AvailabilityTerm Term => null!;
        }

        [ScopeGate("Library.Fleet.DataQuality")]
        public class Feature : AvailabilityScope;

        [Command]
        [AvailableFor<Plus>]
        [ScopeGate("ResetScore")]
        public record ResetScore(VesselId Vessel)
        {
            public ScoreReset Handle() => new(Vessel);
        }

        [ReadModel]
        [ScopeGate("Vessel")]
        public abstract record Vessel(Guid VesselId, string Name)
        {
            public static Vessel? VesselByKey(Guid vesselId) => null;
        }
        """;

    void Because() => Generate(
        ("Library/Hosts.cs", AvailabilitySources.TypedLibraries),
        (AvailabilitySources.Path, AvailabilitySources.With(Declarations)));

    [Fact] void should_warn_about_the_scope_marker() => Warnings("Library.Fleet.DataQuality.Feature").ShouldEqual(1);
    [Fact] void should_warn_about_the_command() => Warnings("Library.Fleet.DataQuality.ResetScore").ShouldEqual(1);
    [Fact] void should_warn_about_the_abstract_read_model() => Warnings("Library.Fleet.DataQuality.Vessel").ShouldEqual(1);
    [Fact] void should_warn_about_nothing_else() => Result.Diagnostics.Count(_ => _.Code == "SP0080").ShouldEqual(3);
    [Fact] void should_keep_the_gate_it_can_read() => Result.Source.Split("available for Plus").Length.ShouldEqual(2);

    int Warnings(string type) => Result.Diagnostics.Count(_ => _.Code == "SP0080" && _.Message.Contains("ScopeGateAttribute") && _.Message.Contains($"'{type}'"));
}
