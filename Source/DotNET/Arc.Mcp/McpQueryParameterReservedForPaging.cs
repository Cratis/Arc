// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Mcp;

/// <summary>
/// The exception thrown when a parameter of a pageable query has the wire name of one of the tool's paging inputs.
/// </summary>
/// <param name="parameter">The parameter name.</param>
public class McpQueryParameterReservedForPaging(string parameter)
    : InvalidMcpConfiguration($"Query parameter '{parameter}' cannot be exposed over MCP on a pageable query, because its name is reserved for the '{McpSchemaBuilder.PageName}' and '{McpSchemaBuilder.PageSizeName}' paging inputs.");
