// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes;

public class when_mapping_commands_with_other_route_settings : given.a_host_for_an_assembly_with_proxies
{
    void Because() => MapCommands();

    [Fact] void should_warn_once_for_every_differing_setting() => Warnings.Length.ShouldEqual(3);
    [Fact] void should_name_both_prefix_settings_and_values() => Warnings[0].ShouldContain("SliceLocationConsumer can call URLs this host does not map: CratisProxiesApiPrefix is 'v1' in the build, but GeneratedApis:RoutePrefix is 'api'");
    [Fact] void should_name_both_segment_settings_and_values() => Warnings[1].ShouldContain("CratisProxiesSegmentsToSkip is '2' in the build, but GeneratedApis:SegmentsToSkipForRoute is '0'");
    [Fact] void should_name_both_command_name_settings_and_values() => Warnings[2].ShouldContain("CratisProxiesSkipCommandNameInRoute is 'True' in the build, but GeneratedApis:IncludeCommandNameInRoute is 'True'");
}
