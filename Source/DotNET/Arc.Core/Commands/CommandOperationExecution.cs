// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OneOf;

namespace Cratis.Arc.Commands;

/// <summary>
/// Owns a preflighted flat invocation journal and commit-aware, cooperative recovery.
/// </summary>
internal sealed class CommandOperationExecution
{
    readonly List<Invocation> _planned = [];
    readonly List<CommandOperationOutcome> _outcomes = [];
    readonly TimeSpan _timeout;
    readonly TimeSpan _afterCommitTimeout;
    readonly TimeProvider _timeProvider;
    readonly CommandOperationFrame _frame;
    readonly ILogger<CommandOperationExecution>? _logger;
    CommandResult? _originalResult;
    string[]? _originalFailure;
    CommandOperationFailureSource _failureSource;
    int? _failedInvocation;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandOperationExecution"/> class by validating and preflighting all declarations.
    /// </summary>
    /// <param name="operations">Ordered declarations.</param>
    /// <param name="serviceProvider">The originating command service provider.</param>
    /// <param name="frame">The owning flat command boundary.</param>
    public CommandOperationExecution(IEnumerable<ICommandOperation> operations, IServiceProvider serviceProvider, CommandOperationFrame frame)
    {
        _frame = frame;
        _timeProvider = serviceProvider.GetService<CommandOperationBudgetClock>()?.Time ?? TimeProvider.System;
        _logger = serviceProvider.GetService<ILogger<CommandOperationExecution>>();
        _timeout = serviceProvider.GetService<IOptions<CommandOperationOptions>>()?.Value.CompensationTimeout ?? TimeSpan.FromSeconds(30);
        if (_timeout <= TimeSpan.Zero || _timeout.TotalMilliseconds > uint.MaxValue - 1)
        {
            throw new InvalidCommandOperation("CompensationTimeout must be positive and at most 4294967294 milliseconds.");
        }

        _afterCommitTimeout = serviceProvider.GetService<IOptions<CommandOperationOptions>>()?.Value.AfterCommitTimeout ?? TimeSpan.FromSeconds(30);
        if (_afterCommitTimeout <= TimeSpan.Zero || _afterCommitTimeout.TotalMilliseconds > uint.MaxValue - 1)
        {
            throw new InvalidCommandOperation("AfterCommitTimeout must be positive and at most 4294967294 milliseconds.");
        }

        // Validate every declaration before resolving any dependency, then preflight both methods before user execution.
        var metadata = operations.Select(operation => (Operation: operation, Invoker: CommandOperationInvokers.Get(operation.GetType()))).ToArray();
        foreach (var (operation, invoker) in metadata)
        {
            _planned.Add(new(operation, invoker, Resolve(invoker.ExecuteParameters, serviceProvider), Resolve(invoker.CompensateParameters, serviceProvider), Resolve(invoker.AfterCommitParameters, serviceProvider)));
        }
    }

    /// <summary>
    /// Gets a value indicating whether any planned operation declares AfterCommit.
    /// </summary>
    public bool HasAfterCommit => _planned.Exists(invocation => invocation.Invoker.AfterCommit is not null);

    /// <summary>
    /// Normalizes tuples and the active union branch without interpreting ordinary collections.
    /// </summary>
    /// <param name="value">The returned graph.</param>
    /// <returns>Ordered leaf values.</returns>
    public static IEnumerable<object> Flatten(object? value) => value switch
    {
        null => [],
#if NET11_0_OR_GREATER
        IUnion union => Flatten(CommandUnionValue.Active(union)),
#endif
        IMonadValue monad => Flatten(monad.Value),
        IOneOf oneOf => Flatten(oneOf.Value),
        ITuple tuple => Enumerable.Range(0, tuple.Length).SelectMany(index => Flatten(tuple[index])),
        _ => [value]
    };

    /// <summary>
    /// Reads explicit integration commit facts, never command success.
    /// </summary>
    /// <param name="scopes">Preflighted compatible scopes.</param>
    /// <param name="context">The command context.</param>
    /// <returns>The participant's reported facts.</returns>
    public static CommandCommitDisposition Disposition(ICommandExecutionScope[] scopes, CommandContext context)
    {
        var participant = scopes.OfType<ICommandOperationExecutionScope>().SingleOrDefault(scope => scope.IsCommitParticipant);

        return participant?.GetCommitDisposition(context) ?? CommandCommitDisposition.NoCommit;
    }

    /// <summary>
    /// Freezes the first failure independently of the mutable command result.
    /// </summary>
    /// <param name="result">Observed command outcome.</param>
    /// <param name="source">The phase that failed.</param>
    public void CaptureFailure(CommandResult result, CommandOperationFailureSource source)
    {
        if (_originalFailure is null && !result.IsSuccess)
        {
            _originalFailure = result.ExceptionMessages.ToArray();
            _originalResult = new CommandResult
            {
                IsAuthorized = result.IsAuthorized,
                AuthorizationFailureReason = result.AuthorizationFailureReason,
                AuthorizationConfigurationFailed = result.AuthorizationConfigurationFailed,
                ValidationResults = result.ValidationResults.ToArray(),
                ExceptionMessages = _originalFailure,
                ExceptionStackTrace = result.ExceptionStackTrace
            };
            _failureSource = source;
        }
    }

    /// <summary>
    /// Executes sequentially and registers each invocation immediately before entry.
    /// </summary>
    /// <param name="cancellationToken">Forward cancellation.</param>
    /// <returns>Observed completion of all invocations.</returns>
    public async Task Execute(CancellationToken cancellationToken)
    {
        for (var index = 0; index < _planned.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var invocation = _planned[index];
            BindContext(invocation.Invoker.ExecuteParameters, invocation.ExecuteArguments, null, cancellationToken);

            // Entry is recorded immediately before the call, not while planning the batch.
            _outcomes.Add(new(index, invocation.Operation.GetType(), false, CommandOperationCompensation.NotNeeded));
            try
            {
                using (CommandOperationPhaseScope.Enter(invocation.Operation.GetType(), index, CommandOperationPhase.Execute))
                {
                    await invocation.Invoker.Execute(invocation.Operation, invocation.ExecuteArguments);
                }

                _outcomes[index] = _outcomes[index] with { ExecutionCompleted = true };
            }
            catch (Exception)
            {
                _failedInvocation = index;
                throw;
            }

            // A nested pipeline call returns a failed CommandResult rather than throwing. Do not let an operation
            // discard that result and silently continue the batch or commit its enclosing command.
            _frame.ValidateNoNewNestedCommands(0);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Restores original failure facts before another scope can decide whether to commit.
    /// </summary>
    /// <param name="result">The mutable result shared by execution scopes.</param>
    public void RestoreFailure(CommandResult result)
    {
        if (_originalResult is not null)
        {
            result.IsAuthorized &= _originalResult.IsAuthorized;
            result.AuthorizationConfigurationFailed |= _originalResult.AuthorizationConfigurationFailed;
            result.ValidationResults = result.ValidationResults.Union(_originalResult.ValidationResults).ToArray();
            result.ExceptionMessages = result.ExceptionMessages.Union(_originalResult.ExceptionMessages).ToArray();
            if (string.IsNullOrEmpty(result.AuthorizationFailureReason))
            {
                result.AuthorizationFailureReason = _originalResult.AuthorizationFailureReason;
            }

            if (!result.ExceptionStackTrace.Contains(_originalResult.ExceptionStackTrace, StringComparison.Ordinal))
            {
                result.ExceptionStackTrace = string.Join(Environment.NewLine, _originalResult.ExceptionStackTrace, result.ExceptionStackTrace);
            }
        }
    }

    /// <summary>
    /// Attempts eligible recovery and publishes immutable server-only observations.
    /// </summary>
    /// <param name="result">The final transport result, without recovery internals.</param>
    /// <param name="disposition">Integration-reported commitment.</param>
    /// <returns>Completion of all possible recovery callbacks.</returns>
    public async Task Recover(CommandResult result, CommandCommitDisposition disposition)
    {
        RestoreFailure(result);
        var requiresRecovery = _originalFailure is not null && _outcomes.Count > 0;
        var eligible = disposition is CommandCommitDisposition.NoCommit or CommandCommitDisposition.NotCommitted;
        var status = CommandRecoveryStatus.NotNeeded;
        if (requiresRecovery && !eligible)
        {
            status = disposition == CommandCommitDisposition.Committed ? CommandRecoveryStatus.Suppressed : CommandRecoveryStatus.Indeterminate;
            for (var index = 0; index < _outcomes.Count; index++)
            {
                _outcomes[index] = _outcomes[index] with { Compensation = CommandOperationCompensation.Suppressed };
            }
        }
        else if (requiresRecovery)
        {
            using var cleanup = new CancellationTokenSource(_timeout);
            for (var index = _outcomes.Count - 1; index >= 0; index--)
            {
                var invocation = _planned[index];
                var outcome = _outcomes[index];
                if (invocation.Invoker.Compensate is null)
                {
                    _outcomes[index] = outcome with { Compensation = CommandOperationCompensation.NotAvailable };
                    continue;
                }

                if (cleanup.IsCancellationRequested)
                {
                    _outcomes[index] = outcome with { Compensation = CommandOperationCompensation.BudgetExpired };
                    continue;
                }

                var failure = new CommandOperationFailure(index, outcome.ExecutionCompleted, _failedInvocation == index, _failureSource, disposition, _originalFailure!);
                BindContext(invocation.Invoker.CompensateParameters, invocation.CompensateArguments, failure, cleanup.Token);
                var previousNestedAttempts = _frame.NestedCommandAttempts;
                try
                {
                    using (CommandOperationPhaseScope.Enter(invocation.Operation.GetType(), index, CommandOperationPhase.Compensate))
                    {
                        await invocation.Invoker.Compensate(invocation.Operation, invocation.CompensateArguments);
                    }

                    _frame.ValidateNoNewNestedCommands(previousNestedAttempts);
                    _outcomes[index] = outcome with { Compensation = CommandOperationCompensation.Completed };
                }
                catch (Exception exception)
                {
                    // Recovery failures never replace the original command failure or prevent the next eligible callback.
                    _outcomes[index] = outcome with { Compensation = CommandOperationCompensation.Failed, CompensationFailure = exception.Message };
                    RecordDiagnostic(() => _logger?.CompensationFailed(result.CorrelationId.ToString(), index, outcome.OperationType.FullName ?? outcome.OperationType.Name, exception));
                }
            }

            status = _outcomes.TrueForAll(outcome => outcome.Compensation == CommandOperationCompensation.Completed)
                ? CommandRecoveryStatus.Completed : CommandRecoveryStatus.Incomplete;
        }

        // Retrying re-runs the operations. Do not invite it while an operation that ran has not been undone.
        if (requiresRecovery && status != CommandRecoveryStatus.Completed)
        {
            result.IsRetryable = false;
            result.RetryAfter = null;
        }

        for (var index = 0; index < _outcomes.Count; index++)
        {
            if (_planned[index].Invoker.AfterCommit is not null)
            {
                _outcomes[index] = _outcomes[index] with { AfterCommit = CommandOperationAfterCommit.Skipped };
            }
        }

        result.OperationOutcomes = Array.AsReadOnly(_outcomes.ToArray());
        var compensated = _outcomes.Count(outcome => outcome.Compensation == CommandOperationCompensation.Completed);
        result.Recovery = new(
            disposition,
            status,
            _outcomes.Count,
            _outcomes.Count(outcome => outcome.ExecutionCompleted),
            compensated,
            _outcomes.Count(outcome => outcome.Compensation == CommandOperationCompensation.Failed),
            requiresRecovery ? _outcomes.Count - compensated : 0);
        RecordDiagnostic(() => _logger?.RecoveryObserved(result.CorrelationId.ToString(), disposition, status, _outcomes.Count, compensated, result.Recovery.UncompensatedCount));
    }

    /// <summary>
    /// Runs declared AfterCommit methods in forward order after the command committed and succeeded. Failures are isolated,
    /// reported on the outcomes only, and never change the committed result. Failure text carries the exception type only;
    /// exception messages, resolved arguments and operation state are never included. All hooks share one budget that starts
    /// with the post-commit phase. Each hook receives the token cancelled when that shared budget elapses and is awaited to
    /// completion; a hook must honour that token, as a command handler must honour cancellation, because one that ignores it
    /// holds the response. A hook that ends after the deadline, or is not started because the deadline passed, is reported as
    /// <see cref="CommandOperationAfterCommit.BudgetExpired"/>.
    /// </summary>
    /// <param name="result">The committed result.</param>
    /// <returns>Completion of all AfterCommit calls, or of the wait for them.</returns>
    public async Task RunAfterCommit(CommandResult result)
    {
        if (!HasAfterCommit)
        {
            return;
        }

        // One budget for the whole post-commit phase, independent of the request, as Recover does for compensation.
        using var budget = new CancellationTokenSource(_afterCommitTimeout, _timeProvider);
        for (var index = 0; index < _outcomes.Count; index++)
        {
            var invocation = _planned[index];
            var outcome = _outcomes[index];
            if (!outcome.ExecutionCompleted || invocation.Invoker.AfterCommit is null)
            {
                continue;
            }

            if (budget.IsCancellationRequested)
            {
                _outcomes[index] = outcome with { AfterCommit = CommandOperationAfterCommit.BudgetExpired };
                continue;
            }

            // Every hook receives the one shared budget token. The hook is always awaited to completion while the scope that
            // owns its services is still alive.
            BindContext(invocation.Invoker.AfterCommitParameters, invocation.AfterCommitArguments, null, budget.Token);

            try
            {
                using (CommandOperationPhaseScope.Enter(invocation.Operation.GetType(), index, CommandOperationPhase.AfterCommit))
                {
                    await invocation.Invoker.AfterCommit(invocation.Operation, invocation.AfterCommitArguments);
                }

                _outcomes[index] = outcome with { AfterCommit = budget.IsCancellationRequested ? CommandOperationAfterCommit.BudgetExpired : CommandOperationAfterCommit.Completed };
            }
            catch (OperationCanceledException) when (budget.IsCancellationRequested)
            {
                _outcomes[index] = outcome with { AfterCommit = CommandOperationAfterCommit.BudgetExpired };
            }
            catch (Exception exception)
            {
                // The exception message can carry a secret, so only its type is recorded or logged.
                var failure = $"AfterCommit failed: {exception.GetType().FullName}";
                _outcomes[index] = outcome with { AfterCommit = CommandOperationAfterCommit.Failed, AfterCommitFailure = failure };
                RecordDiagnostic(() => _logger?.AfterCommitFailed(result.CorrelationId.ToString(), index, outcome.OperationType.FullName ?? outcome.OperationType.Name, failure));
            }
        }

        result.OperationOutcomes = Array.AsReadOnly(_outcomes.ToArray());
    }

    static void RecordDiagnostic(Action log)
    {
        try
        {
            log();
        }
        catch (Exception exception)
        {
            // Observability must not interrupt recovery or replace its original failure. Retain a sanitized tracing
            // signal when a custom logging provider fails; never retry a failing provider during recovery.
            Activity.Current?.AddEvent(new ActivityEvent("command.operation.logging.failed", tags: new ActivityTagsCollection
            {
                { "exception.type", exception.GetType().FullName }
            }));
        }
    }

    static object?[] Resolve(IReadOnlyList<Type> parameters, IServiceProvider serviceProvider) => parameters.Select(type =>
        type == typeof(CancellationToken) || type == typeof(CommandOperationFailure) ? null : serviceProvider.GetRequiredService(type)).ToArray();

    static void BindContext(IReadOnlyList<Type> parameters, object?[] arguments, CommandOperationFailure? failure, CancellationToken cancellationToken)
    {
        for (var index = 0; index < parameters.Count; index++)
        {
            if (parameters[index] == typeof(CancellationToken))
            {
                arguments[index] = cancellationToken;
            }
            else if (parameters[index] == typeof(CommandOperationFailure))
            {
                arguments[index] = failure;
            }
        }
    }

    sealed record Invocation(ICommandOperation Operation, CommandOperationInvoker Invoker, object?[] ExecuteArguments, object?[] CompensateArguments, object?[] AfterCommitArguments);
}
