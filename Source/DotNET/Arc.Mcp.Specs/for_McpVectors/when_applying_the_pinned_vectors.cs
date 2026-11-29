// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Mcp.for_McpVectors.given;

namespace Cratis.Arc.Mcp.for_McpVectors;

public class when_applying_the_pinned_vectors : Specification
{
    readonly List<string> _mismatches = [];

    async Task Because()
    {
        await Replay("2.0.0", McpVectorCases.Base);
        await Replay("2.1.0 overlay", McpVectorCases.Overlay);
    }

    [Fact] void should_match_every_selected_resource_server_response() => _mismatches.ShouldBeEmpty();

    async Task Replay(string version, McpVectorFile file)
    {
        foreach (var id in McpVectorRunner.Applicable)
        {
            var mismatches = await McpVectorRunner.Check(id, file.Cases[id], file.Defaults);
            _mismatches.AddRange(mismatches.Select(mismatch => $"{version}: {mismatch}"));
        }
    }
}
