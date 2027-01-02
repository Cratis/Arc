// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Security.Claims;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Capabilities;
using Cratis.Arc.EndpointGroups;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Http;
using Cratis.Arc.Observability;
using Cratis.Arc.Tenancy;
using Cratis.Reflection;
using Cratis.Strings;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries;

public partial class ObservableQueryDemultiplexer
{
    static async Task NotifyAndComplete(SubscriptionCallbacks callbacks, Func<Task> notify)
    {
        try
        {
            await notify();
        }
        finally
        {
            callbacks.OnCompleted();
        }
    }

    static string TransportOf(string protocol) =>
        string.Equals(protocol, "SSE", StringComparison.OrdinalIgnoreCase)
            ? WellKnownTelemetryNames.ServerSentEventsTransport
            : WellKnownTelemetryNames.WebSocketTransport;

    static void EnsureAuthorizationDoesNotRequireAsynchronousEvaluation(FullyQualifiedQueryName fullyQualifiedName, IServiceProvider queryServiceProvider)
    {
        var authorization = FindQueryAuthorization(fullyQualifiedName, queryServiceProvider);
        if (authorization is null)
        {
            return;
        }

        var (performer, declarations) = authorization.Value;
        var target = QueryAuthorizationTarget.For(performer, declarations);
        var declaration = target is System.Reflection.MethodInfo method ? declarations.For(method) : declarations.For((Type)target);
        if (declaration.RequiresAsynchronousEvaluation)
        {
            throw new InvalidAuthorizationConfiguration($"Query '{fullyQualifiedName}' requires an Arc pipeline that prepares authorization before subscription.");
        }
    }

    static bool IsServedOnRequestPort(FullyQualifiedQueryName queryName, IHttpRequestContext requestContext)
    {
        var catalog = requestContext.RequestServices.GetService<IQueryPerformerProviders>();
        if (catalog is null || !catalog.TryGetPerformersFor(queryName, out var performer))
        {
            // An unknown query is left to the pipeline, which reports it the same way on every port.
            return true;
        }

        return requestContext.GetEndpointGroupScope().Serves(performer.GetEndpointGroup());
    }

    static (IQueryPerformer Performer, AuthorizationDeclarations Declarations)? FindQueryAuthorization(FullyQualifiedQueryName fullyQualifiedName, IServiceProvider queryServiceProvider)
    {
        var catalog = queryServiceProvider.GetService<IQueryPerformerProviders>();
        if (catalog is null || !catalog.TryGetPerformersFor(fullyQualifiedName, out var performer))
        {
            return null;
        }

        var declarations = queryServiceProvider.GetService<AuthorizationDeclarations>();
        return declarations is null ? null : (performer, declarations);
    }

    static void SelectAuthorizedPrincipal(QueryResult queryResult, IHttpRequestContext context, IServiceScope? ownedScope)
    {
        if (queryResult.AuthorizedPrincipal is { } selectedPrincipal &&
            context is ObservableQuerySubscriptionHttpRequestContext subscriptionContext)
        {
            subscriptionContext.SelectAuthorizedPrincipal(selectedPrincipal, ownedScope?.ServiceProvider);
        }
    }

    static QueryResult CreateSnapshotResult(QueryResult queryResult) => new()
    {
        CorrelationId = queryResult.CorrelationId,
        Data = queryResult.Data,
        IsAuthorized = true,
        ValidationResults = [],
        ExceptionMessages = [],
        ExceptionStackTrace = string.Empty,
        Paging = queryResult.Paging
    };

    static Task SendValidationRejection(QueryResult result, SubscriptionCallbacks callbacks, CancellationToken token)
    {
        var rejection = new QueryResult
        {
            CorrelationId = result.CorrelationId,
            ValidationResults = result.ValidationResults
        };
        return callbacks.OnNext(rejection, token);
    }

    static bool TransferScopeToSubscription(IDisposable? subscription, IServiceScope? ownedScope)
    {
        if (subscription is StreamingQuerySubscription lifetime && ownedScope is not null)
        {
            lifetime.AddResource(ownedScope);
            return true;
        }

        return false;
    }

    static bool IsStreamingResult(object data) =>
        data.GetType().ImplementsOpenGeneric(typeof(ISubject<>)) ||
        data.GetType().ImplementsOpenGeneric(typeof(IAsyncEnumerable<>));

    static Paging BuildPaging(ObservableQuerySubscriptionRequest request)
    {
        if (request.PageSize.HasValue)
        {
            return new Paging(request.Page ?? 0, request.PageSize.Value, true);
        }

        return Paging.NotPaged;
    }

    static Sorting BuildSorting(ObservableQuerySubscriptionRequest request)
    {
        if (!string.IsNullOrEmpty(request.SortBy) && !string.IsNullOrEmpty(request.SortDirection))
        {
            var direction = request.SortDirection.Equals("desc", StringComparison.OrdinalIgnoreCase)
                ? SortDirection.Descending
                : SortDirection.Ascending;

            return new Sorting(request.SortBy.ToPascalCase(), direction);
        }

        return Sorting.None;
    }

    static QueryArguments BuildQueryArguments(IDictionary<string, string?>? arguments)
    {
        if (arguments is null)
        {
            return QueryArguments.Empty;
        }

        var result = new QueryArguments();
        foreach (var kvp in arguments)
        {
            if (kvp.Value is not null)
            {
                result[kvp.Key] = kvp.Value;
            }
        }

        return result;
    }

    async Task DisposeSubscriptionScope(ObservableQuerySubscriptionServiceScope scope)
    {
        try
        {
            await scope.DisposeAsync();
        }
        catch (Exception error) when (!IsFatal(error))
        {
            logger.SubscriptionCleanupFailed(error);
        }
    }

    /// <summary>
    /// Creates the subscription for a reserved operation and wires it to the transport, registering it for health tracking.
    /// </summary>
    /// <param name="session">The <see cref="SubscriptionSession"/> describing the reserved operation and its transport.</param>
    /// <param name="requestContext">The live admission request; not retained by the session.</param>
    /// <returns>True when the subscription ended because the caller was not authorized; otherwise false.</returns>
    async Task<bool> EstablishSubscription(SubscriptionSession session, IHttpRequestContext requestContext)
    {
        var operation = session.Operation;
        var previousContext = httpRequestContextAccessor.Current;
        session.Telemetry = new ObservableQueryTelemetry(serviceProvider, session.Request.QueryName, TransportOf(session.Protocol));

        try
        {
            httpRequestContextAccessor.Current = session.SubscriptionContext;

            var subscription = await CreateSubscription(
                new SubscriptionTarget(
                    session.SubscriptionContext,
                    requestContext,
                    session.SubscriptionContext.GetPrincipal(),
                    session.QueryId,
                    session.Request,
                    session.Scope,
                    session.RejectedCredentialCheck,
                    session.OutlivesAdmissionRequest),
                new SubscriptionCallbacks(
                    (result, operationToken) => DeliverResult(session, result, operationToken),
                    (result, operationToken) => DeliverResult(session, result, operationToken, isPush: true),
                    (result, check, operationToken) => DeliverCheckedResult(session, result, check, operationToken),
                    (result, check, operationToken) => DeliverCheckedResult(session, result, check, operationToken, isPush: true),
                    (id, errorMsg, operationToken) => DeliverError(session, id, errorMsg, operationToken),
                    (id, operationToken) => DeliverTermination(session, id, ObservableQueryEmissionVerdict.DenyAndTerminate, operationToken),
                    (id, operationToken) => RefuseRejectedCredential(session, id, operationToken),
                    (id, verdict, operationToken) => DeliverTermination(session, id, verdict, operationToken),
                    () => TerminateSubscription(session.Subscriptions, session.QueryId, operation),
                    message => DeliverBacklogError(session, message)),
                operation.Token);

            AttachSubscription(session, subscription);
        }
        catch (Exception ex) when (IsDisconnect(ex, operation.Token))
        {
            // The operation was replaced or the connection ended while creation was in flight.
        }
        finally
        {
            httpRequestContextAccessor.Current = previousContext;
            if (operation.Token.IsCancellationRequested)
            {
                TerminateSubscription(session.Subscriptions, session.QueryId, operation);
            }
            operation.CompleteCreation();
        }

        return session.WasUnauthorized;
    }

    Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> DeliverResult(SubscriptionSession session, QueryResult result, CancellationToken operationToken, bool isPush = false) =>
        DeliverCheckedResult(session, result, null, operationToken, isPush);

    async Task<(bool Sent, ObservableQueryFrameOutcome Outcome)> DeliverCheckedResult(
        SubscriptionSession session,
        QueryResult result,
        Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>? check,
        CancellationToken operationToken,
        bool isPush = false)
    {
        if (!IsCurrent(session.Subscriptions, session.QueryId, session.Operation))
        {
            return (false, ObservableQueryFrameOutcome.Passed);
        }

        // Only a result an emission produced is a push; a snapshot or a validation rejection is the answer to the subscribe.
        using var push = isPush && session.Telemetry is { } telemetry ? telemetry.BeginPush() : default;
        var msg = ObservableQueryHubMessage.CreateQueryResult(session.QueryId, result, session.Operation.Revision);
        var (sent, outcome) = check is null
            ? (await session.Send(msg, operationToken), ObservableQueryFrameOutcome.Passed)
            : await session.SendChecked(msg, check, operationToken);
        if (sent && IsCurrent(session.Subscriptions, session.QueryId, session.Operation))
        {
            push.Delivered();
            healthTracker.RecordDataServed(session.ConnectionId, session.QueryId);
        }

        return (sent, outcome);
    }

    async Task DeliverError(SubscriptionSession session, string id, string errorMsg, CancellationToken operationToken)
    {
        if (!IsCurrent(session.Subscriptions, id, session.Operation))
        {
            return;
        }

        var msg = ObservableQueryHubMessage.CreateError(id, errorMsg, session.Operation.Revision);
        await session.Send(msg, operationToken);
    }

    async Task DeliverBacklogError(SubscriptionSession session, string message)
    {
        if (!IsCurrent(session.Subscriptions, session.QueryId, session.Operation))
        {
            return;
        }

        // Once queued, this terminal notice must outlive removal of the operation that fell behind.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(session.ConnectionCancellation.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var error = ObservableQueryHubMessage.CreateError(session.QueryId, message, session.Operation.Revision);
        try
        {
            if (await session.Send(error, deadline.Token).WaitAsync(deadline.Token))
            {
                return;
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            // The notice timed out waiting for the lock or writing to the connection.
        }

        // An in-flight write observes the connection token, so a stalled client must be disconnected here.
        await CancelQuietly(session.ConnectionCancellation);
    }

    async Task RefuseRejectedCredential(SubscriptionSession session, string id, CancellationToken operationToken)
    {
        await DeliverTermination(session, id, ObservableQueryEmissionVerdict.DenyAndTerminate, operationToken);
        if (session.WasUnauthorized && session.CloseOnRejectedCredential is { } close)
        {
            await close();
        }
    }

    async Task DeliverTermination(SubscriptionSession session, string id, ObservableQueryEmissionVerdict verdict, CancellationToken operationToken)
    {
        if (!IsCurrent(session.Subscriptions, id, session.Operation))
        {
            return;
        }

        try
        {
            operationToken.ThrowIfCancellationRequested();
            var retryableRevision = session.SupportsUnavailable ? session.Operation.Revision : null;
            if (verdict == ObservableQueryEmissionVerdict.Unavailable && retryableRevision is { } revision)
            {
                await session.Send(ObservableQueryHubMessage.CreateUnavailable(id, revision), operationToken);
            }
            else
            {
                session.WasUnauthorized = true;
                await session.Send(ObservableQueryHubMessage.CreateUnauthorized(id, session.Operation.Revision), operationToken);
            }
        }
        finally
        {
            TerminateSubscription(session.Subscriptions, id, session.Operation);
        }
    }

    bool TryAttachCurrent(SubscriptionSession session, IDisposable subscription) =>
        session.Operation.TryAttach(subscription) &&
        IsCurrent(session.Subscriptions, session.QueryId, session.Operation);

    void AttachSubscription(SubscriptionSession session, IDisposable? subscription)
    {
        if (subscription is not null && TryAttachCurrent(session, subscription))
        {
            var metadata = CreateSubscriptionMetadata(session.QueryId, session.Request, session.SubscriptionContext, session.Protocol);
            session.Operation.TryRegister(
                () =>
                {
                    healthTracker.RegisterSubscription(session.ConnectionId, session.Protocol, metadata);
                    session.Telemetry?.Start();
                },
                () =>
                {
                    healthTracker.UnregisterSubscription(session.ConnectionId, session.QueryId);
                    session.Telemetry?.Dispose();
                });
        }
        else if (subscription is null)
        {
            TerminateSubscription(session.Subscriptions, session.QueryId, session.Operation);
        }
    }

    async Task<IDisposable?> CreateSubscription(SubscriptionTarget target, SubscriptionCallbacks callbacks, CancellationToken token)
    {
        var queryId = target.QueryId;
        try
        {
            return await CreateSubscriptionCore(target, callbacks, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is InvalidAuthorizationConfiguration || UnauthorizedCause.IsCauseOf(exception))
        {
            logger.ErrorProcessingMessage(exception);
            await NotifyAndComplete(callbacks, () => callbacks.OnUnauthorized(queryId, token));
            return null;
        }
        catch (Exception exception)
        {
            logger.ErrorProcessingMessage(exception);
            await NotifyAndComplete(callbacks, () => callbacks.OnError(queryId, arcOptions.Value.ExposeExceptionDetails ? "An error occurred while preparing the subscription." : ExceptionDetailRedactor.RedactedMessage, token));
            return null;
        }
    }

    async Task<IDisposable?> CreateSubscriptionCore(SubscriptionTarget target, SubscriptionCallbacks callbacks, CancellationToken token)
    {
        var (context, requestContext, principal, queryId, request, _, credentialCheck, outlivesAdmissionRequest) = target;

        // The query's dependencies live as long as the subscription and are used again every time the query reads. When the
        // admission request is answered before that (a subscribe POST on a shared stream), its services are disposed with it,
        // so the query is performed through the subscription's own scope, which the stream owns until it has drained.
        var queryServiceProvider = requestContext.RequestServices;
        var performServices = outlivesAdmissionRequest ? context.RequestServices : queryServiceProvider;
        var query = new SubscriptionQuery(
            new FullyQualifiedQueryName(request.QueryName),
            BuildQueryArguments(request.Arguments),
            BuildPaging(request),
            BuildSorting(request));

        if (!IsServedOnRequestPort(query.Name, requestContext))
        {
            logger.QueryNotInEndpointGroupScope(query.Name.Value, queryId);
            await NotifyAndComplete(callbacks, () => callbacks.OnError(queryId, "An error occurred while preparing the subscription.", token));
            return null;
        }

        if (await (credentialCheck ?? HasRejectedOperationCredential(query.Name, requestContext, token)))
        {
            await callbacks.OnRejectedCredential(queryId, token);
            return null;
        }

        if (!await AdmitHostFallback(query.Name, target, callbacks, token))
        {
            return null;
        }

        // Run through the full query pipeline (including authorization filters). The call stays inline: a custom
        // pipeline may set the query context (AsyncLocal) synchronously, and an async helper would restore it on return.
        QueryResult queryResult;
        if (queryPipeline is QueryPipeline builtInPipeline)
        {
            queryResult = await builtInPipeline.PerformHosted(query.Name, query.Arguments, query.Paging, query.Sorting, performServices, token);
        }
        else
        {
            EnsureAuthorizationDoesNotRequireAsynchronousEvaluation(query.Name, queryServiceProvider);

            using var forwardedReceipt = OperationContextScope.ForwardTransportReceipt();
            queryResult = await queryPipeline.Perform(query.Name, query.Arguments, query.Paging, query.Sorting, performServices, token);
        }

        var ownedScope = queryResult.OwnedScope;
        try
        {
            MapSubscriptionResult(queryResult, queryServiceProvider);
            if (!await AdmitQueryResult(queryResult, target, callbacks, token))
            {
                return null;
            }

            SelectAuthorizedPrincipal(queryResult, context, ownedScope);

            var streamingData = queryResult.Data;
            if (streamingData is null || !IsStreamingResult(streamingData))
            {
                await DeliverSnapshot(target, (query, queryResult, queryServiceProvider), callbacks, token);
                return null;
            }

            var identity = CreateSubscriptionIdentity(query, principal, queryResult, queryServiceProvider);
            IDisposable? subscription = null;
            try
            {
                var subscriptionContext = new ObservableQuerySubscriptionContext(context, queryId, queryResult.Paging, request.TransferMode, queryResult.CorrelationId, identity, callbacks.OnPush, callbacks.OnError, callbacks.OnGuardTermination, callbacks.OnCompleted, queryResult.AuthorizedQueryContext, token);
                subscription = SubscribeToStreamingData(subscriptionContext with { OnBacklogOverflow = callbacks.OnBacklogOverflow, OnCheckedNext = callbacks.OnCheckedPush }, streamingData);
                if (TransferScopeToSubscription(subscription, ownedScope))
                {
                    ownedScope = null;
                }

                // After the owned scope, so the stream disposes the owned scope first and the subscription scope last.
                if (subscription is StreamingQuerySubscription lifetime)
                {
                    target.Scope?.TryTransferTo(lifetime);
                }

                var attached = subscription;
                subscription = null;
                return attached;
            }
            finally
            {
                subscription?.Dispose();
            }
        }
        finally
        {
            ownedScope?.Dispose();
        }
    }

    void MapSubscriptionResult(QueryResult result, IServiceProvider fallbackServices) =>
        ExceptionResponseMapping.Apply(result, result.OwnedScope?.ServiceProvider ?? fallbackServices, logger);

    async Task<bool> AdmitQueryResult(
        QueryResult queryResult,
        SubscriptionTarget target,
        SubscriptionCallbacks callbacks,
        CancellationToken token)
    {
        if (!queryResult.IsAuthorized)
        {
            logger.QueryUnauthorized(target.Request.QueryName, target.QueryId);
            await callbacks.OnUnauthorized(target.QueryId, token);
            return false;
        }

        if (!queryResult.IsValid)
        {
            await SendValidationRejection(queryResult, callbacks, token);
            return false;
        }

        if (!queryResult.IsSuccess)
        {
            if (queryResult.ErrorCode is not null)
            {
                await callbacks.OnNext(queryResult, token);
                return false;
            }
            ExceptionDetailRedactor.Redact(queryResult, arcOptions.Value.ExposeExceptionDetails, logger);
            var errorMsg = string.Join("; ", queryResult.ExceptionMessages);
            await callbacks.OnError(target.QueryId, errorMsg, token);
            return false;
        }

        return true;
    }

    async Task DeliverSnapshot(
        SubscriptionTarget target,
        (SubscriptionQuery Query, QueryResult Result, IServiceProvider QueryServices) snapshot,
        SubscriptionCallbacks callbacks,
        CancellationToken token)
    {
        var (query, queryResult, queryServiceProvider) = snapshot;
        if (emissionGuards.HasGuards)
        {
            var snapshotIdentity = CreateSubscriptionIdentity(query, target.Principal, queryResult, queryServiceProvider);
            var guardServices = queryResult.OwnedScope?.ServiceProvider ?? queryServiceProvider;
            using var emissionIdentity = ObservableEmissionIdentity.Begin(
                target.Context, guardServices, snapshotIdentity.Principal ?? target.Context.User, snapshotIdentity.AuthorizedTenant, accessor: httpRequestContextAccessor);
            var guardRequest = new GuardRequest(target.QueryId, snapshotIdentity, queryResult.CorrelationId, guardServices, IsFirstEmission: true, IsSnapshot: true);
            var (_, outcome) = await callbacks.OnCheckedNext(CreateSnapshotResult(queryResult), t => GuardEmission(guardRequest, t), token);
            outcome.CheckError?.Throw();
            if (outcome.IsRefused)
            {
                await ApplyGuardVerdict(outcome.Refusal!.Value, target.QueryId, callbacks.OnGuardTermination, token);
            }

            // A snapshot has no continuing subscription, including when a guard suppresses its only frame.
            return;
        }

        await callbacks.OnNext(CreateSnapshotResult(queryResult), token);
    }

    async Task<bool> AdmitHostFallback(
        FullyQualifiedQueryName queryName,
        SubscriptionTarget target,
        SubscriptionCallbacks callbacks,
        CancellationToken token)
    {
        var requestContext = target.RequestContext;
        var principal = target.Principal;
        var queryId = target.QueryId;

        // Query policy resolution belongs to subscription preparation, not the host fallback verdict.
        // Let its failures reach CreateSubscription's error handling without admitting the query.
        if (AllowsAnonymousQuery(queryName, requestContext.RequestServices))
        {
            return true;
        }

        try
        {
            var fallback = requestContext.RequestServices?.GetService<IEndpointFallbackAuthorization>() ??
                serviceProvider.GetRequiredService<IEndpointFallbackAuthorization>();
            if (await fallback.IsAuthorized(requestContext, principal, token))
            {
                token.ThrowIfCancellationRequested();
                return true;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            // An unavailable host policy is a denial, never permission to execute the query.
            logger.HostFallbackCheckFailed(queryName.Value, queryId, exception);
        }

        await callbacks.OnUnauthorized(queryId, token);
        return false;
    }

    Task<bool> HasRejectedOperationCredential(FullyQualifiedQueryName queryName, IHttpRequestContext context, CancellationToken cancellationToken)
    {
        var catalog = context.RequestServices?.GetService<IQueryPerformerProviders>() ?? serviceProvider.GetService<IQueryPerformerProviders>();
        if (catalog is null || !catalog.TryGetPerformersFor(queryName, out var performer))
        {
            return Task.FromResult(false);
        }

        var access = AccessFor(queryName, performer);
        var gated = context.Items is { } items && CapabilityRequestContext.GetCaller(items) is not null;
        if (access.CredentialTarget is not null || gated)
        {
            return RejectedCredential.IsPresent(context, access.CredentialTarget ?? performer.Type, hostPolicyOnly: false, cancellationToken);
        }

        return access.AllowsAnonymous
            ? Task.FromResult(false)
            : RejectedCredential.IsPresent(context, performer.Type, hostPolicyOnly: true, cancellationToken);
    }

    bool AllowsAnonymousQuery(FullyQualifiedQueryName queryName, IServiceProvider requestServices)
    {
        if (_queryAccess.TryGetValue(queryName, out var access))
        {
            return access.AllowsAnonymous;
        }

        var catalog = requestServices?.GetService<IQueryPerformerProviders>() ?? serviceProvider.GetService<IQueryPerformerProviders>();
        if (catalog is null || !catalog.TryGetPerformersFor(queryName, out var performer))
        {
            return false;
        }

        return AccessFor(queryName, performer).AllowsAnonymous;
    }

    /// <summary>
    /// Resolve anonymous access and the operation to check for rejected credentials once per query, in one scope, not per subscription.
    /// </summary>
    /// <param name="queryName">The query.</param>
    /// <param name="performer">The query performer.</param>
    /// <returns>The query's access metadata.</returns>
    QueryAccess AccessFor(FullyQualifiedQueryName queryName, IQueryPerformer performer) =>
        _queryAccess.GetOrAdd(
            queryName,
            static (_, state) =>
            {
                using var scope = state.ServiceProvider.CreateScope();
                return new QueryAccess(
                    QueryEndpointAccess.AllowsAnonymous(state.Performer, scope.ServiceProvider),
                    QueryEndpointAccess.ScopedCredentialTarget(state.Performer, scope.ServiceProvider));
            },
            (ServiceProvider: serviceProvider, Performer: performer));

    /// <summary>
    /// Creates the identity a subscription keeps for as long as it lives.
    /// </summary>
    /// <param name="query">The <see cref="SubscriptionQuery"/> that was requested.</param>
    /// <param name="principal">The principal that established the subscription.</param>
    /// <param name="queryResult">The result the pipeline produced.</param>
    /// <param name="queryServiceProvider">The <see cref="IServiceProvider"/> of the request.</param>
    /// <returns>The <see cref="ObservableQuerySubscriptionIdentity"/>.</returns>
    /// <remarks>
    /// The built-in pipeline returns its selected principal and coerced arguments explicitly. Legacy custom
    /// pipelines can still publish arguments through the context manager, but an AsyncLocal is not relied on
    /// for the built-in path and no request services or context are retained by the identity.
    /// </remarks>
    ObservableQuerySubscriptionIdentity CreateSubscriptionIdentity(
        SubscriptionQuery query,
        ClaimsPrincipal principal,
        QueryResult queryResult,
        IServiceProvider queryServiceProvider)
    {
        var legacyContext = queryResult.AuthorizedArguments is null ? queryContextManager.Current : null;
        return new ObservableQuerySubscriptionIdentity(
            query.Name,
            queryResult.AuthorizedArguments ?? legacyContext?.Arguments ?? query.Arguments,
            queryResult.AuthorizedPrincipal ?? principal,
            arcOptions.Value.JsonSerializerOptions)
        {
            AuthorizedTenant = queryResult.AuthorizedTenant ?? queryServiceProvider.GetService<TenantIdAccessor>()?.Current,
            SubscriptionScopeSnapshot = queryResult.AuthorizedQueryContext?.SubscriptionScopeSnapshot
        };
    }

    ObservableQuerySubscriptionRequest? DeserializeSubscriptionRequest(object? payload)
    {
        if (payload is null)
        {
            return null;
        }

        if (payload is ObservableQuerySubscriptionRequest request)
        {
            return request;
        }

        // When deserialized from JSON, the payload will be a JsonElement
        if (payload is JsonElement element)
        {
            return element.Deserialize(arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<ObservableQuerySubscriptionRequest>());
        }

        try
        {
            var json = JsonSerializer.Serialize(payload, arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<object>());
            return JsonSerializer.Deserialize(json, arcOptions.Value.JsonSerializerOptions.ResolveTypeInfo<ObservableQuerySubscriptionRequest>());
        }
        catch
        {
            return null;
        }
    }

    QuerySubscriptionMetadata CreateSubscriptionMetadata(
        string subscriptionId,
        ObservableQuerySubscriptionRequest request,
        ObservableQuerySubscriptionHttpRequestContext context,
        string protocol)
    {
        var lastDotIndex = request.QueryName.LastIndexOf('.');
        var readModelType = lastDotIndex >= 0 ? request.QueryName[..lastDotIndex] : request.QueryName;

        return new QuerySubscriptionMetadata
        {
            SubscriptionId = subscriptionId,
            QueryIdentifier = request.QueryName,
            ReadModelType = readModelType,
            ConnectedAt = DateTimeOffset.UtcNow,
            ClientInfo = new QuerySubscriptionClientInfo
            {
                RemoteIpAddress = context.Headers.GetValueOrDefault("X-Forwarded-For") ??
                                  context.Headers.GetValueOrDefault("X-Real-IP") ??
                                  "unknown",
                UserAgent = context.Headers.GetValueOrDefault("User-Agent"),
                UserId = context.User?.Identity?.Name,
                Protocol = protocol
            }
        };
    }

    readonly record struct SubscriptionCallbacks(
        Func<QueryResult, CancellationToken, Task> OnNext,
        Func<QueryResult, CancellationToken, Task> OnPush,
        Func<QueryResult, Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>, CancellationToken, Task<(bool Sent, ObservableQueryFrameOutcome Outcome)>> OnCheckedNext,
        Func<QueryResult, Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>?, CancellationToken, Task<(bool Sent, ObservableQueryFrameOutcome Outcome)>> OnCheckedPush,
        Func<string, string, CancellationToken, Task> OnError,
        Func<string, CancellationToken, Task> OnUnauthorized,
        Func<string, CancellationToken, Task> OnRejectedCredential,
        Func<string, ObservableQueryEmissionVerdict, CancellationToken, Task> OnGuardTermination,
        Action OnCompleted,
        Func<string, Task> OnBacklogOverflow);

    readonly record struct SubscriptionTarget(
        IHttpRequestContext Context,
        IHttpRequestContext RequestContext,
        ClaimsPrincipal Principal,
        string QueryId,
        ObservableQuerySubscriptionRequest Request,
        ObservableQuerySubscriptionServiceScope? Scope,
        Task<bool>? RejectedCredentialCheck,
        bool OutlivesAdmissionRequest = false);

    readonly record struct SubscriptionQuery(
        FullyQualifiedQueryName Name,
        QueryArguments Arguments,
        Paging Paging,
        Sorting Sorting);

    sealed class SubscriptionSession
    {
        public required ObservableQuerySubscriptionHttpRequestContext SubscriptionContext { get; init; }
        public required ObservableQuerySubscriptionStates Subscriptions { get; init; }
        public required string ConnectionId { get; init; }
        public required CancellationTokenSource ConnectionCancellation { get; init; }
        public required string QueryId { get; init; }
        public required ObservableQuerySubscriptionRequest Request { get; init; }
        public required ObservableQuerySubscriptionOperation Operation { get; init; }
        public required string Protocol { get; init; }
        public required ObservableQuerySubscriptionServiceScope Scope { get; init; }
        public required Func<ObservableQueryHubMessage, CancellationToken, Task<bool>> Send { get; init; }
        public required Func<ObservableQueryHubMessage, Func<CancellationToken, Task<ObservableQueryEmissionVerdict>>, CancellationToken, Task<(bool Sent, ObservableQueryFrameOutcome Outcome)>> SendChecked { get; init; }
        public required bool SupportsUnavailable { get; init; }
        public Task<bool>? RejectedCredentialCheck { get; init; }
        public bool OutlivesAdmissionRequest { get; init; }
        public Func<Task>? CloseOnRejectedCredential { get; init; }
        public bool WasUnauthorized { get; set; }
        public ObservableQueryTelemetry? Telemetry { get; set; }
    }
}
