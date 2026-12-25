// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Reflection.Emit;

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes;

public class when_mapping_commands_of_an_endpoint_group_with_another_prefix : given.a_host_for_an_assembly_with_proxies
{
    void Establish()
    {
        _options.EndpointGroups.Assign("internal", 5001).SetRoutePrefix("internal", "internal-api");
        _handler.CommandType.Returns(CommandInGroup("internal"));
    }

    void Because() => MapCommands();

    [Fact] void should_compare_with_the_prefix_of_the_group() => Warnings.Single().ShouldContain("CratisProxiesApiPrefix is 'api' in the build, but EndpointGroups:RoutePrefixes:internal is 'internal-api'");

    static Type CommandInGroup(string group)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("GroupedProxies"), AssemblyBuilderAccess.Run);
        var metadata = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
        assembly.SetCustomAttribute(new CustomAttributeBuilder(metadata, ["Cratis.Arc.Proxies.ApiPrefix", "api"]));
        assembly.SetCustomAttribute(new CustomAttributeBuilder(metadata, ["Cratis.Arc.Proxies.SegmentsToSkip", "0"]));
        assembly.SetCustomAttribute(new CustomAttributeBuilder(metadata, ["Cratis.Arc.Proxies.EndpointGroup", group]));
        var type = assembly.DefineDynamicModule("GroupedProxies").DefineType("Orders.RebuildIndex", TypeAttributes.Public);
        type.SetCustomAttribute(new CustomAttributeBuilder(typeof(EndpointGroupAttribute).GetConstructor([typeof(string)])!, [group]));
        return type.CreateType();
    }
}
