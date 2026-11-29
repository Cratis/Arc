// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Mcp.for_McpVectors.given;

namespace Cratis.Arc.Mcp.for_McpVectors;

public class when_writing_public_refusals : Specification
{
    static readonly string[] _refusals =
    [
        "pat-only-missing-credential",
        "oauth-only-missing-credential",
        "combined-missing-credential",
        "oauth-only-scope-step-up",
        "combined-scope-step-up",
        "pat-policy-denial-no-oauth-step-up",
        "oauth-scopes-do-not-grant-product-roles",
        "mcp-errors-never-redirect"
    ];

    readonly List<string> _mismatches = [];

    async Task Because()
    {
        await Replay("2.0.0", McpVectorCases.Base);
        await Replay("2.1.0 overlay", McpVectorCases.Overlay);
    }

    [Fact] void should_match_the_pinned_refusals_and_existing_body_bytes() => _mismatches.ShouldBeEmpty();

    async Task Replay(string version, McpVectorFile file)
    {
        foreach (var id in _refusals)
        {
            var mismatches = await McpVectorRunner.Check(id, file.Cases[id], file.Defaults, publicRefusal: true);
            _mismatches.AddRange(mismatches.Select(mismatch => $"{version}: {mismatch}"));
        }
    }
}
