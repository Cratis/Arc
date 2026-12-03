// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Mcp.for_McpSchemaBuilder;

public class when_a_query_parameter_takes_a_paging_name : Specification
{
    Exception? _page;
    Exception? _snakeCasePageSize;
    Exception? _differentCasing;
    JsonNode _unpaged;

    void Because()
    {
        var snakeCase = new JsonSerializerOptions().ConfigureArcDefaults();
        snakeCase.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        var verbatim = new JsonSerializerOptions().ConfigureArcDefaults();
        verbatim.PropertyNamingPolicy = null;

        _page = Catch.Exception(() => McpSchemaBuilder.ForQuery([new QueryParameter("Page", typeof(int))], true));
        _snakeCasePageSize = Catch.Exception(() => McpSchemaBuilder.ForQuery([new QueryParameter("PageSize", typeof(int))], true, snakeCase));
        _differentCasing = Catch.Exception(() => McpSchemaBuilder.ForQuery([new QueryParameter("PAGE", typeof(int))], true, verbatim));
        _unpaged = JsonNode.Parse(McpSchemaBuilder.ForQuery([new QueryParameter("Page", typeof(string))], false))!;
    }

    [Fact] void should_refuse_a_parameter_named_like_the_page() => _page.ShouldBeOfExactType<McpQueryParameterReservedForPaging>();
    [Fact] void should_refuse_a_parameter_whose_wire_name_is_the_page_size() => _snakeCasePageSize.ShouldBeOfExactType<McpQueryParameterReservedForPaging>();
    [Fact] void should_refuse_a_paging_name_in_another_casing() => _differentCasing.ShouldBeOfExactType<McpQueryParameterReservedForPaging>();
    [Fact] void should_keep_the_parameter_of_a_query_without_paging() => _unpaged["properties"]!["page"]!["type"]!.GetValue<string>().ShouldEqual("string");
}
