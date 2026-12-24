// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes;

public class when_mapping_queries_without_their_names : given.a_host_for_an_assembly_with_proxies
{
    void Establish()
    {
        _options.GeneratedApis.RoutePrefix = "/V1/";
        _options.GeneratedApis.SegmentsToSkipForRoute = 2;
        _options.GeneratedApis.IncludeQueryNameInRoute = false;
    }

    void Because() => MapQueries();

    [Fact] void should_warn_only_about_the_query_name() => Warnings.Single().ShouldContain("CratisProxiesSkipQueryNameInRoute is 'False' in the build, but GeneratedApis:IncludeQueryNameInRoute is 'False'");
}
