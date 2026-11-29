// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Mcp.for_McpVectors.given;
using Cratis.Arc.Specs;

namespace Cratis.Arc.Mcp.for_McpVectors;

public class when_accounting_for_the_bundle : Specification
{
    const string DpopFolder = "identity-dpop-v1/";

    JsonElement _ownership;
    IdentityVectorBundle _bundle;

    void Establish()
    {
        using var stream = typeof(when_accounting_for_the_bundle).Assembly.GetManifestResourceStream("IdentityVectorOwnership.json")!;
        using var document = JsonDocument.Parse(stream);
        _ownership = document.RootElement.Clone();
        _bundle = IdentityVectorBundle.Pinned;
    }

    [Fact] void should_account_for_every_inventoried_folder() => CheckCounts(_ownership.GetProperty("folders"), _bundle.Paths.Select(path => path.Split('/')[0]));
    [Fact] void should_account_for_every_dpop_file_by_its_contract_action() => CheckCounts(_ownership.GetProperty("dpopActions"), DpopActions());
    [Fact] void should_dispose_each_base_case_exactly_once() => CheckMcpCases(McpVectorCases.Base, 48);
    [Fact] void should_dispose_each_overlay_mcp_case_exactly_once() => CheckMcpCases(McpVectorCases.Overlay, 48);

    [Fact]
    void should_account_for_every_overlay_catalog_case()
    {
        var cases = _ownership.GetProperty("overlayCatalog").EnumerateObject().ToArray();
        cases.Select(item => item.Name).Order(StringComparer.Ordinal).ToArray().ShouldEqual(McpVectorCases.OverlayCatalog.Cases.Keys.Order(StringComparer.Ordinal).ToArray());
        cases.Length.ShouldEqual(9);
        cases.All(item => !string.IsNullOrWhiteSpace(item.Value.GetString())).ShouldBeTrue();
    }

    static void CheckCounts(JsonElement expected, IEnumerable<string> items)
    {
        var actual = items.CountBy(item => item, StringComparer.Ordinal).OrderBy(item => item.Key, StringComparer.Ordinal).ToArray();
        var dispositions = expected.EnumerateObject().ToArray();
        actual.ShouldEqual(dispositions.Select(item => KeyValuePair.Create(item.Name, item.Value.GetProperty("fileCount").GetInt32())).OrderBy(item => item.Key, StringComparer.Ordinal).ToArray());
        dispositions.All(item => !string.IsNullOrWhiteSpace(item.Value.GetProperty("reason").GetString())).ShouldBeTrue();
    }

    static void CheckMcpCases(McpVectorFile file, int count)
    {
        var applicable = McpVectorRunner.Applicable.ToArray();
        applicable.Length.ShouldEqual(15);
        var accounted = applicable.Concat(McpVectorRunner.NotReplayed.Keys).Order(StringComparer.Ordinal).ToArray();
        accounted.ShouldEqual(file.Cases.Keys.Order(StringComparer.Ordinal).ToArray());
        accounted.Length.ShouldEqual(count);
        McpVectorRunner.NotReplayed.Values.All(reason => !string.IsNullOrWhiteSpace(reason)).ShouldBeTrue();
    }

    IEnumerable<string> DpopActions() => _bundle.Paths.Where(path => path.StartsWith(DpopFolder, StringComparison.Ordinal))
        .Select(path => _bundle.Json(path).GetProperty("when").GetProperty("action").GetString()!);
}
