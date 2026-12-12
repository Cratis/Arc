// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_read_model_absence : a_generated_document
{
    const string Source = """
        using System.Threading.Tasks;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Keys;
        using Cratis.Chronicle.Projections;
        using Cratis.Chronicle.ReadModels;
        using Microsoft.AspNetCore.Authorization;

        namespace Library.Billing.Invoices.InvoiceLookup;

        [EventType]
        public record InvoiceRemoved(string InvoiceId);

        [ReadModel]
        public record InvoiceView([Key] string InvoiceId)
        {
            [AllowAnonymous]
            public static async Task<InvoiceView?> InvoiceById(IReadModels readModels, EventSourceId invoiceId) =>
                await readModels.GetInstanceById<InvoiceView>(invoiceId);
        }

        public class Invoices : IProjectionFor<InvoiceView>
        {
            public void Define(IProjectionBuilderFor<InvoiceView> builder)
            {
                builder.NoAutoMap();
                builder.RemovedWith<InvoiceRemoved>(removed =>
                {
                    removed.UsingKey(evt => evt.InvoiceId);
                });
            }
        }
        """;

    const string Play = """
        module Billing
          feature Invoices
            slice StateView InvoiceLookup
              event InvoiceRemoved
                invoiceId String
              readmodel InvoiceView
                invoiceId String
              query InvoiceById => InvoiceView?
                by invoiceId String
              projection Invoices => InvoiceView
                remove with InvoiceRemoved key invoiceId
              specification RemovingOneOfTwoInvoices
                given readmodel InvoiceView
                  invoiceId = "first"
                given readmodel InvoiceView
                  invoiceId = "second"
                when append InvoiceRemoved
                  invoiceId = "first"
                then no readmodel InvoiceView for "first"
                then readmodel InvoiceView
                  invoiceId = "second"
        """;

    const string Projected = "when_removing_one_of_two_invoices_is_projected";
    const string Without = Projected + "_without_invoice_view_1";
    const string PresentFact = "[Fact] void should_project_invoice_id() => _scenario.InstanceForEventSourceId(_invoiceId2)!.InvoiceId.ShouldEqual(_invoiceId2);";
    const string AbsentFact = "[Fact] void should_not_project_the_absent_instance() => _scenario.Instances.ContainsKey(_invoiceId).ShouldBeFalse();";
    const string AppendMarker = "ForEventSource(\"when-append\")";

    void Because() => GenerateWith(Scenario(Projected, PresentFact), Scenario(Without, AbsentFact));

    [Fact]
    void should_round_trip_the_v5_specification()
    {
        AssertDocument();
        var expected = new ScreenplayCompiler().Compile(Play);
        expected.Success.ShouldBeTrue();
        var printer = new ScreenplayPrinter();
        var actual = Assert.Single(Scenarios(RoundTrip.Verification.Application!));
        printer.Print(actual).ShouldEqual(printer.Print(Assert.Single(Scenarios(expected.Value!))));
        Bound.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V5);
    }

    [Fact]
    void should_remove_only_the_addressed_invoice()
    {
        var run = Run("RemovingOneOfTwoInvoices");
        Assert.True(run.Passed, string.Join(Environment.NewLine, run.Failures));
    }

    [Theory]
    [InlineData("new InvoiceRemoved(_invoiceId)", "new InvoiceRemoved(_invoiceId2)")]
    [InlineData("ForEventSource(_invoiceId2).ReadModel", "ForEventSource(_invoiceId).ReadModel")]
    [InlineData("ContainsKey(_invoiceId).ShouldBeFalse()", "ContainsKey(_invoiceId).ShouldBeTrue()")]
    [InlineData("=> _scenario.Instances.ContainsKey(_invoiceId).ShouldBeFalse();", "{ if (_invoiceId.Length > 0) return; _scenario.Instances.ContainsKey(_invoiceId).ShouldBeFalse(); }")]
    [InlineData("_invoiceId2 = \"second\"", "_invoiceId2 = \"other\"")]
    public void should_refuse_a_companion_that_does_not_match(string original, string replacement) => AssertRefused(
        Scenario(Projected, PresentFact),
        Scenario(Without, AbsentFact).Replace(original, replacement, StringComparison.Ordinal));

    [Theory]
    [InlineData("ForEventSource(\"not-the-marker\")")]
    [InlineData("ForEventSource(_invoiceId)")]
    [InlineData("ForEventSource(\"when-\" + \"append\")")]
    public void should_not_infer_the_append_without_the_literal_marker(string expression) => AssertRefused(
        Scenario(Projected, PresentFact).Replace(AppendMarker, expression, StringComparison.Ordinal),
        Scenario(Without, AbsentFact).Replace(AppendMarker, expression, StringComparison.Ordinal));

    [Fact]
    void should_omit_the_whole_scenario_when_capped_below_v5() => AssertRefused(
        Scenario(Projected, PresentFact), Scenario(Without, AbsentFact), new() { MaximumExecutableModelVersion = SemanticVersion.V4 });

    [Fact]
    void should_refuse_keys_that_cannot_be_printed_exactly() => AssertRefused(
        Scenario(Projected, PresentFact).Replace("\"second\"", "\"second\\\"invoice\"", StringComparison.Ordinal),
        Scenario(Without, AbsentFact).Replace("\"second\"", "\"second\\\"invoice\"", StringComparison.Ordinal));

    static string Scenario(string name, string assertion) => $$"""
        using System;
        using System.Threading.Tasks;
        using Cratis.Chronicle.Testing.ReadModels;
        using Cratis.Specifications;
        using Xunit;

        namespace Library.Billing.Invoices.InvoiceLookup.{{name}};

        public class {{name}} : Specification, IDisposable
        {
            readonly ReadModelScenario<InvoiceView> _scenario = new();
            static readonly string _invoiceId = "first";
            static readonly string _invoiceId2 = "second";

            async Task Establish()
            {
                await _scenario.Given.ForEventSource(_invoiceId).ReadModel(new InvoiceView(InvoiceId: _invoiceId));
                await _scenario.Given.ForEventSource(_invoiceId2).ReadModel(new InvoiceView(InvoiceId: _invoiceId2));
                await _scenario.Given.ForEventSource("when-append").Events(new InvoiceRemoved(_invoiceId));
            }

            {{assertion}}
            public void Dispose() => _scenario.Dispose();
        }
        """;

    static IEnumerable<SpecificationSyntax> Scenarios(ApplicationSyntax application) =>
        application.Modules.SelectMany(module => module.Features).SelectMany(Scenarios);

    static IEnumerable<SpecificationSyntax> Scenarios(FeatureSyntax feature) =>
        feature.Slices.SelectMany(slice => slice.Specifications).Concat(feature.Features.SelectMany(Scenarios));

    void GenerateWith(string present, string absent, ScreenplayOptions? options = null) => Generate(
        options ?? new(),
        ("Library/Billing/Invoices/InvoiceLookup/InvoiceLookup.cs", Source),
        ($"Library/Billing/Invoices/InvoiceLookup/{Projected}.cs", present),
        ($"Library/Billing/Invoices/InvoiceLookup/{Without}.cs", absent),
        (IntegrationTesting.Path, IntegrationTesting.Source),
        ("Library/Authorization.cs", "namespace Microsoft.AspNetCore.Authorization; public sealed class AllowAnonymousAttribute : System.Attribute;"));

    void AssertRefused(string present, string absent, ScreenplayOptions? options = null)
    {
        GenerateWith(present, absent, options);
        AssertPartialDocument();
        Scenarios(RoundTrip.Verification.Application!).ShouldBeEmpty();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeTrue();
    }
}
