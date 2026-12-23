// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_an_unproven_comparison : a_uuid_event_predicate
{
    const string TransformingConstructor = "public record ProjectId : ConceptAs<Guid> { public ProjectId(Guid value) : base(value == Guid.Empty ? Guid.NewGuid() : value) { } }";
    const string TransformingOperator = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value) { public static explicit operator ProjectId(Guid value) => new(Guid.Empty); }";
    const string AuthoredExtraction = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value) { public static implicit operator Guid(ProjectId id) => Guid.Empty; }";
    const string AuthoredEquality = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value) { public virtual bool Equals(ProjectId? other) => false; public override int GetHashCode() => 0; }";
    const string InheritedOperator = """
        public record BaseId(Guid Value) : ConceptAs<Guid>(Value) { public static explicit operator BaseId(Guid value) => new(value); }
        public record ProjectId(Guid Value) : BaseId(Value);
        """;

    [Theory]
    [InlineData($"@event.Id == {Constructed}", TransformingConstructor)]
    [InlineData($"@event.Id == (ProjectId){Parsed}", TransformingOperator)]
    [InlineData($"@event.Id == {Parsed}", AuthoredExtraction)]
    [InlineData($"@event.Id == {Constructed}", AuthoredEquality)]
    [InlineData($"@event.Id == (object){Constructed}", Concept)]
    [InlineData($"@event.Id == new OtherId({Parsed})", $"{Concept} public record OtherId(Guid Value) : ConceptAs<Guid>(Value);")]
    [InlineData($"@event.Id == (ProjectId){Parsed}", InheritedOperator)]
    public void should_not_state_a_comparison_that_may_not_compare_the_uuid(string predicate, string declarations)
    {
        GenerateExpectation(predicate, "ProjectId", declarations);
        AssertRefused();
        AssertNoUuidDisclosed();
    }
}
