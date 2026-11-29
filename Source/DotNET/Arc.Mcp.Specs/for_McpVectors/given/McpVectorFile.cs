// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Arc.Mcp.for_McpVectors.given;

/// <summary>A version-specific set of inputs and case defaults.</summary>
/// <param name="Defaults">The fixture defaults.</param>
/// <param name="Cases">The fixtures by published case ID.</param>
internal sealed record McpVectorFile(JsonNode Defaults, IReadOnlyDictionary<string, JsonNode> Cases);
