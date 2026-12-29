// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Represents a generated Screenplay document and the report describing it.
/// </summary>
/// <param name="Generation">The generated document, exactly as <see cref="ScreenplayGenerator"/> returns it.</param>
public record ScreenplayReportGenerationResult(ScreenplayGenerationResult Generation)
{
    /// <summary>
    /// Gets the outcome of reporting on the document, or <see langword="null"/> when the facts were not admitted.
    /// </summary>
    /// <remarks>
    /// Reporting can itself be refused. <see cref="PrintedDocumentReportResult.Refusals"/> then says why, and
    /// <see cref="PrintedDocumentReportResult.Report"/> is <see langword="null"/>.
    /// </remarks>
    public PrintedDocumentReportResult? Report { get; init; }

    /// <summary>
    /// Gets why the facts read from the source were not admitted, empty when they were.
    /// </summary>
    public IReadOnlyList<AdapterContributionAdmissionDiagnostic> AdmissionDiagnostics { get; init; } = [];

    /// <summary>
    /// Gets the model's artifact and specification declarations that have no fact, and unsupported declarations such as captures and policies.
    /// </summary>
    /// <remarks>
    /// There is one entry per omission, even when admission or reporting fails. Some unsupported declarations,
    /// such as graph projections, are listed only when emitted. This does not include declarations that contributed
    /// a fact but could not be linked to the printed document, or container headings and in-body directives.
    /// </remarks>
    public IReadOnlyList<ScreenplayReportOmission> OmittedDeclarations { get; init; } = [];
}
