// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Mcp;

/// <summary>
/// Keeps the paging inputs of a pageable query tool apart from the query's own parameters.
/// </summary>
/// <remarks>
/// The schema builder and the argument binder both apply this rule, so a tool's schema never advertises an input the
/// binder would read as something else. Names compare without regard to case, the way the binder matches parameters.
/// </remarks>
internal static class McpPagingInputs
{
    static readonly string[] _names = [McpSchemaBuilder.PageName, McpSchemaBuilder.PageSizeName];

    /// <summary>
    /// Gets the wire name of a query parameter.
    /// </summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="options">The effective Arc serializer options.</param>
    /// <returns>The name the parameter has on the wire.</returns>
    internal static string WireNameOf(string name, JsonSerializerOptions options) => options.PropertyNamingPolicy?.ConvertName(name) ?? name;

    /// <summary>
    /// Ensures that no parameter of a pageable query has the wire name of a paging input.
    /// </summary>
    /// <param name="parameters">The query parameters.</param>
    /// <param name="supportsPaging">Whether the query supports paging.</param>
    /// <param name="options">The effective Arc serializer options.</param>
    /// <exception cref="McpQueryParameterReservedForPaging">A parameter has the wire name of a paging input.</exception>
    internal static void EnsureNoCollision(IEnumerable<QueryParameter> parameters, bool supportsPaging, JsonSerializerOptions options)
    {
        if (!supportsPaging)
        {
            return;
        }

        var colliding = parameters.FirstOrDefault(_ => _names.Contains(WireNameOf(_.Name, options), StringComparer.OrdinalIgnoreCase));
        if (colliding is not null)
        {
            throw new McpQueryParameterReservedForPaging(colliding.Name);
        }
    }
}
