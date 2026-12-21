// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Validation;
using Cratis.Execution;
using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Commands.for_CommandHttpResponseExtensions;

public class when_setting_the_status_code_for_a_retryable_result_merged_with_a_validation_failure : Specification
{
    HttpResponse _response;

    void Establish() => _response = new DefaultHttpContext().Response;

    void Because()
    {
        var result = CommandResult.Retryable(CorrelationId.New(), "Please retry", TimeSpan.FromSeconds(3));
        result.MergeWith(new CommandResult { ValidationResults = [ValidationResult.Error("invalid")] });
        _response.SetResponseStatusCode(result);
    }

    [Fact] void should_report_bad_request() => _response.StatusCode.ShouldEqual(StatusCodes.Status400BadRequest);
    [Fact] void should_not_send_a_retry_after_header() => _response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
}
