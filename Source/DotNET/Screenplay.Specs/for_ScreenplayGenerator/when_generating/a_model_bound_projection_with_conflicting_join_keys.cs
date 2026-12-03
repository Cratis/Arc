// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class a_model_bound_projection_with_conflicting_join_keys : a_generated_document
{
    const string Source = """
        using System;
        using System.Collections.Generic;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Projections.ModelBound;

        namespace Library.Inventory.Shelving;

        [EventType]
        public record ShelfInstalled(string Name);

        [EventType]
        public record BookPlacedOnShelf(Guid ShelfId, Guid BookId, Guid EditionId);

        [EventType]
        public record BookCataloged(string Title, string Author);

        public record ShelvedBook(
            Guid Id,
            [SetFrom<BookPlacedOnShelf>(nameof(BookPlacedOnShelf.EditionId))]
            Guid EditionId,
            [Join<BookCataloged>(on: nameof(Id))]
            string Title,
            [Join<BookCataloged>(on: nameof(EditionId))]
            string Author);

        [ReadModel]
        [FromEvent<ShelfInstalled>]
        public record Shelf(
            Guid Id,
            string Name,
            [ChildrenFrom<BookPlacedOnShelf>(
                key: nameof(BookPlacedOnShelf.BookId),
                parentKey: nameof(BookPlacedOnShelf.ShelfId))]
            IEnumerable<ShelvedBook> Books);
        """;

    void Because() => Generate(("Library/Inventory/Shelving/Shelving.cs", Source));

    [Fact] void should_report_the_unmappable_join() => Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableProjectionJoin)
        .Severity.ShouldEqual(ScreenplayDiagnosticSeverity.Warning);

    [Fact] void should_omit_the_affected_projection_instead_of_leaving_the_child_incomplete() => RoundTrip.Verification.Application.Modules.Single().Features.Single().Slices.Single()
        .Projections.ShouldBeEmpty();

    [Fact] void should_generate_a_document_that_compiles() => Result.Verification!.Errors.ShouldBeEmpty();
}
