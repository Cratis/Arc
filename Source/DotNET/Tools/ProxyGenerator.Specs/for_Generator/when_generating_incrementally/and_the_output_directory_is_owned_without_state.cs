// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_the_output_directory_is_owned_without_state : given.a_previous_generation
{
    void Establish() => File.Delete(StateFile);

    async Task Because() => Result = await RunGenerator(false, "--owns-output-directory", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_not_save_state() => File.Exists(StateFile).ShouldBeFalse();
}
