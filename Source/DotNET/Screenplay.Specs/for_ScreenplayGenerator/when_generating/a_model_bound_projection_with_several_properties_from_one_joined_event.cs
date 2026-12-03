// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class a_model_bound_projection_with_several_properties_from_one_joined_event : a_generated_document
{
    const string Source = """
        using System;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Projections.ModelBound;

        namespace Library.Engagements.Revenue;

        [EventType]
        public record EngagementActivated(string CustomerOrgNumber, string InvoicePartyOrgNumber, string Title);

        [EventType]
        public record ExistingEngagementPartiesCorrected(string CorrectedInvoicePartyOrgNumber);

        [EventType]
        public record TimesheetMonthApproved(Guid EngagementId, decimal Days);

        [ReadModel]
        public record EngagementMonthRevenue(
            Guid Id,
            Guid EngagementId,
            [Join<EngagementActivated>(on: nameof(EngagementId), eventPropertyName: nameof(EngagementActivated.CustomerOrgNumber))]
            string CustomerOrgNumber,
            [Join<EngagementActivated>(on: nameof(EngagementId), eventPropertyName: nameof(EngagementActivated.InvoicePartyOrgNumber))]
            [Join<ExistingEngagementPartiesCorrected>(on: nameof(EngagementId), eventPropertyName: nameof(ExistingEngagementPartiesCorrected.CorrectedInvoicePartyOrgNumber))]
            string InvoicePartyOrgNumber,
            [Join<EngagementActivated>(on: nameof(EngagementId), eventPropertyName: nameof(EngagementActivated.Title))]
            string Title,
            [SetFrom<TimesheetMonthApproved>(nameof(TimesheetMonthApproved.Days))]
            decimal Days);
        """;

    IEnumerable<JoinSyntax> Joins => RoundTrip.Verification.Application.Modules.Single().Features.Single().Slices.Single()
        .Projections.Single().Blocks.OfType<JoinSyntax>();

    void Because() => Generate(("Library/Engagements/Revenue/Revenue.cs", Source));

    [Fact] void should_generate_a_document_that_compiles() => Result.Verification!.Errors.ShouldBeEmpty();

    [Fact] void should_join_each_event_once_and_keep_the_key() => Joins.SelectMany(join => join.Events.Select(entry => (join.Property, join.On, entry.Event)))
        .ShouldEqual([("customerOrgNumber", "engagementId", "EngagementActivated"), ("invoicePartyOrgNumber", "engagementId", "ExistingEngagementPartiesCorrected")]);

    [Fact] void should_keep_each_mapping_with_its_event() => Joins.SelectMany(join => join.Events)
        .SelectMany(entry => entry.Mappings.Cast<SetMappingSyntax>().Select(mapping => (entry.Event, mapping.Property, ((PathExpressionSyntax)mapping.Source).Path)))
        .ShouldEqual([
            ("EngagementActivated", "customerOrgNumber", "customerOrgNumber"),
            ("EngagementActivated", "invoicePartyOrgNumber", "invoicePartyOrgNumber"),
            ("EngagementActivated", "title", "title"),
            ("ExistingEngagementPartiesCorrected", "invoicePartyOrgNumber", "correctedInvoicePartyOrgNumber")]);
}
