// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Emission.Types;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Arc.Screenplay.Emission.Specifications;

public partial class SpecificationSyntaxBuilder
{
    /// <summary>Gets a value indicating whether the executable model cap admits keyed read-model absence.</summary>
    internal bool KeyedAbsenceEnabled { get; init; } = true;

    SpecificationModel? Prepare(SpecificationModel specification)
    {
        if (specification.Then.Any(IsAbsentReadModel) && !CanStateAbsence(specification))
        {
            Diagnostics?.Warning(
                ScreenplayDiagnosticCodes.UnreadableSpecification,
                $"The scenario '{specification.Name}' was left out because keyed read-model absence needs exact string fixtures and executable model version 5",
                LocationOf(specification));
            return null;
        }

        var caller = WithRepresentableCaller(specification);
        var sources = caller is null ? null : WithRepresentableSources(caller);
        var reactions = sources is null ? null : WithReactionsAccountedFor(sources);

        return reactions is null ? null : WithFollowingAssertions(reactions);
    }

    bool CanStateAbsence(SpecificationModel specification) =>
        KeyedAbsenceEnabled && specification.Then.Where(IsAbsentReadModel)
            .All(state => state.For?.Value is string key && CanPrintExactly(key) && !state.Values.Any() && state.Route is null) &&
        specification.Given.Concat(specification.Then).Concat(specification.When is { } action ? [action] : [])
            .SelectMany(state => state.Values).All(value => value.Source is not LiteralSource { Value: string text } || CanPrintExactly(text));

    bool CanPrintExactly(string text) => text == (naming.ToStringLiteral(text) ?? string.Empty);

    (SpecificationModel Original, SpecificationModel? Prepared, SpecificationSyntax? Syntax) PrepareAndBuild(SpecificationModel original)
    {
        var prepared = Prepare(original);

        return (original, prepared, prepared is null ? null : Build(prepared));
    }

    IEnumerable<SpecificationSyntax> FoldCases(IReadOnlyList<(SpecificationModel Original, SpecificationModel? Prepared, SpecificationSyntax? Syntax)> rows)
    {
        var folded = new HashSet<SpecificationCaseTable>();
        foreach (var row in rows.Where(row => row.Prepared is not null))
        {
            var table = SpecificationCaseTable.For(row.Original);
            if (table is null)
            {
                yield return row.Syntax!;
                continue;
            }

            if (CanFold(table, rows))
            {
                if (folded.Add(table))
                {
                    yield return Syntax(table.Symbolic);
                }
            }
            else
            {
                Diagnostics?.Information(
                    ScreenplayDiagnosticCodes.SpecificationCasesNotFolded,
                    $"The scenario '{row.Original.Name}' stays per row because emission changes or omits a row, or the table's parameter or expanded case names would collide",
                    row.Original.Name);
                yield return row.Syntax!;
            }
        }
    }

    bool CanFold(SpecificationCaseTable table, IReadOnlyList<(SpecificationModel Original, SpecificationModel? Prepared, SpecificationSyntax? Syntax)> rows)
    {
        var members = rows.Where(row => ReferenceEquals(SpecificationCaseTable.For(row.Original), table)).ToList();
        if (table.Parameters.Count == 0 || table.Rows.Select(row => row.Name).Distinct(StringComparer.Ordinal).Count() != table.Rows.Count ||
            table.Parameters.Select(parameter => naming.ToPropertyName(parameter.Name)).Distinct(StringComparer.Ordinal).Count() != table.Parameters.Count ||
            members.Count != table.Rows.Count || members.Exists(row => row.Prepared is null || !SpecificationCaseComparison.Matches(row.Original, row.Prepared)))
        {
            return false;
        }

        var candidates = rows.Select(row => row.Original).Concat(Application?.Slices.SelectMany(slice => slice.Specifications) ?? []);
        var names = candidates.Where(candidate => !ReferenceEquals(SpecificationCaseTable.For(candidate), table))
            .SelectMany(PotentialNames).ToHashSet(StringComparer.Ordinal);
        var name = naming.ToDeclarationName(table.Symbolic.Name);

        return !names.Contains(name) && table.Rows.All(row => !names.Contains($"{name}_{row.Name}"));
    }

    IEnumerable<string> PotentialNames(SpecificationModel specification)
    {
        yield return naming.ToDeclarationName(specification.Name);
        if (SpecificationCaseTable.For(specification) is { } table)
        {
            var name = naming.ToDeclarationName(table.Symbolic.Name);
            yield return name;
            foreach (var row in table.Rows)
            {
                yield return $"{name}_{row.Name}";
            }
        }
    }

    List<SpecificationParameterSyntax> CaseParameters(SpecificationModel specification) =>
        SpecificationCaseTable.For(specification) is { } table && ReferenceEquals(table.Symbolic, specification)
            ? table.Parameters.Select(parameter => new SpecificationParameterSyntax(naming.ToPropertyName(parameter.Name), new TypeReferenceConverter(naming).Convert(parameter.Type), SourceLocation.Start)).ToList()
            : [];

    List<SpecificationCaseSyntax> CaseRows(SpecificationModel specification) =>
        SpecificationCaseTable.For(specification) is { } table && ReferenceEquals(table.Symbolic, specification)
            ? table.Rows.Select(row => new SpecificationCaseSyntax(
                row.Name,
                row.Values.Select(value => new PropertyMappingSyntax(naming.ToPropertyName(value.Property), _sources.Convert(value.Source), SourceLocation.Start)).ToList(),
                SourceLocation.Start)).ToList()
            : [];

    ExpressionSyntax CaseValue(MappingSourceModel source) => source is PropertyPathSource path && path.Path.StartsWith("case.", StringComparison.Ordinal)
        ? new CaseValueExpressionSyntax(naming.ToPropertyName(path.Path[5..]), SourceLocation.Start)
        : _sources.Convert(source);
}
