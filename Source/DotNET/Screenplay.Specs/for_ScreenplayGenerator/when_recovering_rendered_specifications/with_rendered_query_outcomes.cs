// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications.given.QueryOutcomeSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_rendered_query_outcomes : for_ScreenplayGenerator.given.a_generated_document
{
    static readonly ScreenplayOptions _options = new() { Module = "Billing", SegmentsToSkip = 1 };

    [Theory]
    [InlineData(KeyQuery, InvalidKey, "GetInvoice", "number", "A", InvalidNumber)]
    [InlineData(KeyQuery, InvalidKey, "GetInvoice", "number", "A", null)]
    [InlineData(FilterQuery, InvalidFilter, "ForCustomer", "customer", "AB", InvalidCustomer)]
    [InlineData(FilterQuery, InvalidFilter, "ForCustomer", "customer", "AB", null)]
    void should_recover_validation_rejections_verbatim(string query, string args, string name, string parameter, string value, string? message)
    {
        Generate(_options, Sources(Scenario(query, args, Rejection(message))));

        AssertDocument();
        var read = Read();
        read.Query.ShouldEqual(name);
        read.Arguments.Single().ShouldEqual(new PropertyMappingModel(parameter, new LiteralSource(value)));
        read.Outcome.ShouldEqual(new SpecificationQueryOutcome.Error(message));
        read.Result.ShouldBeEmpty();
        var bound = BoundScenario();
        bound.ThenErrors.Single().Message.ShouldEqual(message);
        var queryResult = bound.ThenQueries.Single();
        if (string.Equals(name, "ForCustomer", StringComparison.Ordinal))
        {
            queryResult.Filters.Single().Value.ShouldEqual(SemanticValue.Text(value));
        }
        else
        {
            queryResult.Filters.ShouldBeEmpty();
            queryResult.Key.ShouldEqual(SemanticValue.Text(value));
        }

        queryResult.Results.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(KeyQuery, "new QueryArguments { [\"number\"] = new InvoiceNumber(\"INV-MISSING\") }", Accepted, "GetInvoice", 1)]
    [InlineData(FilterQuery, "new QueryArguments { }", EmptyRows, "ForCustomer", 0)]
    [InlineData(FilterQuery, null, EmptyRows, "ForCustomer", 0)]
    void should_recover_accepted_queries_that_return_nothing(string query, string? args, string assertions, string name, int argumentCount)
    {
        Generate(_options, Sources(Scenario(query, args, assertions)));

        AssertDocument();
        var read = Read();
        read.Query.ShouldEqual(name);
        read.Arguments.Count().ShouldEqual(argumentCount);
        read.Outcome.ShouldBeOfExactType<SpecificationQueryOutcome.NoResult>();
        read.Result.ShouldBeEmpty();
        var bound = BoundScenario();
        bound.ThenErrors.ShouldBeEmpty();
        bound.ThenQueries.Single().Results.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("\"GetInvoice\"", InvalidKey, Rejected)]
    [InlineData("nameof(Invoice.Helper)", InvalidKey, Rejected)]
    [InlineData(KeyQuery, "new QueryArguments { [\"wrong\"] = new InvoiceNumber(\"A\") }", Rejected)]
    [InlineData(KeyQuery, "new QueryArguments { [\"number\"] = new InvoiceNumber(\"A\"), [\"number\"] = new InvoiceNumber(\"B\") }", Rejected)]
    [InlineData(KeyQuery, InvalidKey, Accepted + "\n[Fact] void should_also_check_validation() => _result.ValidationResults.ShouldNotBeEmpty();")]
    [InlineData(KeyQuery, InvalidKey, EmptyRows)]
    [InlineData(KeyQuery, null, Rejected)]
    void should_refuse_a_scenario_that_does_not_prove_the_query_and_outcome(string query, string? args, string assertions)
    {
        Generate(_options, Sources(Scenario(query, args, assertions)));

        AssertDocument();
        Result.Model.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }

    [Theory]
    [InlineData("abstract class when_the_query_is_performed")]
    [InlineData("class when_the_query_is_performed<T>")]
    void should_refuse_a_fixture_xunit_cannot_instantiate(string declaration)
    {
        var scenario = Scenario(KeyQuery, InvalidKey, Rejected).Replace(
            "class when_the_query_is_performed", declaration, StringComparison.Ordinal);
        Generate(_options, Sources(scenario));

        AssertDocument();
        BoundScenarios().ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }

    [Fact]
    void should_round_trip_the_stage_v18_lookup_specifications_together()
    {
        var sources = Sources(Scenario(KeyQuery, InvalidKey, Rejection(InvalidNumber), "invalid_key"));
        Generate(
            _options,
            [
                .. sources,
                ("Library/Billing/Invoices/Lookup/when_invalid_then_query.cs", Scenario(KeyQuery, InvalidKey, Rejected, "invalid_then_query")),
                ("Library/Billing/Invoices/Lookup/when_invalid_filter.cs", Scenario(FilterQuery, InvalidFilter, Rejection(InvalidCustomer), "invalid_filter")),
                ("Library/Billing/Invoices/Lookup/when_invalid_filter_bare.cs", Scenario(FilterQuery, InvalidFilter, Rejected, "invalid_filter_bare")),
                ("Library/Billing/Invoices/Lookup/when_valid_missing.cs", Scenario(KeyQuery, "new QueryArguments { [\"number\"] = new InvoiceNumber(\"INV-MISSING\") }", Accepted, "valid_missing")),
                ("Library/Billing/Invoices/Lookup/when_optional_omitted.cs", Scenario(FilterQuery, "new QueryArguments { }", EmptyRows, "optional_omitted"))
            ]);

        AssertDocument();
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeEmpty();
        var scenarios = BoundScenarios().ToArray();
        scenarios.Length.ShouldEqual(6);
        SpecificationNames().ShouldContainOnly("InvalidKey", "InvalidThenQuery", "InvalidFilter", "InvalidFilterBare", "ValidMissing", "OptionalOmitted");
        var filterRejections = scenarios.Where(scenario => !scenario.ThenQueries.Single().Filters.IsEmpty).ToArray();
        filterRejections.Length.ShouldEqual(2);
        filterRejections.Select(scenario => scenario.ThenErrors.Single().Message).ToHashSet(StringComparer.Ordinal)
            .SetEquals([InvalidCustomer, null]).ShouldBeTrue();
        filterRejections.All(scenario => scenario.ThenQueries.Single().Filters.Single().Value.Equals(SemanticValue.Text("AB"))).ShouldBeTrue();
        scenarios.Count(scenario => scenario.ThenErrors.IsEmpty).ShouldEqual(2);
        scenarios.All(scenario => scenario.ThenQueries.Single().Results.IsEmpty).ShouldBeTrue();
    }

    [Fact]
    void should_keep_the_rendered_ending_when_the_name_without_it_is_taken()
    {
        Generate(
            _options,
            [
                .. Sources(Scenario(KeyQuery, InvalidKey, Rejected, "invalid_key")),
                ("Library/Billing/Invoices/Lookup/when_invalid_key_is_queried.cs", Scenario(KeyQuery, InvalidKey, Rejected, "invalid_key_is_queried"))
            ]);

        AssertDocument();
        SpecificationNames().ShouldContainOnly("InvalidKey", "InvalidKeyIsQueried");
    }

    [Fact]
    void should_refuse_to_emit_a_rejection_if_the_filter_cannot_be_recovered()
    {
        var sources = Sources(Scenario(FilterQuery, InvalidFilter, Rejected))
            .Select(source => (source.Path, source.Text.Replace(
                "EqualityComparer<CustomerCode?>.Default", "EqualityComparer<CustomerCode?>.Create((_, _) => true)", StringComparison.Ordinal)))
            .ToArray();
        Generate(_options, sources);

        AssertDocument();
        BoundScenarios().ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }

    IEnumerable<string> SpecificationNames() => Result.Model.Slices.SelectMany(slice => slice.Specifications).Select(specification => specification.Name);

    SpecificationQueryModel Read()
    {
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeEmpty();
        return Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Read!;
    }

    static string Rejection(string? message) => message is null ? Rejected : Rejected + $"""

        [Fact] void should_report_the_expected_first_error() => Enumerable.First(_result.ValidationResults).Message.ShouldEqual("{message}");
        """;

    SemanticSpecification BoundScenario() => BoundScenarios().Single();

    IEnumerable<SemanticSpecification> BoundScenarios() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Specifications);
}
