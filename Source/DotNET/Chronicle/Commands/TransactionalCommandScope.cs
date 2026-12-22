// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reactive.Disposables;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Chronicle.Aggregates;
using Cratis.Arc.Chronicle.Occurrences;
using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Transactions;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Represents an <see cref="ICommandExecutionScope"/> that makes every command a transactional scope for the events
/// it declares transactional: events returned from the handler and appends through the explicit transactional style
/// enroll in a <see cref="IUnitOfWork"/> bounded by the command, committed atomically when the command succeeds —
/// surfacing any constraint or concurrency violations on the <see cref="CommandResult"/> — and rolled back when the
/// command fails. Immediate appends stay immediate and final, but they are never silently swallowed: a failed
/// immediate append during the command fails the command.
/// </summary>
/// <remarks>
/// A command always owns its transaction; only a nested command — one executed from within another command — joins
/// the outermost command's transaction, and only the outermost commits or rolls back. A unit of work established by
/// other integrations, such as Chronicle's request-level middleware, is left untouched. An aggregate root reuses the
/// command's unit of work and commits it itself; the scope then leaves it alone. The <see cref="IUnitOfWorkManager"/>
/// is resolved from the command's own service provider so the unit of work is created over the tenant-correct event
/// store.
/// </remarks>
[Singleton]
public class TransactionalCommandScope : ICommandOperationExecutionScope, ICommandInvocationExecutionScope
{
    static readonly AsyncLocal<TransactionFrame?> _frames = new();
    static readonly AsyncLocal<CommitObservation?> _committingFlow = new();
    static readonly ConcurrentDictionary<Type, bool> _guardedGeneratedParameters = new();
    static readonly ConditionalWeakTable<CommandContextValues, CommitObservation> _observations = new();

    /// <inheritdoc/>
    public bool IsCommitParticipant => true;

    /// <summary>
    /// Gets freshness captures for the active invocation, without requiring a command outside the pipeline.
    /// </summary>
    internal static FreshIdentifierScopes? CurrentFreshIdentifiers => ActiveFrame()?.FreshIdentifiers;

    /// <summary>
    /// Gets the enforcing unit retained until invocation exit, including after an early aggregate commit.
    /// </summary>
    internal static IUnitOfWork? CurrentProtectedUnit => ActiveFrame()?.Protection?.UnitOfWork;

    /// <inheritdoc/>
    public CommandCommitDisposition GetCommitDisposition(CommandContext context)
    {
        if (!_observations.TryGetValue(context.Values, out var observation))
        {
            return CommandCommitDisposition.Unknown;
        }

        return DispositionOf(observation);
    }

    /// <inheritdoc/>
    public void Begin(CommandContext context)
    {
        if (CommandDecisionPolicy.DeclaredReadProtection > CommandDecisionPolicy.ReadProtection)
        {
            ReadProtectionTelemetry.Record(context.Type, "mode_lowered", reason: $"{CommandDecisionPolicy.DeclaredReadProtection} → {CommandDecisionPolicy.ReadProtection}");
        }
        var readProtected = CommandDecisionPolicy.ReadProtection == ReadProtectionMode.On;
        var frame = CreateFrame(context, readProtected);
        var previous = frame.Previous;
        if (previous is not null)
        {
            EnrollAsChild(previous, frame, context.Type);
        }
        _frames.Value = frame;
        if (!frame.IsControllerAction)
        {
            CommandDecisionReads.Begin(context.Type);
        }
        if (context.ServiceProvider is not { } serviceProvider)
        {
            return;
        }
        if (TryInheritUnit(frame, out var inheritedUnit))
        {
            BeginInherited(context, frame, inheritedUnit, readProtected);
            return;
        }

        BeginOwned(context, frame, serviceProvider);
    }

    /// <inheritdoc/>
    public async Task Complete(CommandContext context, CommandResult result)
    {
        var frame = ActiveFrame();
        if (frame is null || !ReferenceEquals(frame.Values, context.Values))
        {
            // Begin may have thrown before this scope created a frame. Do not complete an enclosing command.
            return;
        }

        if (frame.Owned is { } unbegun && !frame.HasBegun)
        {
            await RollBackFailedBegin(context, result, frame, unbegun);
            return;
        }

        // This scope can complete after the command's causation scope did; deferred work, such as the commit and
        // stream completions enrolled by response value handlers, still happens on the command's behalf.
        using var causation = CommandCausationScope.IsActive
            ? null
            : context.ServiceProvider?.GetService<ICausationManager>()?.BeginScope(CommandCausation.Type, CommandCausation.PropertiesFor(context.Type, context.Command));

        try
        {
            await CompleteFrame(context, result, frame);
        }
        finally
        {
            frame.EnrollmentContributor?.Dispose();
            frame.EnrollmentContributor = null;
        }
    }

    /// <inheritdoc/>
    public void End(CommandContext context)
    {
        var frame = _frames.Value;
        while (frame is not null && !ReferenceEquals(frame.Values, context.Values))
        {
            frame = frame.Previous;
        }
        if (frame?.Exited != false)
        {
            return;
        }

        try
        {
            frame.ReadAllowance?.Dispose();
            frame.Protection?.Dispose();
        }
        finally
        {
            // Restore the invocation even when disposal fails; both registrations must still be disposed.
            using var immediateAppendRefusal = frame.ImmediateAppendRefusal;
            using var enrollmentContributor = frame.EnrollmentContributor;
            frame.Completed = true;
            frame.Exited = true;
            if (frame.Previous is { } previous)
            {
                lock (previous)
                {
                    previous.Children.Remove(frame);
                }
            }
            _frames.Value = frame.Previous ?? frame.Controller;
            PropagateToController(frame);
            ResumeController(frame);
        }
    }

    /// <summary>
    /// Commits an aggregate through the invocation's owner capability when enforcement is active.
    /// </summary>
    /// <param name="unit">The aggregate's unit.</param>
    /// <returns>Whether the protected invocation performed the commit.</returns>
    /// <exception cref="NestedEarlyCompletionUnderReadProtection">A nested command attempted to complete its parent's unit.</exception>
    internal static async Task<bool> CommitAggregate(IUnitOfWork unit)
    {
        OccurrenceExecution.RefuseEarlyCommit();
        var frame = ActiveFrame();
        var ownFrame = frame is not null && ReferenceEquals(frame.UnitOfWork, unit) ? frame : null;
        RefuseNestedEarlyCompletion(ownFrame);
        if (ownFrame?.Protection is null)
        {
            RecordNestedEarlyCompletion(frame);
            return false;
        }
        if (ownFrame.Owned is not { } owned)
        {
            throw new NestedEarlyCompletionUnderReadProtection(ownFrame.CommandType, ownFrame.Previous?.CommandType ?? ownFrame.CommandType);
        }

        await CommitOwned(owned, null);
        return true;
    }

    /// <summary>
    /// Commits an aggregate's unit that no protected owner commits, observing the commit so a temporary refusal is known
    /// to have written nothing.
    /// </summary>
    /// <param name="unit">The aggregate's unit.</param>
    /// <returns>A task that completes when the unit has been committed.</returns>
    internal static async Task CommitObserved(IUnitOfWork unit)
    {
        var observation = OwnedObservationOf(unit);
        if (observation is null)
        {
            await unit.Commit();
            return;
        }

        BeginCommitting(observation);
        try
        {
            await unit.Commit();
        }
        finally
        {
            EndCommitting(observation);
        }

        if (unit.GetAppendErrors().Any() && ClassifyRefusedCommit(unit, observation) == CommandCommitDisposition.NotCommitted)
        {
            observation.CompletionObserved = true;
            observation.Disposition = CommandCommitDisposition.NotCommitted;
        }
    }

    /// <summary>
    /// Gives an aggregate commit that the kernel refused temporarily its retry outcome, taken from the refusal this
    /// scope observed while the unit committed.
    /// </summary>
    /// <param name="unit">The aggregate's unit.</param>
    /// <param name="result">The aggregate's commit result.</param>
    /// <returns>The result, retryable when the commit was refused temporarily.</returns>
    internal static AggregateRootCommitResult ReportCommitRefusal(IUnitOfWork unit, AggregateRootCommitResult result)
    {
        var observation = OwnedObservationOf(unit);
        return observation is null || result.IsSuccess ? result : WithCommitRefusal(result, observation);
    }

    /// <summary>
    /// Reports decision-read conflicts of an early aggregate commit made through the protected owner as read changes,
    /// as completion does for a commit made at the end of the command.
    /// </summary>
    /// <param name="unit">The aggregate's unit.</param>
    /// <param name="result">The aggregate's commit result.</param>
    /// <returns>The result, with conflicting reads reported as read changes.</returns>
    internal static AggregateRootCommitResult ReportReadChanges(IUnitOfWork unit, AggregateRootCommitResult result) =>
        !result.IsSuccess && ActiveFrame() is { Protection: not null, Owned: not null } frame && ReferenceEquals(frame.UnitOfWork, unit)
            ? WithReadChanges(result, unit, new ReadChangeScope(frame.CommandType, Enforcing: true))
            : result;

    /// <summary>
    /// Matches live guarded captures from every active invocation sharing the command's unit.
    /// </summary>
    /// <param name="unit">The receiving unit of work.</param>
    /// <param name="source">The append destination.</param>
    /// <returns>Whether an active invocation captured that destination with a guarded policy.</returns>
    internal static bool MatchesFreshIdentifier(IUnitOfWork unit, EventSourceId source)
    {
        for (var frame = ActiveFrame(); frame is not null; frame = frame.Previous)
        {
            if (CapturesOwn(frame, unit, source))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Defers stream completion until the command transaction's owner succeeds.
    /// </summary>
    /// <param name="context">The current command context.</param>
    /// <param name="completion">The resolved completion.</param>
    /// <returns>Whether an active execution frame accepted the completion.</returns>
    internal static bool EnrollCompletion(CommandContext context, PendingStreamCompletion completion)
    {
        OccurrenceExecution.RefuseStreamCompletion();
        var frame = ActiveFrame();
        if (frame is null || !ReferenceEquals(frame.Values, context.Values))
        {
            return false;
        }

        // A nested command's returned events join its owner's unit of work. Its completions must wait for that
        // owner's commit too, rather than closing a stream while the outer command still holds pending events.
        var owner = frame;
        while (owner.Owned is null && owner.Previous is { Completed: false } previous)
        {
            owner = previous;
        }
        owner.Completions.Add(completion);

        return true;
    }

    static void BeginInherited(CommandContext context, TransactionFrame frame, IUnitOfWork inheritedUnit, bool readProtected)
    {
        // An enforcing unit is retained even after early completion; a nested invocation cannot replace it.
        frame.UnitOfWork = inheritedUnit;
        if (frame.Previous?.Protection is not null)
        {
            frame.Protection = inheritedUnit.EnforceReadProtection();

            // Read regions never cross a command boundary: a nested On command does not inherit an advisory region
            // opened by its caller's body or by an enclosing command that does not enable read protection.
            frame.ReadAllowance = readProtected
                ? inheritedUnit.SuspendReadRegions()
                : inheritedUnit.AllowReads(ReadAllowance.Advisory, "Nested command does not enable read protection");
        }
        RegisterEnrollmentContributor(context, frame, inheritedUnit);
    }

    static void BeginOwned(CommandContext context, TransactionFrame frame, IServiceProvider serviceProvider)
    {
        var unitOfWorkManager = serviceProvider.GetRequiredService<IUnitOfWorkManager>();
        frame.SuspendedUnit = frame.Controller?.UnitOfWork;
        frame.UnitOfWorkManager = unitOfWorkManager;
        var unitOfWork = unitOfWorkManager.Begin(context.CorrelationId);

        // The refusal frame owns keyed completion, including commands with protected reads.
        var owner = OccurrenceExecution.Current is null ? (unitOfWork as UnitOfWork)?.ClaimDecisionReadCommitOwnership() : null;
        var failedAppends = new List<AppendedEventWithResult>();
        var observation = new CommitObservation(unitOfWork);
        _observations.Remove(context.Values);
        _observations.Add(context.Values, observation);
        var observer = new FailedAppendObserver(frame, context.CorrelationId, failedAppends, observation);

        CommandTransaction.Current = unitOfWork;
#pragma warning disable CA2000 // The owned transaction holds the subscriptions and disposes them when the command completes.
        var subscriptions = new CompositeDisposable();
#pragma warning restore CA2000

        // The frame owns the unit before anything else can fail, so completing the failed command rolls it back.
        frame.Owned = new OwnedTransaction(unitOfWork, owner, subscriptions, failedAppends, observation);
        frame.UnitOfWork = unitOfWork;
        SubscribeToAppends(serviceProvider, observer, subscriptions);
        RefuseImmediateAppendsForOccurrence(frame, unitOfWork);
        if (CommandDecisionPolicy.ReadProtection == ReadProtectionMode.On)
        {
            frame.Protection = unitOfWork.EnforceReadProtection();
        }
        RegisterEnrollmentContributor(context, frame, unitOfWork);
        frame.HasBegun = true;
    }

    static void SubscribeToAppends(IServiceProvider serviceProvider, FailedAppendObserver observer, CompositeDisposable subscriptions)
    {
        try
        {
            if (serviceProvider.GetService<IEventLog>()?.AppendOperations is { } eventLog)
            {
                subscriptions.Add(eventLog.Subscribe(observer.Observe));
            }

            // A write to another sequence is final too, so a retry would repeat it. Its failures do not fail the command here.
            if (serviceProvider.GetService<IEventStore>() is { } eventStore)
            {
                foreach (var sequenceId in (EventSequenceId[])[EventSequenceId.Outbox, EventSequenceId.System])
                {
                    if (eventStore.GetEventSequence(sequenceId)?.AppendOperations is { } appendOperations)
                    {
                        subscriptions.Add(appendOperations.Subscribe(observer.ObserveOtherSequence));
                    }
                }
            }
        }
        catch
        {
            subscriptions.Dispose();
            throw;
        }
    }

    static void RefuseImmediateAppendsForOccurrence(TransactionFrame frame, IUnitOfWork unitOfWork)
    {
        if (OccurrenceExecution.Current is not { } occurrenceExecution)
        {
            return;
        }

        try
        {
            frame.ImmediateAppendRefusal = unitOfWork.RefuseImmediateAppends();
        }
        catch (UnitOfWorkImmediateAppendRefusalNotSupported error)
        {
            occurrenceExecution.Refuse(error);
        }
    }

    static void RefuseNestedEarlyCompletion(TransactionFrame? ownFrame)
    {
        if (ownFrame is not { Owned: null, Previous: { } parent })
        {
            return;
        }

        // A nested command declaring On must not complete its parent's unit, whether or not the parent enforces.
        if (ownFrame.Protection is not null || ownFrame.ReadProtected)
        {
            throw new NestedEarlyCompletionUnderReadProtection(ownFrame.CommandType, parent.CommandType);
        }
    }

    static void RecordNestedEarlyCompletion(TransactionFrame? frame)
    {
        if (frame?.Previous is not null && CommandDecisionPolicy.ReadProtection == ReadProtectionMode.Measure)
        {
            ReadProtectionTelemetry.Record(frame.CommandType, "nested_early_completion");
        }
    }

    static bool CapturesOwn(TransactionFrame frame, IUnitOfWork unit, EventSourceId source) =>
        !frame.Completed && ReferenceEquals(frame.UnitOfWork, unit) && frame.FreshIdentifiers.MatchesOwnCapture(source);

    static CommitObservation? OwnedObservationOf(IUnitOfWork unit)
    {
        for (var frame = ActiveFrame(); frame is not null; frame = frame.Previous)
        {
            if (frame.Owned is { } owned && ReferenceEquals(owned.UnitOfWork, unit))
            {
                return owned.Observation;
            }
        }

        return null;
    }

    static CommandCommitDisposition DispositionOf(CommitObservation observation)
    {
        lock (observation)
        {
            // An append outside this unit is not undone by its rollback. A confirmed temporary refusal wrote nothing.
            var committed = observation.ImmediateCommitted || observation.ExternalCommitted ||
                observation.Disposition is CommandCommitDisposition.Committed or CommandCommitDisposition.Mixed;
            var outcomeUnknown = observation.ImmediateOutcomeUnknown || observation.ExternalOutcomeUnknown ||
                observation.Disposition is CommandCommitDisposition.Unknown or CommandCommitDisposition.Mixed ||
                (!observation.CompletionObserved && observation.UnitOfWork.IsCompleted);
            return (committed, outcomeUnknown) switch
            {
                (true, true) => CommandCommitDisposition.Mixed,
                (true, false) => CommandCommitDisposition.Committed,
                (false, true) => CommandCommitDisposition.Unknown,
                (false, false) => observation.Disposition
            };
        }
    }

    static async Task CompleteFrame(CommandContext context, CommandResult result, TransactionFrame frame)
    {
        // Leave this invocation's cache and provenance behind before a nested command resumes its own frame.
        if (!frame.IsControllerAction)
        {
            CommandDecisionReads.End();
        }
        var owned = frame.Owned;

        // Complete is async; a change to AsyncLocal.Value inside it does not propagate to its caller.
        // Mark the shared frame instead so a resumed outer command still owns its transaction.
        frame.Completed = true;
        _frames.Value = frame.Previous;

        MergeOccurrenceRefusal(context, result);

        // The completion helpers return the Task to await instead of being async themselves, so completing a command
        // adds no async state machine (and no extra allocation when the commit suspends) beyond this method's own.
        if (owned is null)
        {
            await CompleteUnowned(frame, result);
            return;
        }

        CommandTransaction.Current = null;
        try
        {
            MergeFailedAppends(context, result, owned);
            RecordImmediateAppendBackstop(context, result, owned.Observation);

            // IsCompleted also means rollback or a commit that threw. Never interpret it as authoritative commitment.
            if (owned.UnitOfWork.IsCompleted && !owned.Observation.CompletionObserved)
            {
                owned.Observation.Disposition = CommandCommitDisposition.Unknown;
            }

            if (result.IsSuccess)
            {
                await CommitPending(frame, owned);
                var commitSucceeded = MergeCommitResult(context, result, frame, owned);
                if (result.IsSuccess && frame.Completions.Count > 0)
                {
                    // A sequence number reported by the unit is not commit evidence: Chronicle also reports one after
                    // rollback or an append that threw. Only this scope's observed successful commit authorizes completion.
                    await CompleteStreamsWhenCommitted(context, result, frame, owned.Observation.CompletionObserved && commitSucceeded);
                }
            }
            else if (!owned.UnitOfWork.IsCompleted)
            {
                await RollBackOwned(frame, owned);
                owned.Observation.CompletionObserved = true;
                owned.Observation.Disposition = CommandCommitDisposition.NotCommitted;
            }
        }
        finally
        {
            owned.Subscription?.Dispose();
        }
    }

    static async Task RollBackFailedBegin(CommandContext context, CommandResult result, TransactionFrame frame, OwnedTransaction owned)
    {
        // Whatever failed the begin can also fail resolving services here, so the rollback depends on none of them.
        if (!frame.IsControllerAction)
        {
            CommandDecisionReads.End();
        }
        frame.Completed = true;
        _frames.Value = frame.Previous;
        CommandTransaction.Current = null;
        try
        {
            MergeOccurrenceRefusal(context, result);
            ClearRetryWhenWritesMayHaveCommitted(result, owned);
            RecordImmediateAppendBackstop(context, result, owned.Observation);
            if (!owned.UnitOfWork.IsCompleted)
            {
                await RollBackOwned(frame, owned);
                owned.Observation.CompletionObserved = true;
                owned.Observation.Disposition = CommandCommitDisposition.NotCommitted;
            }
        }
        finally
        {
            owned.Subscription?.Dispose();
        }
    }

    static void MergeOccurrenceRefusal(CommandContext context, CommandResult result)
    {
        // A nested command can turn a programming error into a result its caller ignores. The shared occurrence
        // still refuses the entire transaction: no participating command may commit it or record a receipt.
        if (OccurrenceExecution.Current?.Refusal is { } refusalError)
        {
            result.MergeWith(CommandResult.Error(context.CorrelationId, refusalError));
        }
    }

    static Task CompleteUnowned(TransactionFrame frame, CommandResult result) =>
        result.IsSuccess ? CompleteStreams(frame, result) : Task.CompletedTask;

    static void MergeFailedAppends(CommandContext context, CommandResult result, OwnedTransaction owned)
    {
        AppendedEventWithResult[] failedAppends;
        lock (owned.FailedAppends)
        {
            failedAppends = [.. owned.FailedAppends];
        }

        // Immediate appends are never silently swallowed: a failed one fails the command — which in turn rolls back
        // everything enrolled in the command's transaction below.
        foreach (var failedAppend in failedAppends.DistinctBy(_ => _.Result))
        {
            var sequence = context.ServiceProvider?.GetService<IEventLog>()?.Id;
            result.MergeWith(sequence is not null ? failedAppend.Result.ToCommandResult(context, sequence) : failedAppend.Result.ToCommandResult());
        }

        ClearRetryWhenWritesMayHaveCommitted(result, owned);
    }

    static void ClearRetryWhenWritesMayHaveCommitted(CommandResult result, OwnedTransaction owned)
    {
        // Retrying re-runs the whole command, so compensation and retry share the same evidence about writes.
        if (DispositionOf(owned.Observation) != CommandCommitDisposition.NotCommitted)
        {
            result.IsRetryable = false;
            result.RetryAfter = null;
        }
    }

    static void RecordImmediateAppendBackstop(CommandContext context, CommandResult result, CommitObservation observation)
    {
        // Fail-loud backstop only: this notification arrives after an immediate append committed without a receipt.
        // Native Chronicle appends are refused up front; retain detection for custom sequence implementations.
        if (OccurrenceExecution.Current is not { } occurrenceExecution || !observation.ImmediateCommitted)
        {
            return;
        }

        occurrenceExecution.RecordImmediateAppend();
        result.MergeWith(CommandResult.Error(context.CorrelationId, "The command appended events outside its unit of work while executing for an occurrence."));
    }

    static Task CommitPending(TransactionFrame frame, OwnedTransaction owned) =>
        owned.UnitOfWork.IsCompleted ? Task.CompletedTask : CommitOwned(owned, frame.ImmediateAppendRefusal);

    static bool MergeCommitResult(CommandContext context, CommandResult result, TransactionFrame frame, OwnedTransaction owned)
    {
        var unitOfWork = owned.UnitOfWork;
        var commitResult = AggregateRootCommitResult.CreateFrom(unitOfWork, []);
        if (!commitResult.IsSuccess)
        {
            var withReadChanges = WithReadChanges(commitResult, unitOfWork, new ReadChangeScope(context.Type, frame.Protection is not null));
            result.MergeWith(WithCommitRefusal(withReadChanges, owned.Observation).ToCommandResult(result.CorrelationId));
            ClearRetryWhenWritesMayHaveCommitted(result, owned);
        }

        return commitResult.IsSuccess;
    }

    static Task CompleteStreamsWhenCommitted(CommandContext context, CommandResult result, TransactionFrame frame, bool committed)
    {
        if (committed)
        {
            return CompleteStreams(frame, result);
        }

        result.MergeWith(CommandResult.Error(context.CorrelationId, "Stream completion was not applied because the command's commit outcome is unknown."));
        return Task.CompletedTask;
    }

    static Task RollBackOwned(TransactionFrame frame, OwnedTransaction owned)
    {
        owned.Observation.Disposition = CommandCommitDisposition.Unknown;
        if (frame.ImmediateAppendRefusal is { } refusal)
        {
            return refusal.Rollback();
        }

        if (HoldsProtectedDecisionReads(owned, out var protectedUnit))
        {
            // Chronicle refuses the public Rollback for an owner-claimed unit with enrolled decision reads, so the failed
            // command rolls back with the capability it claimed when it began. Without decision reads the public
            // Rollback below keeps the exact behaviour commands had before decision reads existed.
            return protectedUnit.RollbackAsOwner(owned.Owner!);
        }

        return owned.UnitOfWork.Rollback();
    }

    static bool HoldsProtectedDecisionReads(OwnedTransaction owned, [NotNullWhen(true)] out UnitOfWork? protectedUnit)
    {
        protectedUnit = owned.UnitOfWork as UnitOfWork;
        return owned.Owner is not null && protectedUnit is not null && (protectedUnit.HasEnrolledDecisionReads || protectedUnit.IsEnforcingReadProtection);
    }

    static AggregateRootCommitResult WithCommitRefusal(AggregateRootCommitResult commitResult, CommitObservation observation)
    {
        // The unit reports a refused commit only as append errors, so the retry outcome comes from the refusal the
        // scope saw while the unit committed. Violations and validation errors are permanent and keep it non-retryable.
        AppendedEventWithResult[] refusals;
        lock (observation)
        {
            refusals = [.. observation.CommitRefusals];
        }

        if (refusals.Length == 0 || commitResult.ConstraintViolations.Any() || commitResult.ConcurrencyViolations.Any() || commitResult.ValidationResults.Any())
        {
            return commitResult;
        }

        return new AggregateRootCommitResult
        {
            Events = commitResult.Events,
            SequenceNumbers = commitResult.SequenceNumbers,
            FreshIdentifiers = commitResult.FreshIdentifiers,
            Errors = commitResult.Errors,
            IsRetryable = true,
            RetryAfter = refusals.Max(_ => _.Result.RetryAfter)
        };
    }

    static AggregateRootCommitResult WithReadChanges(AggregateRootCommitResult commitResult, IUnitOfWork unitOfWork, ReadChangeScope scope)
    {
        var conflicts = unitOfWork is UnitOfWork protectedUnit ? protectedUnit.GetDecisionConflicts().ToArray() : [];
        var conflictLabels = conflicts.Select(_ => (string)_.Key).ToHashSet();
        return new AggregateRootCommitResult
        {
            Events = commitResult.Events,
            SequenceNumbers = commitResult.SequenceNumbers,
            FreshIdentifiers = commitResult.FreshIdentifiers,
            ConstraintViolations = commitResult.ConstraintViolations,
            ConcurrencyViolations = commitResult.ConcurrencyViolations.Where(_ => !conflictLabels.Contains((string)_.EventSourceId)).ToArray(),
            Errors = commitResult.Errors,
            IsRetryable = commitResult.IsRetryable,
            RetryAfter = commitResult.RetryAfter,
            ValidationResults = commitResult.ValidationResults.Concat(conflicts.Select(_ => ReadChanges.For(_, scope.CommandType, scope.Enforcing))).ToArray()
        };
    }

    static async Task CommitOwned(OwnedTransaction owned, ImmediateAppendRefusal? refusal)
    {
        using var measurementCommit = ReadProtectionMeasurement.Committing();
        var unit = owned.UnitOfWork;
        var hasEvents = unit.GetEvents().Any();
        var occurrenceExecution = OccurrenceExecution.Current;
        occurrenceExecution?.Enroll(unit);
        owned.Observation.Disposition = CommandCommitDisposition.Unknown;

        // Keep observing through the commit so a temporary refusal of the unit's own append keeps its retry outcome.
        BeginCommitting(owned.Observation);
        try
        {
            if (refusal is not null)
            {
                await refusal.Commit();
            }
            else if (owned.Owner is not null)
            {
                await ((UnitOfWork)unit).CommitAsOwner(owned.Owner);
            }
            else
            {
                if (unit is UnitOfWork { IsEnforcingReadProtection: true } or UnitOfWork { HasEnrolledDecisionReads: true })
                {
                    throw new ProtectedDecisionRequiresOwnerCapableUnitOfWork();
                }
                await unit.Commit();
            }
        }
        finally
        {
            EndCommitting(owned.Observation);
        }
        occurrenceExecution?.Committed(unit);
        owned.Observation.CompletionObserved = true;
        owned.Observation.Disposition = unit.GetAppendErrors().Any()
            ? ClassifyRefusedCommit(unit, owned.Observation)
            : unit.GetConstraintViolations().Any() || unit.GetConcurrencyViolations().Any()
                ? CommandCommitDisposition.NotCommitted
                : hasEvents ? CommandCommitDisposition.Committed : CommandCommitDisposition.NotCommitted;
    }

    static void BeginCommitting(CommitObservation observation)
    {
        // Completion has already left the command's frame by the time the unit commits, so the commit's own flow is
        // marked instead: the refusal of that append is this command's own and must be attributed to it.
        lock (observation)
        {
            observation.Committing = true;
        }

        _committingFlow.Value = observation;
    }

    static void EndCommitting(CommitObservation observation)
    {
        lock (observation)
        {
            observation.Committing = false;
        }

        _committingFlow.Value = null;
    }

    static CommandCommitDisposition ClassifyRefusedCommit(IUnitOfWork unit, CommitObservation observation)
    {
        // A temporary refusal wrote nothing, so compensation of the command's operations can safely run. Any other
        // append error leaves the outcome unknown.
        lock (observation)
        {
            return observation.CommitRefusals.Count > 0 && !unit.GetConstraintViolations().Any() && !unit.GetConcurrencyViolations().Any()
                ? CommandCommitDisposition.NotCommitted
                : CommandCommitDisposition.Unknown;
        }
    }

    static void RegisterEnrollmentContributor(CommandContext context, TransactionFrame frame, IUnitOfWork unit)
    {
        if (frame.IsControllerAction || !HasGuardedGeneratedParameters(context))
        {
            return;
        }

        try
        {
            frame.EnrollmentContributor = unit.AddEnrollmentContributor(new FreshIdentifierEnrollmentContributor(frame.FreshIdentifiers, unit));
        }
        catch (UnitOfWorkEnrollmentContributorsNotSupported exception)
        {
            throw new FreshIdentifierGuardRequiresEnrollmentContributors(exception);
        }
    }

    static bool HasGuardedGeneratedParameters(CommandContext context)
    {
        if (_guardedGeneratedParameters.TryGetValue(context.Type, out var guarded))
        {
            return guarded;
        }

        var providers = context.ServiceProvider?.GetService<ICommandHandlerProviders>();
        if (providers?.TryGetHandlerFor(context.Command, out var handler) != true)
        {
            return false;
        }

        return _guardedGeneratedParameters.GetOrAdd(
            context.Type,
            static (_, handler) => handler.Parameters.Any(parameter => parameter.GetCustomAttribute<GeneratedValueAttribute>()?.Freshness == GeneratedValueFreshness.Guarded),
            handler);
    }

    static async Task CompleteStreams(TransactionFrame frame, CommandResult result)
    {
        foreach (var completion in frame.Completions.Distinct())
        {
            if (frame.Protection is { } protection)
            {
                await protection.RunAfterCommit(_ => completion.Complete(result));
            }
            else
            {
                await completion.Complete(result);
            }
            if (!result.IsSuccess)
            {
                break;
            }
        }
    }

    /// <summary>
    /// The append observable raises on the appender's own flow. An append without correlation made from inside this command (its handler, or a task it
    /// started) has the command's frame on its chain; one made by anything else in the process - another request, a background writer - does not, and a
    /// concurrency violation of a stream this command never touched must not fail it.
    /// </summary>
    /// <param name="frame">The command's transaction frame.</param>
    /// <returns>Whether the current flow contains the command's transaction frame.</returns>
    static bool IsWithin(TransactionFrame frame)
    {
        for (var current = _frames.Value; current is not null; current = current.Previous)
        {
            if (ReferenceEquals(current, frame))
            {
                return true;
            }
        }

        return false;
    }

    static TransactionFrame? ActiveFrame()
    {
        var frame = _frames.Value;
        while (frame?.Completed == true)
        {
            frame = frame.Previous;
        }

        return frame;
    }

    static TransactionFrame CreateFrame(CommandContext context, bool readProtected)
    {
        var active = ActiveFrame();
        var controller = ControllerFrameOf(active);
        var previous = controller is null ? active : null;
        return new TransactionFrame(context.Values, previous, FreshIdentifierScopes.For(context), context.Type, readProtected)
        {
            IsControllerAction = context.IsControllerAction,
            Controller = controller,
            OwnFlowOnly = InheritsOwnFlowOnly(context, controller, previous)
        };
    }

    static void PropagateToController(TransactionFrame frame)
    {
        // An inner pipeline command commits independently of the controller's unit. If it committed, or its outcome is
        // unknown, the controller can no longer be retried without repeating that commit.
        if (frame.Controller?.Owned is not { } controller || frame.Owned is not { } inner)
        {
            return;
        }

        var disposition = DispositionOf(inner.Observation);
        if (disposition == CommandCommitDisposition.NotCommitted)
        {
            return;
        }

        lock (controller.Observation)
        {
            controller.Observation.ExternalCommitted |= disposition is CommandCommitDisposition.Committed or CommandCommitDisposition.Mixed;
            controller.Observation.ExternalOutcomeUnknown |= disposition is CommandCommitDisposition.Unknown or CommandCommitDisposition.Mixed;
        }
    }

    static void ResumeController(TransactionFrame frame)
    {
        if (frame.Controller is null)
        {
            return;
        }

        CommandTransaction.Current = frame.SuspendedUnit;
        if (frame.SuspendedUnit is { IsCompleted: false } suspended)
        {
            // Begin replaces Chronicle's correlation lookup; inner completion removes it again.
            // Restore both that lookup and the ambient unit before the controller resumes appending.
            frame.UnitOfWorkManager?.SetCurrent(suspended);
        }
    }

    static bool InheritsOwnFlowOnly(CommandContext context, TransactionFrame? controller, TransactionFrame? previous) =>
        context.IsControllerAction || controller is not null || previous?.OwnFlowOnly == true;

    static void EnrollAsChild(TransactionFrame previous, TransactionFrame frame, Type commandType)
    {
        lock (previous)
        {
            // Every live sibling is checked: a sibling that ended earlier must not hide one that is still running.
            foreach (var sibling in previous.Children)
            {
                // The owner boundary belongs to every command declaring On, not only to an enforcing outer unit.
                if (RefusesConcurrentChild(previous, sibling, frame))
                {
                    throw new ConcurrentNestedCommandsUnderReadProtection(previous.CommandType, sibling.CommandType, commandType);
                }
            }
            if (previous.Children.Count > 0 && CommandDecisionPolicy.ReadProtection == ReadProtectionMode.Measure)
            {
                ReadProtectionTelemetry.Record(commandType, "nested_concurrent");
            }
            previous.Children.Add(frame);
        }
    }

    static bool RefusesConcurrentChild(TransactionFrame previous, TransactionFrame sibling, TransactionFrame frame) =>
        previous.Protection is not null || sibling.ReadProtected || frame.ReadProtected;

    static bool TryInheritUnit(TransactionFrame frame, [NotNullWhen(true)] out IUnitOfWork? inheritedUnit)
    {
        inheritedUnit = frame.Previous?.Protection?.UnitOfWork;
        if (inheritedUnit is not null)
        {
            return true;
        }

        // A pipeline command run from a controller action never joins the controller's unit.
        return frame.Controller is null && CommandTransaction.TryGetActive(out inheritedUnit);
    }

    /// <summary>
    /// Checks whether an append was refused temporarily. A temporary refusal wrote nothing, so unlike any other append error
    /// it leaves no uncertainty about the outcome.
    /// </summary>
    /// <param name="result">The append result.</param>
    /// <returns><see langword="true"/> if the append was refused temporarily; otherwise <see langword="false"/>.</returns>
    static bool IsTemporarilyRefused(IAppendResult result) =>
        result.IsRetryable && !result.HasConstraintViolations && !result.HasConcurrencyViolations;

    static bool IsAttributable(TransactionFrame frame, CorrelationId appendCorrelation, CorrelationId commandCorrelation, bool ownFlow)
    {
        if (frame.OwnFlowOnly && !ownFlow)
        {
            return false;
        }

        return appendCorrelation == commandCorrelation || (appendCorrelation == CorrelationId.NotSet && ownFlow);
    }

    /// <summary>
    /// Gets the active frame when it belongs to a controller action. A pipeline command run from a controller action owns its own transaction, so the controller frame is suspended rather than inherited.
    /// </summary>
    /// <param name="active">The active frame, if any.</param>
    /// <returns>The controller frame, or <see langword="null"/>.</returns>
    static TransactionFrame? ControllerFrameOf(TransactionFrame? active) => active?.IsControllerAction == true ? active : null;

    readonly record struct ReadChangeScope(Type CommandType, bool Enforcing);

    sealed class FailedAppendObserver(TransactionFrame frame, CorrelationId commandCorrelation, List<AppendedEventWithResult> failedAppends, CommitObservation observation)
    {
        public void Observe(IEnumerable<AppendedEventWithResult> appended)
        {
            lock (failedAppends)
            {
                // Only failures belonging to this command — a failure attributed to a different correlation is a
                // concurrent command's and must not fail this one. An unattributed failure (no correlation on the
                // result) is treated as this command's when it was made from inside this command's own flow; the
                // log is shared by the whole process, so one made by another writer is not (Cratis/Arc#3493).
                var ownFlow = IsOwnFlow();
                var attributable = appended.Where(_ => IsAttributable(frame, _.Result.CorrelationId, commandCorrelation, ownFlow)).ToArray();
                lock (observation)
                {
                    if (observation.Committing)
                    {
                        // The unit's own commit append: it is not an immediate append, so it must not change what the
                        // immediate-append observations report. Only its temporary refusals are kept, to give the commit
                        // failure its retry outcome.
                        observation.CommitRefusals.AddRange(attributable.Where(_ => !_.Result.IsSuccess && IsTemporarilyRefused(_.Result)));
                        return;
                    }

                    failedAppends.AddRange(attributable.Where(_ => !_.Result.IsSuccess));
                    observation.ImmediateCommitted |= attributable.Any(_ => _.Result.IsSuccess);
                    observation.ImmediateOutcomeUnknown |= attributable.Any(_ => !_.Result.IsSuccess && _.Result.Errors.Any() && !IsTemporarilyRefused(_.Result));
                }
            }
        }

        public void ObserveOtherSequence(IEnumerable<AppendedEventWithResult> appended)
        {
            var ownFlow = IsOwnFlow();
            var attributable = appended.Where(_ => IsAttributable(frame, _.Result.CorrelationId, commandCorrelation, ownFlow)).ToArray();
            lock (observation)
            {
                var unknown = attributable.Any(_ => !_.Result.IsSuccess && _.Result.Errors.Any() && !IsTemporarilyRefused(_.Result));
                observation.ExternalCommitted |= attributable.Any(_ => _.Result.IsSuccess);
                observation.ExternalOutcomeUnknown |= unknown;
            }
        }

        bool IsOwnFlow() => IsWithin(frame) || ReferenceEquals(_committingFlow.Value, observation);
    }

    sealed class CommitObservation(IUnitOfWork unitOfWork)
    {
        public IUnitOfWork UnitOfWork { get; } = unitOfWork;
        public CommandCommitDisposition Disposition { get; set; } = CommandCommitDisposition.NotCommitted;
        public bool CompletionObserved { get; set; }
        public bool ImmediateCommitted { get; set; }
        public bool ImmediateOutcomeUnknown { get; set; }
        public bool ExternalCommitted { get; set; }
        public bool ExternalOutcomeUnknown { get; set; }

        public bool Committing { get; set; }
        public List<AppendedEventWithResult> CommitRefusals { get; } = [];
    }

    sealed class TransactionFrame(CommandContextValues values, TransactionFrame? previous, FreshIdentifierScopes freshIdentifiers, Type commandType, bool readProtected)
    {
        public Type CommandType { get; } = commandType;
        public bool IsControllerAction { get; init; }
        public bool OwnFlowOnly { get; init; }
        public TransactionFrame? Controller { get; init; }
        public IUnitOfWork? SuspendedUnit { get; set; }
        public IUnitOfWorkManager? UnitOfWorkManager { get; set; }
        public bool ReadProtected { get; } = readProtected;
        public ReadProtectionFrame? Protection { get; set; }
        public ImmediateAppendRefusal? ImmediateAppendRefusal { get; set; }
        public IDisposable? ReadAllowance { get; set; }
        public List<TransactionFrame> Children { get; } = [];
        public bool Exited { get; set; }
        public bool HasBegun { get; set; }
        public FreshIdentifierScopes FreshIdentifiers { get; } = freshIdentifiers;
        public CommandContextValues Values { get; } = values;
        public TransactionFrame? Previous { get; } = previous;
        public OwnedTransaction? Owned { get; set; }
        public IUnitOfWork? UnitOfWork { get; set; }
        public IDisposable? EnrollmentContributor { get; set; }
        public List<PendingStreamCompletion> Completions { get; } = [];
        public bool Completed { get; set; }
    }

    sealed record OwnedTransaction(IUnitOfWork UnitOfWork, DecisionReadCommitOwner? Owner, IDisposable? Subscription, List<AppendedEventWithResult> FailedAppends, CommitObservation Observation);
}
