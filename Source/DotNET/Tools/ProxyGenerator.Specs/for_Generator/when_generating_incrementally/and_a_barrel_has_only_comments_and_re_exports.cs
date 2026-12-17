// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_barrel_has_only_comments_and_re_exports : given.a_barrel_beside_a_removed_proxy
{
    protected override string BarrelContent => "// generated\n/* a\n * note */\n\nexport * from './DeterministicProxyFirst';\n";

    async Task Because() => Result = await RunGenerator(false, "--owns-output-directory", "--skip-index-generation", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_barrel() => File.Exists(Barrel).ShouldBeFalse();
}
