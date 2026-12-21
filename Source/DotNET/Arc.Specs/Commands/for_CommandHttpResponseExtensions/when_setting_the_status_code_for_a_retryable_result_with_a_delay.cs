// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;
using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Commands.for_CommandHttpResponseExtensions;

public class when_setting_the_status_code_for_a_retryable_result_with_a_delay : Specification
{
    HttpResponse _responseWithDelay;
    HttpResponse _responseWithoutDelay;

    void Establish()
    {
        _responseWithDelay = new DefaultHttpContext().Response;
        _responseWithoutDelay = new DefaultHttpContext().Response;
    }

    void Because()
    {
        var id = CorrelationId.New();
        _responseWithDelay.SetResponseStatusCode(CommandResult.Retryable(id, "Please retry", TimeSpan.FromMilliseconds(1500)));
        _responseWithoutDelay.SetResponseStatusCode(CommandResult.Retryable(id, "Please retry"));
    }

    [Fact] void should_report_service_unavailable() => _responseWithDelay.StatusCode.ShouldEqual(StatusCodes.Status503ServiceUnavailable);
    [Fact] void should_round_up_the_retry_delay_in_the_header() => _responseWithDelay.Headers.RetryAfter.ToString().ShouldEqual("2");
    [Fact] void should_omit_the_header_when_no_delay_is_supplied() => _responseWithoutDelay.Headers.ContainsKey("Retry-After").ShouldBeFalse();
}
