// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Arc.Screenplay.Emission.Specifications;

public partial class SpecificationSyntaxBuilder
{
    /// <summary>Builds scenarios only when their explicit query outcomes can use the emitted query signature.</summary>
    /// <param name="slice">The slice declaring the specifications.</param>
    /// <param name="queries">The query declarations that will be emitted beside the scenarios.</param>
    /// <returns>The admitted scenarios in name order.</returns>
    internal IEnumerable<SpecificationSyntax> BuildWithQueries(SliceModel slice, List<QuerySyntax> queries) =>
        Build(slice.Specifications.Where(specification => HasEmittedQueryArguments(specification, slice.Namespace, queries)));

    bool HasEmittedQueryArguments(SpecificationModel specification, string location, List<QuerySyntax> queries)
    {
        if (specification.Read is not { Outcome: SpecificationQueryOutcome.Error or SpecificationQueryOutcome.NoResult } read)
        {
            return true;
        }

        var name = naming.ToDeclarationName(read.Query);
        if (queries.Where(query => string.Equals(query.Name, name, StringComparison.Ordinal)).ToArray() is [var emitted] &&
            HasMatchingArguments(read, emitted))
        {
            return true;
        }

        LeaveOut(specification, "the query declaration cannot state its exact arguments", location);
        return false;
    }

    bool HasMatchingArguments(SpecificationQueryModel read, QuerySyntax query)
    {
        var arguments = read.Arguments.Select(argument => naming.ToPropertyName(argument.Property)).ToHashSet(StringComparer.Ordinal);
        return (query.By is null || arguments.Remove(query.By.Name)) &&
            query.Filters.All(filter => arguments.Remove(filter.Name) || filter.Type.IsOptional) && arguments.Count == 0;
    }

    /// <summary>
    /// Builds the query a scenario calls and the read model it expects back.
    /// </summary>
    /// <param name="read">The query read, or <see langword="null"/> when the scenario is not a query scenario.</param>
    /// <returns>The <c>then query</c> assertions for whole-result and rejected query scenarios.</returns>
    /// <remarks>
    /// The expected read model states every property the read model declares, in declaration order - the analysis
    /// refuses a scenario that does not - so it is written without <c>exactly</c>, the same way the fact path lowers
    /// the same scenario. Every value is a literal the analysis proved can be written as it was authored, so nothing
    /// is sanitized on the way into the document.
    /// </remarks>
    IEnumerable<SpecificationQuerySyntax> Queries(SpecificationQueryModel? read) =>
        read is null or { Outcome: SpecificationQueryOutcome.NoResult }
            ? []
            :
            [
                new SpecificationQuerySyntax(
                    naming.ToDeclarationName(read.Query),
                    [.. Mappings(read.Arguments)],
                    QueryResults(read),
                    SourceLocation.Start)
            ];

    ImmutableArray<SpecificationQueryResultSyntax> QueryResults(SpecificationQueryModel read) =>
        read.Outcome is SpecificationQueryOutcome.Error ? [] : [new([.. Mappings(read.Result)], SourceLocation.Start)];

    SpecificationWhenQuerySyntax? PerformedQuery(SpecificationQueryModel? read) =>
        read is { Outcome: SpecificationQueryOutcome.NoResult }
            ? new(naming.ToDeclarationName(read.Query), [.. Mappings(read.Arguments)], SourceLocation.Start)
            : null;

    IEnumerable<SpecificationErrorSyntax> Errors(SpecificationModel specification)
    {
        foreach (var error in specification.Errors)
        {
            yield return new(naming.ToStringLiteral(error), SourceLocation.Start);
        }

        if (specification.Read?.Outcome is SpecificationQueryOutcome.Error rejection)
        {
            yield return new(rejection.Message, SourceLocation.Start);
        }
    }

    IEnumerable<PropertyMappingSyntax> Mappings(IEnumerable<PropertyMappingModel> values) =>
        values.Select(value => new PropertyMappingSyntax(naming.ToPropertyName(value.Property), FixtureValue(value.Source), SourceLocation.Start));
}
