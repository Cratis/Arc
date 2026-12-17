// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_failed_run_preceded_the_retry : given.a_previous_generation
{
    async Task Establish()
    {
        var assembly = AssemblyFile;
        AssemblyFile = Path.Combine(Folder, "Missing.dll");
        (await RunGenerator()).ExitCode.ShouldEqual(1);
        AssemblyFile = assembly;
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_previously_produced_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_not_claim_the_removed_proxy() => GenerationStateReader.ReadProducedFiles(StateFile).ShouldNotContain(GeneratedFile);
}
