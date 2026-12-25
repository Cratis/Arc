// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class with_a_base_context_outside_the_source : Specification
{
    (string Name, string Base, string[] Errors, ScreenplayGenerationResult Result)[] _unread;
    (string Name, string[] Errors, ScreenplayGenerationResult Result)[] _read;

    void Because()
    {
        _unread = BaseContextScenarios.Unread.Select(_ => (_.Name, _.Base, Analyzed.ErrorsIn(_.Compilation).ToArray(), Generate(_.Compilation))).ToArray();
        _read = BaseContextScenarios.Read.Select(_ => (_.Name, Analyzed.ErrorsIn(_.Compilation).ToArray(), Generate(_.Compilation)))
            .Append(("project analyzed together", BaseContextScenarios.AnalyzedTogether.SelectMany(Analyzed.ErrorsIn).ToArray(), Generate(BaseContextScenarios.AnalyzedTogether)))
            .ToArray();
    }

    [Fact] void should_bind_each_fixture() => _unread.SelectMany(_ => _.Errors).Concat(_read.SelectMany(_ => _.Errors)).ShouldBeEmpty();

    [Fact] void should_omit_each_scenario() => _unread.Where(_ => SpecificationsIn(_.Result) != 0).Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_warn_once_and_name_the_base_type() => _unread
        .Where(_ => _.Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ToArray() is not [var warning] ||
            warning.Severity != ScreenplayDiagnosticSeverity.Warning || !warning.Message.Contains($"'{_.Base}'", StringComparison.Ordinal))
        .Select(_ => $"{_.Name}: {string.Join("; ", _.Result.Diagnostics.Select(diagnostic => diagnostic.Message))}").ShouldBeEmpty();

    [Fact]
    void should_keep_scenarios_whose_bases_are_known() => _read
        .Where(_ => SpecificationsIn(_.Result) != 1 || _.Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification))
        .Select(_ => $"{_.Name}: {string.Join("; ", _.Result.Diagnostics.Select(diagnostic => diagnostic.Message))}").ShouldBeEmpty();

    static int SpecificationsIn(ScreenplayGenerationResult result) => result.Model.Slices.SelectMany(_ => _.Specifications).Count();

    static ScreenplayGenerationResult Generate(params Compilation[] compilations) => new ScreenplayGenerator().Generate(compilations, new ScreenplayOptions());
}
