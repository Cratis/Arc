// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Auditing.for_LoggingAudit;

public class when_recording : Specification
{
    ILoggerFactory _loggerFactory;
    ILogger _logger;
    Activity _activity;

    void Establish()
    {
        _logger = Substitute.For<ILogger>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _loggerFactory = Substitute.For<ILoggerFactory>();
        _loggerFactory.CreateLogger(AuditTelemetry.Category).Returns(_logger);
        _activity = new Activity("request").Start();
    }

    async Task Because() => await new LoggingAudit(_loggerFactory).Record(new(AuditAction.RehearsalSelectionRefused, "alice", "acme", "Staging", "none"));

    void Destroy() => _activity.Dispose();

    [Fact] void should_log_in_the_audit_category() => _loggerFactory.Received(1).CreateLogger(AuditTelemetry.Category);

    [Fact]
    void should_log_with_the_action_as_a_stable_event_id() => _logger.Received(1).Log(
        LogLevel.Information,
        Arg.Is<EventId>(_ => _.Id == 9101),
        Arg.Any<Arg.AnyType>(),
        null,
        Arg.Any<Func<Arg.AnyType, Exception?, string>>());

    [Fact] void should_add_a_span_event() => _activity.Events.Single().Name.ShouldEqual(AuditTelemetry.SpanEvent);
    [Fact] void should_name_the_action_on_the_span_event() => _activity.Events.Single().Tags.Single(_ => _.Key == AuditTelemetry.Action).Value.ShouldEqual("RehearsalSelectionRefused");
}
