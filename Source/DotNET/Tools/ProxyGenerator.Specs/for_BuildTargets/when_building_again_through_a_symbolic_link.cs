// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_BuildTargets;

public class when_building_again_through_a_symbolic_link : given.a_web_application_reachable_through_a_symbolic_link
{
    protected override string OutputPath => "bin/Debug/";
    protected override string RealOutputDirectory => Path.Combine(RealParent, "App", "bin", "Debug");

    Task Because() => BuildThroughTheRealPathAndThenTheLink();

    [Fact] void should_build_through_the_real_path() => _throughRealPath.ExitCode.ShouldEqual(0);
    [Fact] void should_build_through_the_symbolic_link() => _throughLink.ExitCode.ShouldEqual(0);
    [Fact] void should_generate_proxies_on_the_build_through_the_symbolic_link() => _throughLink.Output.ShouldContain("ProxiesOutputPath :");
    [Fact] void should_keep_the_dependency_manifest() => File.Exists(OutputFile("Fixture.deps.json")).ShouldBeTrue();
    [Fact] void should_keep_the_runtime_configuration() => File.Exists(OutputFile("Fixture.runtimeconfig.json")).ShouldBeTrue();
}
