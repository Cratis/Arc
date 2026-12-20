// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_the_older_state_has_no_barrel_creation_record : given.a_previous_generation
{
    void Establish()
    {
        var state = JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject();
        state.Remove(nameof(GenerationState.CreatedBarrels));
        File.WriteAllText(StateFile, state.ToJsonString());
    }

    async Task Because() => Result = await RunGenerator(true, "--owns-output-directory", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_keep_the_barrel() => File.Exists(Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts")).ShouldBeTrue();
}
