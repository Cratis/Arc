// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Exceptions.for_ExceptionResponseMapping.when_mapping;

public class when_a_later_failure_has_feedback : given.an_exception_response_mapping
{
    void Because()
    {
        Map();
        _response = new ExceptionResponse(HttpStatusCode.Conflict, "later_failure", null, new PublicFailureFeedback("feedback.later"));
        var laterCommand = CommandResult.Error(_command.CorrelationId, new InvalidOperationException());
        var laterQuery = QueryResult.Error(_query.CorrelationId, new InvalidOperationException());
        ExceptionResponseMapping.Apply(laterCommand, _services, NullLogger.Instance);
        ExceptionResponseMapping.Apply(laterQuery, _services, NullLogger.Instance);
        _command.MergeWith(laterCommand);
        _query.MergeWith(laterQuery);
    }

    [Fact] void should_keep_the_command_code_without_the_later_feedback()
    {
        _command.ErrorCode.ShouldEqual("namespace_closing");
        _command.Feedback.ShouldBeNull();
    }

    [Fact] void should_keep_the_query_code_without_the_later_feedback()
    {
        _query.ErrorCode.ShouldEqual("namespace_closing");
        _query.Feedback.ShouldBeNull();
    }
}
