// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Commands.for_CommandActionFilter.when_executing;

public class and_an_execution_route_ends_with_validate : given.a_post_request_for_a_command_action
{
    bool _executed;

    void Establish()
    {
        _actionContext.HttpContext.Request.Path = "/commands/validate";
        _actionContext.HttpContext.SetEndpoint(new Endpoint(null, EndpointMetadataCollection.Empty, null));
    }

    async Task Because() => await _filter.OnActionExecutionAsync(_actionContext, () =>
    {
        _executed = true;
        return Task.FromResult(_executedContext);
    });

    [Fact] void should_execute_the_action() => _executed.ShouldBeTrue();
}
