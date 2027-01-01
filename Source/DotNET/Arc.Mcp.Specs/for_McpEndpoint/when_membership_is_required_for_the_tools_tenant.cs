// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Mcp.for_McpEndpoint.given;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Mcp.for_McpEndpoint;

public class when_membership_is_required_for_the_tools_tenant : an_mcp_host
{
    protected override void ConfigureArcOptions(ArcOptions options)
    {
        options.UseHeaderTenancy();
        options.Tenancy.RequireTenantMembership = true;
    }

    protected override void ConfigureMcp(McpBuilder mcp) =>
        mcp.ExposeQuery<NoteReadModel>(nameof(NoteReadModel.All), "list_notes", "Lists notes.");

    [Theory]
    [InlineData("write_note", """{"text":"note"}""")]
    [InlineData("list_notes", "{}")]
    public async Task should_refuse_without_dispatching(string tool, string arguments)
    {
        Authenticate(CallerCredentialKind.PersonalAccessToken, ReadScope, WriteScope);
        var response = await Post(
            $$$"""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"{{{tool}}}","arguments":{{{arguments}}}}}""",
            customize: request => request.Headers.Add("x-cratis-tenant-id", "tenant-a"));

        response.Status.ShouldEqual(HttpStatusCode.Forbidden);
        response.RefusalError.ShouldEqual("forbidden");
        _probe.Count.ShouldEqual(0);
    }
}
