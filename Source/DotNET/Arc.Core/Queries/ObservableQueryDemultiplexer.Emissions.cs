// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Identity.Callers;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries;

public partial class ObservableQueryDemultiplexer
{
    enum GuardOutcome
    {
        Deliver = 0,
        Skip = 1,
        Stop = 2
    }

    static bool IsTerminalGuardVerdict(ObservableQueryEmissionVerdict verdict) =>
        verdict is ObservableQueryEmissionVerdict.DenyAndTerminate or ObservableQueryEmissionVerdict.Unavailable;

    static async Task<ObservableQueryFrameOutcome> CheckFrame(
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>> check,
        CancellationToken token)
    {
        try
        {
            var verdict = await check(token);
            return verdict == ObservableQueryEmissionVerdict.Allow ? ObservableQueryFrameOutcome.Passed : new(verdict);
        }
        catch (Exception error) when (!IsFatal(error))
        {
            return new ObservableQueryFrameOutcome(null, ExceptionDispatchInfo.Capture(error));
        }
    }

    static void AddOwnedResources(StreamingQuerySubscription lifetime, SemaphoreSlim emissionGate, IServiceScope interceptionScope)
    {
        var ownedGate = (SemaphoreSlim?)emissionGate;
        var ownedScope = (IServiceScope?)interceptionScope;
        try
        {
            lifetime.AddResource(ownedGate);
            ownedGate = null;
            lifetime.AddResource(ownedScope);
            ownedScope = null;
        }
        finally
        {
            ownedGate?.Dispose();
            ownedScope?.Dispose();
        }
    }

    static bool IsOrdered(QueryContext? queryContext) =>
        queryContext is not null &&
        queryContext != QueryContext.NotSet &&
        (queryContext.Sorting != Sorting.None || queryContext.Paging.IsPaged);

    static bool ShouldComputeChangeSet(SubjectEmissionState state, bool isFirstEmission) =>
        !state.IsFullMode && (!state.IsDeltaMode || !isFirstEmission);

    static bool HasAnyItems(SubjectEmissionState state, object[] currentItems) =>
        currentItems.Length > 0 || state.PreviousItems?.Any() is true;

    static PropertyInfo? FindItemIdentityProperty(SubjectEmissionState state, object[] currentItems)
    {
        var itemType = (currentItems.FirstOrDefault() ?? state.PreviousItems?.FirstOrDefault())?.GetType();
        itemType ??= state.EnumerableItemType;

        // Use the same case-insensitive Id convention as ChangeSetComputor, including concept-valued Ids.
        // An empty collection with no discoverable item type is a snapshot until an item establishes one.
        return itemType is null ? null : ChangeSetComputor.FindIdentityProperty(itemType);
    }

    static QueryResult CreateDeliverableResult(CorrelationId correlationId, object data, PagingInfo paging) => new()
    {
        CorrelationId = correlationId,
        Data = data,
        IsAuthorized = true,
        ValidationResults = [],
        ExceptionMessages = [],
        ExceptionStackTrace = string.Empty,
        Paging = paging
    };

    static PagingInfo SubjectPaging(SubjectEmissionState state)
    {
        if (!state.ReportsPaging)
        {
            return PagingInfo.NotPaged;
        }

        if (state.SubscriptionQueryContext is { } queryContext && queryContext != QueryContext.NotSet)
        {
            return new PagingInfo(queryContext.Paging.Page, queryContext.Paging.Size, queryContext.TotalItems);
        }

        return state.Paging;
    }

    static QueryResult CreateSubjectResult(SubjectEmissionState state, object? interceptedData, EmissionChanges changes)
    {
        // Delta mode omits Data on subsequent identity-based emissions; without identity,
        // every emission carries the full snapshot and no change set.
        var omitData = state.IsDeltaMode && !changes.IsFirstEmission && changes.HasStableIdentity && !changes.SendSnapshot;
        var result = CreateDeliverableResult(state.CorrelationId, omitData ? null! : interceptedData!, SubjectPaging(state));

        // Only identity-based legacy emissions and subsequent delta emissions carry a change set.
        result.ChangeSet = changes.ChangeSet;

        return result;
    }

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> SendEmissionFrame(
        ObservableQuerySubscriptionContext subscription,
        QueryResult result,
        GuardRequest? request,
        CancellationToken token)
    {
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check =
            request is { } guardRequest ? t => GuardEmission(guardRequest, t) : null;
        if (subscription.OnCheckedNext is { } onCheckedNext)
        {
            return await onCheckedNext(result, check, token);
        }

        var outcome = check is null ? ObservableQueryFrameOutcome.Passed : await CheckFrame(check, token);
        if (!outcome.CanWrite)
        {
            return (false, outcome);
        }

        await subscription.OnNext(result, token);
        return (true, outcome);
    }

    async Task<ObservableQueryEmissionVerdict> GuardEmission(GuardRequest request, CancellationToken token)
    {
        var identity = request.Identity;
        var verdict = await emissionGuards.Guard(new ObservableQueryEmissionContext(
            identity.QueryName,
            identity.CreateArguments(),
            identity.Principal,
            request.CorrelationId,
            request.ServiceProvider,
            request.IsFirstEmission,
            token)
        {
            SubscriptionScopeSnapshot = identity.SubscriptionScopeSnapshot,
            IsSnapshot = request.IsSnapshot
        });

        token.ThrowIfCancellationRequested();
        return verdict;
    }

    async Task<GuardOutcome> ApplyGuardVerdict(
        ObservableQueryEmissionVerdict verdict,
        string queryId,
        Func<string, ObservableQueryEmissionVerdict, CancellationToken, Task> onGuardTermination,
        CancellationToken token)
    {
        if (IsTerminalGuardVerdict(verdict))
        {
            if (verdict == ObservableQueryEmissionVerdict.DenyAndTerminate)
            {
                logger.EmissionDenied(queryId);
            }

            await onGuardTermination(queryId, verdict, token);
            return GuardOutcome.Stop;
        }

        if (verdict == ObservableQueryEmissionVerdict.Suppress)
        {
            logger.EmissionSuppressed(queryId);
            return GuardOutcome.Skip;
        }

        return GuardOutcome.Deliver;
    }

    /// <summary>
    /// Reports a live failure to the subscriber without letting a failing callback escape.
    /// </summary>
    /// <param name="subscription">The subscribing connection, identity and callbacks.</param>
    /// <param name="error">The failure to report.</param>
    /// <param name="token">The <see cref="CancellationToken"/> ending the subscription.</param>
    /// <returns>True when the subscription had already ended while reporting; otherwise false.</returns>
    Task<bool> ReportErrorQuietly(ObservableQuerySubscriptionContext subscription, Exception error, CancellationToken token) =>
        ReportFailureQuietly(
            async () =>
            {
                var result = await MapSubscriptionError(subscription, error);
                if (result?.ErrorCode is not null)
                {
                    await subscription.OnNext(result, token);
                }
                else
                {
                    await subscription.OnError(subscription.QueryId, ExceptionDetailRedactor.MessageFor(error, arcOptions.Value.ExposeExceptionDetails), token);
                }
            },
            subscription.QueryId,
            token);

    async Task<QueryResult?> MapSubscriptionError(ObservableQuerySubscriptionContext subscription, Exception error)
    {
        try
        {
            await using var scope = serviceProvider.CreateAsyncScope();
            using var identity = ObservableEmissionIdentity.Begin(
                subscription.Context,
                scope.ServiceProvider,
                subscription.Identity.Principal ?? VerifiedCallerPrincipal.PrincipalFor(subscription.Context),
                subscription.Identity.AuthorizedTenant,
                accessor: httpRequestContextAccessor);
            var result = QueryResult.Error(subscription.CorrelationId, error);
            ExceptionResponseMapping.Apply(result, scope.ServiceProvider, logger);
            return result;
        }
        catch (Exception mappingError) when (!IsFatal(mappingError))
        {
            logger.SubscriptionError(subscription.QueryId, mappingError);
            return null;
        }
    }

    async Task<bool> ReportFailureQuietly(Func<Task> report, string queryId, CancellationToken token)
    {
        try
        {
            await report();
        }
        catch (Exception callbackError) when (IsDisconnect(callbackError, token))
        {
            // The subscription ended while reporting the live failure.
            return true;
        }
        catch (Exception callbackError) when (!IsFatal(callbackError))
        {
            logger.SubscriptionError(queryId, callbackError);
        }

        return false;
    }

    /// <summary>
    /// Computes the change set for an emission without moving the delta baseline.
    /// </summary>
    /// <remarks>
    /// Enumerable results (excluding single-item and string results) get a ChangeSet. Delta mode skips the
    /// computation on the first emission (the full snapshot is sent instead); full mode skips it entirely.
    /// </remarks>
    /// <param name="state">The <see cref="SubjectEmissionState"/> of the subscription.</param>
    /// <param name="data">The raw emission.</param>
    /// <param name="interceptedData">The emission after interception.</param>
    /// <returns>The <see cref="EmissionChanges"/> to deliver.</returns>
    EmissionChanges ComputeEmissionChanges(SubjectEmissionState state, object? data, object? interceptedData)
    {
        var isFirstEmission = state.PreviousItems is null;
        if (interceptedData is not IEnumerable enumerable || interceptedData is string)
        {
            return new EmissionChanges(null, false, false, isFirstEmission);
        }

        var currentItems = enumerable.Cast<object>().ToArray();
        var identityProperty = FindItemIdentityProperty(state, currentItems);
        if (identityProperty is null)
        {
            WarnAboutMissingIdentity(state, currentItems);
        }

        var changes = new EmissionChanges(null, identityProperty is not null, false, isFirstEmission);
        if (identityProperty is not null && ShouldComputeChangeSet(state, isFirstEmission))
        {
            changes = ComputeChangeSet(state, data, currentItems, identityProperty);
        }

        return changes with { CurrentItems = currentItems };
    }

    void WarnAboutMissingIdentity(SubjectEmissionState state, object[] currentItems)
    {
        if (state.HasWarnedAboutMissingIdentity || !HasAnyItems(state, currentItems))
        {
            return;
        }

        logger.CollectionWithoutIdentity(state.QueryId, state.Identity.QueryName.ToString());
        state.HasWarnedAboutMissingIdentity = true;
    }

    EmissionChanges ComputeChangeSet(SubjectEmissionState state, object? data, object[] currentItems, PropertyInfo identityProperty)
    {
        var previousItems = state.PreviousItems;
        var isFirstEmission = previousItems is null;

        // A provider that watches its data source already knows which items changed, and says so on
        // the emission. Taking it at its word makes the delta cost proportional to what changed rather
        // than to the size of the collection - comparing every item against the previous snapshot to
        // rediscover a single changed row is the expensive part of serving an observable query.
        //
        // The changes are read from the raw emission rather than the intercepted result, because
        // interception may hand back different instances; the identities it names still resolve
        // against the intercepted items.
        // Provider changes describe consecutive emissions, so they cannot bridge an unsent frame.
        var changeSet = data is IHaveKnownChanges { Changes: { } knownChanges } && !isFirstEmission && state.PreviousEmissionWasSent
            ? _changeSetComputor.ComputeFromKnownChanges(knownChanges, currentItems, previousItems)
            : _changeSetComputor.Compute(previousItems, currentItems);

        // A client appends added items and keeps the rest where they were, so a delta cannot say an
        // item moved. Where order is part of the answer and the delta would leave the client with a
        // different order, send the snapshot instead. Unordered queries keep the cheaper delta.
        var sendSnapshot = state.IsDeltaMode && !isFirstEmission && IsOrdered(state.SubscriptionQueryContext) &&
            !ChangeSetOrder.IsReproducedBy(changeSet, previousItems!, currentItems, identityProperty);

        return new EmissionChanges(sendSnapshot ? null : changeSet, true, sendSnapshot, isFirstEmission);
    }

    readonly record struct GuardRequest(
        string QueryId,
        ObservableQuerySubscriptionIdentity Identity,
        CorrelationId CorrelationId,
        IServiceProvider ServiceProvider,
        bool IsFirstEmission,
        bool IsSnapshot = false);

    readonly record struct EmissionChanges(ChangeSet? ChangeSet, bool HasStableIdentity, bool SendSnapshot, bool IsFirstEmission, object[]? CurrentItems = null);

    sealed class SubjectEmissionState
    {
        public required string QueryId { get; init; }
        public required ObservableQuerySubscriptionIdentity Identity { get; init; }
        public required CorrelationId CorrelationId { get; init; }
        public required PagingInfo Paging { get; init; }
        public required Type? EnumerableItemType { get; init; }
        public required bool ReportsPaging { get; init; }
        public required string? TransferMode { get; init; }
        public required QueryContext? SubscriptionQueryContext { get; init; }
        public bool IsDeltaMode => string.Equals(TransferMode, "delta", StringComparison.OrdinalIgnoreCase);
        public bool IsFullMode => string.Equals(TransferMode, "full", StringComparison.OrdinalIgnoreCase);
        public IEnumerable<object>? PreviousItems { get; set; }
        public bool PreviousEmissionWasSent { get; set; }
        public bool HasDeliveredEmission { get; set; }
        public bool HasWarnedAboutMissingIdentity { get; set; }
        public bool IsTerminated { get; set; }
    }
}
