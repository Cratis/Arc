// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Mcp.for_McpToolCatalog.given;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Mcp.for_McpToolCatalog;

public class when_a_pageable_query_parameter_takes_a_paging_name : a_catalog_context
{
    void Establish()
    {
        AddPerformerFor(nameof(ReadModelWithQueries.ByPage), true, new QueryParameter("page", typeof(string), true));
        _exposure.ExposeQuery<ReadModelWithQueries>(nameof(ReadModelWithQueries.ByPage), "by_page", "Finds by page.");
    }

    void Because() => Build();

    [Fact] void should_refuse_the_exposure() => _error.ShouldBeOfExactType<McpQueryParameterReservedForPaging>();
    [Fact] void should_not_have_dispatched() => ShouldNotHaveDispatched();
}
