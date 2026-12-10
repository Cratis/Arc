// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_failure_involves_secrets : given.an_operation_pipeline
{
    const string Secret = "s3cr3t-sign-in-token";

    CapturingProvider _logs;

    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
        _logs = new();
        _services.AddSingleton(new SecretHolder(Secret));
        _services.AddLogging(builder => builder.AddProvider(_logs));
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new SecretOperation(Secret)]));

    [Fact] void should_report_the_failure() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Failed);
    [Fact] void should_have_logged_the_failure() => _logs.Lines.ShouldNotBeEmpty();
    [Fact] void should_not_include_secrets_in_the_outcome() => _result.OperationOutcomes[0].AfterCommitFailure.ShouldNotContain(Secret);
    [Fact] void should_record_the_exception_type() => _result.OperationOutcomes[0].AfterCommitFailure.ShouldContain(nameof(LeakyException));
    [Fact] void should_not_include_secrets_in_logs() => _logs.Lines.Exists(line => line.Contains(Secret, StringComparison.Ordinal)).ShouldBeFalse();

    public record SecretHolder(string Value);

    public record SecretOperation(string Token) : ICommandOperation
    {
        public void Execute() { }
        public void AfterCommit(SecretHolder holder) => throw new LeakyException(holder.Value);
    }

    public class LeakyException(string secret) : Exception($"delivery failed for {secret}")
    {
        public string Secret { get; } = secret;

        public override string ToString() => $"{base.ToString()} {Secret}";
    }

    sealed class CapturingProvider : ILoggerProvider
    {
        public List<string> Lines { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Lines);

        public void Dispose()
        {
        }
    }

    sealed class CapturingLogger(List<string> lines) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state)
            where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                lock (lines)
                {
                    lines.Add($"{formatter(state, exception)} {exception}");
                }
            }
        }
    }

    sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
