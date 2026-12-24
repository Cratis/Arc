// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes;

public class when_mapping_commands_with_the_same_route_settings : given.a_host_for_an_assembly_with_proxies
{
    void Establish()
    {
        _options.GeneratedApis.RoutePrefix = "/V1/";
        _options.GeneratedApis.SegmentsToSkipForRoute = 2;
        _options.GeneratedApis.IncludeCommandNameInRoute = false;
    }

    void Because() => MapCommands();

    [Fact] void should_not_warn() => Warnings.ShouldBeEmpty();
}
