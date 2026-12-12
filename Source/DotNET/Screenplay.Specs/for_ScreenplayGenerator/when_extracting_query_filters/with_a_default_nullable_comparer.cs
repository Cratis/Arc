// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_extracting_query_filters;

public class with_a_default_nullable_comparer : given.a_generated_document
{
    const string _source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.ReadModels;

        namespace Library.Items.Browsing;

        [ReadModel]
        public record Item(Guid ItemId, bool? Flag)
        {
            public static async Task<IEnumerable<Item>> Filtered(IReadModels readModels, bool flag) =>
                Enumerable.Where(await readModels.GetInstances<Item>(), instance => EqualityComparer<bool?>.Default.Equals(instance.Flag, flag));
        }
        """;

    [Theory]
    [InlineData("Flag", "flag", "flag")]
    [InlineData("Is_Active", "isActive", "isActive")]
    void should_recover_the_implicitly_lifted_required_filter(string property, string input, string emittedName)
    {
        var source = _source.Replace("Flag", property, StringComparison.Ordinal).Replace("flag", input, StringComparison.Ordinal);
        Generate((Analyzed.SlicePath, source));

        AssertDocument();
        var query = Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
            .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Queries).Single();
        query.Argument.ShouldBeNull();
        var filter = query.Filters.Single();
        filter.Name.ShouldEqual(emittedName);
        filter.Type.ShouldEqual(SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Boolean));
    }

    [Theory]
    [InlineData("bool Flag", "bool? flag", "EqualityComparer<bool?>.Default.Equals(instance.Flag, flag)")]
    [InlineData("long? Flag", "int flag", "EqualityComparer<long?>.Default.Equals(instance.Flag, flag)")]
    [InlineData("bool? Flag", "bool flag", "EqualityComparer<bool?>.Default.Equals(instance.Flag, (bool?)flag)")]
    void should_refuse_conversions_other_than_the_implicit_lift_of_the_input(string property, string input, string predicate)
    {
        var source = _source.Replace("bool? Flag", property, StringComparison.Ordinal)
            .Replace("bool flag", $"Guid itemId, {input}", StringComparison.Ordinal)
            .Replace("EqualityComparer<bool?>.Default.Equals(instance.Flag, flag)", $"instance.ItemId == itemId && {predicate}", StringComparison.Ordinal);
        Generate((Analyzed.SlicePath, source));

        AssertDocument();
        Filters().ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableQuery);
    }

    IEnumerable<PropertyModel> Filters() => Result.Model.Slices.SelectMany(slice => slice.Queries).Single().Filters;
}
