// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_converting_an_event_source : Specification
{
    [Theory]
    [InlineData("project", SpecificationValueKind.Text, "project")]
    [InlineData(42, SpecificationValueKind.Number, "42")]
    [InlineData(12.5, SpecificationValueKind.Number, "12.5")]
    [InlineData(true, SpecificationValueKind.Boolean, "true")]
    public void should_carry_the_exact_scalar(object value, SpecificationValueKind kind, string scalar)
    {
        ArcSpecificationFacts.TryEventSource(SpecificationStepKind.Event, new LiteralSource(value), out var eventSource).ShouldBeTrue();

        eventSource.ShouldEqual(new SpecificationEventSource { Kind = kind, Scalar = scalar });
    }

    [Fact]
    public void should_carry_a_decimal_written_with_trailing_zeros() =>
        ArcSpecificationFacts.TryEventSource(SpecificationStepKind.Command, new LiteralSource(12.50m), out _).ShouldBeTrue();

    [Theory]
    [InlineData("pro\tject")]
    [InlineData(9007199254740993L)]
    [InlineData(double.NaN)]
    [InlineData(1e300)]
    public void should_refuse_a_value_screenplay_cannot_restate(object value) =>
        ArcSpecificationFacts.TryEventSource(SpecificationStepKind.Event, new LiteralSource(value), out _).ShouldBeFalse();

    [Fact]
    public void should_refuse_a_source_on_a_read_model() =>
        ArcSpecificationFacts.TryEventSource(SpecificationStepKind.ReadModel, new LiteralSource("project"), out _).ShouldBeFalse();
}
