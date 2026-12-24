// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes;

public class when_mapping_queries_that_only_use_custom_routes : given.a_host_for_an_assembly_with_proxies
{
    void Establish() => _performer.CustomRoute.Returns("/invoices");

    void Because() => MapQueries();

    [Fact] void should_not_warn() => Warnings.ShouldBeEmpty();
}
