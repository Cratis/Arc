// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_the_older_state_has_no_barrel_creation_record : given.a_previous_generation
{
    const string Comment = "// Keep this barrel for future exports.";
    const string HandwrittenLine = "export * from './Other'; const keep = 'x';";
    const string ParentExport = "export * from '../shared';";
    const string ExtensionExport = "export * from './Button.js';";
    string _barrel;

    void Establish()
    {
        _barrel = Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts");
        File.AppendAllLines(_barrel, [Comment, HandwrittenLine, ParentExport, ExtensionExport]);
        var state = JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject();
        state.Remove(nameof(GenerationState.CreatedBarrels));
        File.WriteAllText(StateFile, state.ToJsonString());
    }

    async Task Because() => Result = await RunGenerator(true, "--owns-output-directory", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_retain_the_barrel_with_only_its_handwritten_lines() => File.ReadAllLines(_barrel).ShouldEqual([Comment, HandwrittenLine, ParentExport, ExtensionExport]);
}
