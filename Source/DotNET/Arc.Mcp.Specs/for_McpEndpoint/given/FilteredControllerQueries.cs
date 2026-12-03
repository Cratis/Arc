// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Cratis.Arc.Mcp.for_McpEndpoint.given;

[NonController]
[ApiController]
[Route("filtered-controller-queries")]
public class FilteredControllerQueries(McpProbe probe) : ControllerBase
{
    [HttpGet("restricted")]
    [AllowAnonymous]
    [TypeFilter(typeof(DenyForSpecs))]
    public string ReadRestricted()
    {
        probe.Record("restricted", null, null);
        return "restricted";
    }

    [HttpGet("ordinary")]
    [FormatFilter]
    [AllowAnonymous]
    public string ReadOrdinary()
    {
        probe.Record("ordinary", null, null);
        return "ordinary";
    }

    [HttpGet("endpoint-policy")]
    [Cratis.Arc.Authorization.AllowAnonymous]
    public string ReadEndpointPolicyRestricted()
    {
        probe.Record("endpoint-policy", null, null);
        return "endpoint-policy";
    }

    [HttpGet("endpoint-requirement")]
    [Cratis.Arc.Authorization.AllowAnonymous]
    public string ReadEndpointRequirementRestricted()
    {
        probe.Record("endpoint-requirement", null, null);
        return "endpoint-requirement";
    }

    public class DenyForSpecs : IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext context) => context.Result = new StatusCodeResult(403);
    }
}
