// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Auditing;

/// <summary>
/// Represents the default <see cref="IAudit"/>: a structured log entry in the <see cref="AuditTelemetry.Category"/> category, with the
/// <see cref="AuditAction"/> as its event id, and a <see cref="AuditTelemetry.SpanEvent"/> on the current span.
/// </summary>
/// <param name="loggerFactory">The <see cref="ILoggerFactory"/>.</param>
[IgnoreConvention]
public class LoggingAudit(ILoggerFactory loggerFactory) : IAudit
{
    /// <summary>
    /// The message template of an audit entry.
    /// </summary>
    public const string MessageTemplate = "Audit {Action}: subject '{Subject}', tenant '{Tenant}', rehearsal '{Rehearsal}', refusal '{Refusal}', {Detail}";

    static readonly Dictionary<AuditAction, Action<ILogger, AuditAction, string?, string?, string?, string?, string?, Exception?>> _entries =
        Enum.GetValues<AuditAction>().ToDictionary(
            action => action,
            action => LoggerMessage.Define<AuditAction, string?, string?, string?, string?, string?>(
                LogLevel.Information,
                new EventId((int)action, action.ToString()),
                MessageTemplate));

    readonly ILogger _logger = loggerFactory.CreateLogger(AuditTelemetry.Category);

    /// <inheritdoc/>
    public ValueTask Record(AuditRecord record)
    {
        if (_entries.TryGetValue(record.Action, out var write))
        {
            write(_logger, record.Action, record.Subject, record.Tenant, record.Rehearsal, record.Refusal, record.Detail, null);
        }

        Activity.Current?.AddEvent(new ActivityEvent(
            AuditTelemetry.SpanEvent,
            tags: new ActivityTagsCollection
            {
                [AuditTelemetry.Action] = record.Action.ToString(),
                [AuditTelemetry.Tenant] = record.Tenant,
                [AuditTelemetry.Rehearsal] = record.Rehearsal,
                [AuditTelemetry.Refusal] = record.Refusal
            }));
        return ValueTask.CompletedTask;
    }
}
