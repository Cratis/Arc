// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Mcp.for_McpQueryArguments;

public class when_a_query_parameter_takes_a_paging_name : Specification
{
    Exception? _pageable;
    (QueryArguments Arguments, Paging Paging) _unpaged;

    void Because()
    {
        _pageable = Catch.Exception(() => Map(Performer(true), """{"page":2,"page_size":5}"""));
        _unpaged = Map(Performer(false), """{"page":"next"}""");
    }

    [Fact] void should_refuse_to_read_paging_from_a_pageable_query_that_collides() => _pageable.ShouldBeOfExactType<McpQueryParameterReservedForPaging>();
    [Fact] void should_bind_the_value_to_the_parameter_of_a_query_without_paging() => _unpaged.Arguments["Page"].ShouldEqual("next");
    [Fact] void should_not_page_a_query_without_paging() => _unpaged.Paging.IsPaged.ShouldBeFalse();

    static IQueryPerformer Performer(bool supportsPaging)
    {
        var performer = Substitute.For<IQueryPerformer>();
        performer.SupportsPaging.Returns(supportsPaging);
        performer.Parameters.Returns(new QueryParameters([new QueryParameter("Page", typeof(string), true)]));
        return performer;
    }

    static (QueryArguments Arguments, Paging Paging) Map(IQueryPerformer performer, string arguments)
    {
        var tool = new McpToolDescriptor("a_tool", "A tool.", McpToolKind.Query, null, ["app:read"], McpToolAccess.Read, null, McpToolAnnotations.ForRead);
        using var document = JsonDocument.Parse(arguments);
        var values = document.RootElement.EnumerateObject().ToDictionary(_ => _.Name, _ => _.Value.Clone());
        var call = new McpOperationCall(tool, null!, values, Substitute.For<IServiceProvider>(), CancellationToken.None);
        return McpQueryArguments.From(call, performer);
    }
}
