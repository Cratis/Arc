// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Cratis.Arc.Mcp.for_McpEndpoint.given;

[NonController]
[ApiController]
[Route("filtered-controller-queries")]
[AllowAnonymous]
public class FilteredControllerQueries(McpProbe probe) : ControllerBase
{
    [HttpGet("restricted")]
    [TypeFilter(typeof(DenyForSpecs))]
    public string ReadRestricted()
    {
        probe.Record("restricted", null, null);
        return "restricted";
    }

    [HttpGet("ordinary")]
    public string ReadOrdinary()
    {
        probe.Record("ordinary", null, null);
        return "ordinary";
    }

    public class DenyForSpecs : IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext context) => context.Result = new StatusCodeResult(403);
    }
}
