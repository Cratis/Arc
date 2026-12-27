// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Mvc;

namespace Cratis.Arc.OpenApi.for_OpenApiExtensions.when_generating_a_document.given;

[ApiController]
public class CommandController : ControllerBase
{
    [HttpPost("/controller/command")]
    public void Execute(SampleCommand command) { }

    [HttpPost("/controller/command-with-response")]
    public SampleResponse ExecuteWithResponse(SampleCommand command) => new(command.Name);

    public record SampleCommand(string Name);

    public record SampleResponse(string Name);
}
