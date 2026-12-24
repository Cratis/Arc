// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_rendered_read_model_absence : a_generated_document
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

    const string Projected = "when_removing_one_of_two_invoices_is_projected";
    const string Without = Projected + "_without_invoice_view_1";
    const string PresentFact = "[Fact] void should_project_invoice_id() => _scenario.InstanceForEventSourceId(_invoiceId2)!.InvoiceId.ShouldEqual(_invoiceId2);";
    const string AbsentFact = "[Fact] void should_not_project_the_absent_instance() => _scenario.Instances.ContainsKey(_invoiceId).ShouldBeFalse();";

    [Theory]
    [InlineData("InvoiceRemoved(", "InvoiceRemoved.InvoiceId")]
    [InlineData("InvoiceView([Key] ", "InvoiceView.InvoiceId")]
    public void should_leave_out_both_companions_when_one_states_a_marked_value(string property, string name)
    {
        var source = Source.Replace(property, property + Mark(Pii), StringComparison.Ordinal);
        Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut },
            ("Library/Billing/Invoices/InvoiceLookup/InvoiceLookup.cs", source),
            ($"Library/Billing/Invoices/InvoiceLookup/{Projected}.cs", Scenario(Projected, PresentFact)),
            ($"Library/Billing/Invoices/InvoiceLookup/{Without}.cs", Scenario(Without, AbsentFact)),
            (IntegrationTesting.Path, IntegrationTesting.Source),
            ("Library/Authorization.cs", "namespace Microsoft.AspNetCore.Authorization; public sealed class AllowAnonymousAttribute : System.Attribute;"));

        Result.Source.ShouldNotContain("specification ");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Message.Contains(name, StringComparison.Ordinal));
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains("\"first\"", StringComparison.Ordinal));
    }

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
}
