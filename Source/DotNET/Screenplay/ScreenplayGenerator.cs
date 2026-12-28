// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Emission;
using Cratis.Arc.Screenplay.Emission.Policies;
using Cratis.Arc.Screenplay.Verification;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Represents an implementation of <see cref="IScreenplayGenerator"/>.
/// </summary>
/// <param name="analyzer">The <see cref="IApplicationModelAnalyzer"/> recovering the model from the source.</param>
/// <param name="emitter">The <see cref="IScreenplayEmitter"/> turning the model into a document.</param>
/// <remarks>
/// The package ships no dependency injection of its own, so a consumer that just wants to generate a document says
/// <c>new ScreenplayGenerator()</c> and gets everything wired. The constructor taking collaborators exists for
/// specifications and for hosts that want to substitute one half. Reading the generated document back is not one of
/// the halves - a host that could substitute it could switch it off, and a check nobody runs is the situation this
/// exists to end.
/// </remarks>
public class ScreenplayGenerator(IApplicationModelAnalyzer analyzer, IScreenplayEmitter emitter) : IScreenplayGenerator
{
    readonly ScreenplayVerifier _verifier = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenplayGenerator"/> class with everything wired up.
    /// </summary>
    /// <remarks>
    /// This is the single place the default halves are chosen, so a host that substitutes one of them changes
    /// nothing else.
    /// </remarks>
    public ScreenplayGenerator()
        : this(new ApplicationModelAnalyzer(), new ScreenplayEmitter())
    {
    }

    /// <inheritdoc/>
    public ScreenplayGenerationResult Generate(Compilation compilation, ScreenplayOptions options) =>
        Generate([compilation], options);

    /// <inheritdoc/>
    public ScreenplayGenerationResult Generate(DotNetProjectCompilation project, ScreenplayOptions options) =>
        Generate([project], options);

    /// <inheritdoc/>
    /// <remarks>
    /// A generation is the entry point that knows what a name falls back to - the assembly being read, or nothing at
    /// all when several projects are the application together - so the options resolve here and both halves run with
    /// the same answer. Emitting resolves too, because a host can emit a model without ever generating, but options
    /// that are resolved answer with themselves and nothing is resolved twice on the way through.
    /// </remarks>
    public ScreenplayGenerationResult Generate(IReadOnlyList<Compilation> compilations, ScreenplayOptions options) =>
        Run(compilations, options).ToResult();

    /// <inheritdoc/>
    public ScreenplayGenerationResult Generate(IReadOnlyList<DotNetProjectCompilation> projects, ScreenplayOptions options) =>
        Run(projects, options).ToResult();

    /// <summary>
    /// Runs generation from the supplied projects and keeps everything it went through.
    /// </summary>
    /// <param name="projects">The projects to read.</param>
    /// <param name="options">The generation options.</param>
    /// <returns>The <see cref="ScreenplayGenerationRun"/>.</returns>
    internal ScreenplayGenerationRun Run(IReadOnlyList<DotNetProjectCompilation> projects, ScreenplayOptions options) =>
        Run([.. projects.Select(_ => _.Compilation)], options with
        {
            DeclarationCompilations = projects.Where(project => project.Role == DotNetProjectRole.Application)
                .Select(project => project.Compilation).ToHashSet()
        });

    /// <summary>
    /// Runs one generation and keeps everything it went through.
    /// </summary>
    /// <param name="compilations">The compilations of the application.</param>
    /// <param name="options">The generation options.</param>
    /// <returns>The <see cref="ScreenplayGenerationRun"/>.</returns>
    internal ScreenplayGenerationRun Run(IReadOnlyList<Compilation> compilations, ScreenplayOptions options)
    {
        var ordered = AnalyzedCompilations.Ordered(compilations);
        var resolved = options.WithDefaults(AnalyzedCompilations.NameOf(ordered));
        var analysis = analyzer.Analyze(ordered, resolved);
        var candidate = emitter.Emit(analysis.Model, resolved);
        var reported = analysis.Diagnostics.Concat(candidate.Diagnostics);
        if (reported.Any(AnonymousPolicyAdmission.IsRefusal))
        {
            return new(analysis, candidate, analysis.Model, AnonymousPolicyAdmission.DistinctRefusals(reported)) { IsRefused = true };
        }

        var admitted = new ProtectedReadAdmission(emitter, _verifier).Admit(analysis.Model, resolved, candidate);
        var productions = new UnboundProductionAdmission(emitter, _verifier).Admit(admitted.Model ?? analysis.Model, resolved, admitted.Emission);
        var emission = productions.Emission;

        var diagnostics = new ScreenplayDiagnostics();
        diagnostics.AddRange(analysis.Diagnostics);
        diagnostics.AddRange(emission.Diagnostics);
        diagnostics.AddRange(admitted.Diagnostics);
        diagnostics.AddRange(productions.Diagnostics);
        var verification = ReportDocumentThatDoesNotCompile(emission, analysis.Diagnostics, diagnostics, resolved, productions.Verification);
        var emitted = productions.Model ?? admitted.Model ?? analysis.Model;

        return new(analysis, emission, emitted, diagnostics.All) { Verification = verification };
    }

    /// <summary>
    /// Reads the printed document back and reports syntax and unexpected semantic binding errors.
    /// </summary>
    /// <param name="emission">The printed document and its analysis context.</param>
    /// <param name="analyzed">What analysis reported, which says whether the source it read compiled.</param>
    /// <param name="diagnostics">The diagnostics to report to.</param>
    /// <param name="options">The resolved generation options.</param>
    /// <param name="verified">Verification already performed by production admission.</param>
    /// <returns>The verification, unless untrustworthy source analysis suppresses it.</returns>
    /// <remarks>
    /// Everything else reported names something the application declared that the language cannot hold. This names
    /// the generator being wrong, which is why it runs on every generation rather than on request - the only way a
    /// rejected document is ever found is by reading each one back, and a document nobody happened to look at is
    /// exactly how one shipped. Reporting it as an error is what makes a host exit non zero, and the text is
    /// returned regardless so the line that was rejected can be read - the same bargain
    /// <see cref="ScreenplayDiagnosticCodes.SourceDidNotCompile"/> strikes. That code also suppresses this one, the
    /// way it suppresses <see cref="ScreenplayDiagnosticCodes.AnalysisUnavailable"/>: a model recovered from symbols
    /// the compiler never accepted describes an application that does not exist, so a poor document made from it is
    /// the consequence already reported rather than a second defect.
    /// <para>
    /// The suppression follows the severity that code was reported at rather than the code alone. As an error it
    /// says nothing recovered can be trusted, which is the whole reason a document built from it says nothing
    /// either. As a warning it says the opposite - that what was recovered stands - and a document built from a
    /// model that stands is exactly what this check is for. Suppressing it there would hand back a document the
    /// language rejects with nothing wrong reported, which is the one outcome this exists to make impossible.
    /// </para>
    /// </remarks>
    ScreenplayVerification? ReportDocumentThatDoesNotCompile(
        ScreenplayEmission emission,
        IEnumerable<ScreenplayDiagnostic> analyzed,
        ScreenplayDiagnostics diagnostics,
        ScreenplayOptions options,
        ScreenplayVerification? verified)
    {
        if (analyzed.Any(_ => _.Code == ScreenplayDiagnosticCodes.SourceDidNotCompile && _.Severity == ScreenplayDiagnosticSeverity.Error))
        {
            return null;
        }

        var verification = verified ?? GeneratedCommandReads.Verify(_verifier, emission);
        if (verification.Compiles)
        {
            foreach (var warning in verification.BindingDiagnostics.Where(diagnostic => diagnostic.Code == "PLAY0689"))
            {
                var detail = GeneratedDocumentDiagnostic.WithheldText(emission.Source, warning) ?? $"{warning.Code}: {warning.Message}";
                diagnostics.Information(ScreenplayDiagnosticCodes.UnprovenGeneratedConceptRule, detail, $"{options.Domain}:{warning.Location?.Line}");
            }
            foreach (var error in verification.UnexpectedBindingErrors(options.AuthoringOnlyConstructs))
            {
                var detail = GeneratedDocumentDiagnostic.WithheldText(emission.Source, error) ?? $"{error.Code}: '{error.Message}' on line {error.Location.Line}, column {error.Location.Column}";
                diagnostics.Error(
                    ScreenplayDiagnosticCodes.DocumentDidNotBind,
                    $"The generated document did not bind - {detail}. That is the generator being wrong rather than anything the source declared, and the document is returned as it stands so the line can be read",
                    options.Domain);
            }

            return verification;
        }

        var first = verification.Errors[0];

        var firstDetail = GeneratedDocumentDiagnostic.WithheldText(emission.Source, first) ?? $"'{first.Message}' on line {first.Location.Line}";
        diagnostics.Error(
            ScreenplayDiagnosticCodes.DocumentDidNotCompile,
            $"The generated document did not compile - {verification.Errors.Count} error(s), the first being {firstDetail}. That is the generator being wrong rather than anything the source declared, and the document is returned as it stands so the line can be read",
            options.Domain);
        return verification;
    }
}
