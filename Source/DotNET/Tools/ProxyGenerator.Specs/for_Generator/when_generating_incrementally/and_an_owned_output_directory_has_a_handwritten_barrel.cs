// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_an_owned_output_directory_has_a_handwritten_barrel : given.a_previous_generation
{
    string _barrel;
    string _barrelContent;

    void Establish()
    {
        _barrel = Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts");
        _barrelContent = "// Handwritten barrel documentation.\n";
        File.WriteAllText(_barrel, _barrelContent);
    }

    async Task Because() => Result = await RunGenerator(false, "--owns-output-directory", "--skip-index-generation", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_keep_the_handwritten_barrel() => File.ReadAllText(_barrel).ShouldEqual(_barrelContent);
}
