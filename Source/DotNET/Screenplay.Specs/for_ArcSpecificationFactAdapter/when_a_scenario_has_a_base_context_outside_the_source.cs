// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_a_scenario_has_a_base_context_outside_the_source : Specification
{
    (string Name, string Base, AdapterContribution Contribution)[] _unread;
    (string Name, AdapterContribution Contribution)[] _read;

    void Because()
    {
        _unread = BaseContextScenarios.Unread.Select(_ => (_.Name, _.Base, Analyze(_.Compilation))).ToArray();
        _read = BaseContextScenarios.Read.Select(_ => (_.Name, Analyze(_.Compilation))).ToArray();
    }

    [Fact] void should_omit_the_facts() => _unread.Where(_ => _.Contribution.Facts.Count > 0).Select(_ => _.Name).ShouldBeEmpty();

    [Fact]
    void should_report_the_base_type() => _unread
        .Where(_ => _.Contribution.Diagnostics is not [{ Code: "ARCSP0001" } diagnostic] || !diagnostic.Message.Contains($"'{_.Base}'", StringComparison.Ordinal))
        .Select(_ => $"{_.Name}: {string.Join("; ", _.Contribution.Diagnostics.Select(diagnostic => diagnostic.Message))}").ShouldBeEmpty();

    [Fact]
    void should_keep_the_facts_when_the_bases_are_known() => _read
        .Where(_ => _.Contribution.Facts.OfType<SpecificationScenarioFact>().Count() != 1 || _.Contribution.Diagnostics.Count > 0)
        .Select(_ => _.Name).ShouldBeEmpty();

    static AdapterContribution Analyze(Compilation compilation) => new ArcSpecificationFactAdapter().Analyze(
        new DotNetAnalysisContext([SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation)]),
        new DotNetAdapterOptions { Module = "Projects", NamespaceSegmentsToSkip = 1 });
}
