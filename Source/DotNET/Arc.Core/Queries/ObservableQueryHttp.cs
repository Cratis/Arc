// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.Channels;
using Cratis.Arc.Authorization;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Http;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries;

/// <summary>
/// Provides shared HTTP handling for observable queries.
/// </summary>
public static class ObservableQueryHttp
{
    /// <summary>
    /// The query string key used to wait for the first result before returning the HTTP response.
    /// </summary>
    public const string WaitForFirstResultQueryStringKey = "waitForFirstResult";

    /// <summary>
    /// The query string key used to override the wait-for-first-result timeout in seconds.
    /// </summary>
    public const string WaitForFirstResultTimeoutQueryStringKey = "waitForFirstResultTimeout";

    /// <summary>
    /// The default timeout used when waiting for the first observable query result.
    /// </summary>
    public static readonly TimeSpan DefaultWaitForFirstResultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The reserved locale selector on observable-query transport URLs.
    /// </summary>
    internal const string TransportCultureQueryStringKey = "_cratisUiCulture";

    /// <summary>
    /// The hint returned with a not-ready response, naming the query-string key that waits for the first result.
    /// </summary>
    internal static readonly string NotReadyHint = string.Create(
        CultureInfo.InvariantCulture,
        $"No result is available for this request yet. Repeat the request with the query-string parameter '{WaitForFirstResultQueryStringKey}=true' to wait for the first available result ('{WaitForFirstResultTimeoutQueryStringKey}=<seconds>' overrides the {DefaultWaitForFirstResultTimeout.TotalSeconds}-second default).");

    /// <summary>
    /// Gets the observable query HTTP options from the provided query string values.
    /// </summary>
    /// <param name="query">The query string values.</param>
    /// <returns>The parsed <see cref="ObservableQueryHttpOptions"/>.</returns>
    public static ObservableQueryHttpOptions GetOptions(IReadOnlyDictionary<string, string> query)
    {
        var waitForFirstResult =
            TryGetValue(query, WaitForFirstResultQueryStringKey, out var waitValue) &&
            bool.TryParse(waitValue, out var parsedWaitValue) &&
            parsedWaitValue;

        var waitForFirstResultTimeout = DefaultWaitForFirstResultTimeout;

        if (TryGetValue(query, WaitForFirstResultTimeoutQueryStringKey, out var timeoutValue) &&
            double.TryParse(timeoutValue, CultureInfo.InvariantCulture, out var timeoutInSeconds) &&
            timeoutInSeconds > 0)
        {
            waitForFirstResultTimeout = TimeSpan.FromSeconds(timeoutInSeconds);
        }

        return new(waitForFirstResult, waitForFirstResultTimeout);
    }

    /// <summary>
    /// Creates the HTTP response for an observable query result.
    /// </summary>
    /// <param name="queryContext">The <see cref="QueryContext"/> for the current request.</param>
    /// <param name="streamingData">The observable query result.</param>
    /// <param name="options">The <see cref="ObservableQueryHttpOptions"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> for the request.</param>
    /// <returns>The <see cref="ObservableQueryHttpResponse"/> to send.</returns>
    public static async Task<ObservableQueryHttpResponse> CreateResponse(
        QueryContext queryContext,
        object streamingData,
        ObservableQueryHttpOptions options,
        CancellationToken cancellationToken)
    {
        var elementType = ObservableQueryElementOperations.FindElementType(streamingData.GetType(), typeof(IObservable<>));
        if (elementType is null)
        {
            return new(CreateSuccessResult(queryContext, streamingData, ObservableQueryPaging.Capture(queryContext)), HttpStatusCode.OK);
        }

        return await ObservableQueryElementOperations.For(elementType).CreateHttpResponse(new(queryContext, options, null, cancellationToken), streamingData);
    }

    /// <summary>
    /// Creates an HTTP response after request-scoped interception and emission guards.
    /// </summary>
    /// <param name="queryContext">The query context.</param>
    /// <param name="streamingData">The observable or async enumerable result.</param>
    /// <param name="options">The snapshot wait options.</param>
    /// <param name="requestContext">The current request.</param>
    /// <returns>The HTTP response to send.</returns>
    internal static async Task<ObservableQueryHttpResponse> CreateResponse(
        QueryContext queryContext,
        object streamingData,
        ObservableQueryHttpOptions options,
        IHttpRequestContext requestContext)
    {
        var elementType = ObservableQueryElementOperations.FindElementType(streamingData.GetType(), typeof(IObservable<>)) ??
            ObservableQueryElementOperations.FindElementType(streamingData.GetType(), typeof(IAsyncEnumerable<>));

        var response = elementType is null
            ? new ObservableQueryHttpResponse(CreateSuccessResult(queryContext, streamingData, ObservableQueryPaging.Capture(queryContext)), HttpStatusCode.OK)
            : await ObservableQueryElementOperations.For(elementType).CreateHttpResponse(
                new(queryContext, options, requestContext, requestContext.RequestAborted), streamingData);
        var services = requestContext.RequestServices;
        var exposeExceptionDetails = services.GetService<IOptions<ArcOptions>>()?.Value.ExposeExceptionDetails ?? false;
        ExceptionResponseMapping.Apply(response.Result, services, GetLogger(services));
        ExceptionDetailRedactor.Redact(response.Result, exposeExceptionDetails, GetLogger(services));
        if (ExceptionResponseMapping.ResponseFor(response.Result) is { } mapping)
        {
            foreach (var header in mapping.Headers) requestContext.SetResponseHeader(header.Key, header.Value);
            return response with { StatusCode = mapping.StatusCode };
        }

        return response;
    }

    /// <summary>
    /// Creates the HTTP response for an observable of a known element type.
    /// </summary>
    /// <typeparam name="T">The element type of the observable.</typeparam>
    /// <param name="context">The query and request state for the HTTP response.</param>
    /// <param name="streamingData">The observable query result.</param>
    /// <returns>The <see cref="ObservableQueryHttpResponse"/> to send.</returns>
    internal static async Task<ObservableQueryHttpResponse> CreateResponseForObservable<T>(ObservableQueryHttpContext context, object streamingData)
    {
        if (context.Request is not null)
        {
            return await CreateRequestResponse<T>(context, streamingData);
        }

        var queryContext = context.Query;
        var options = context.Options;
        if (TryGetCurrentValue(streamingData, queryContext, out var current))
        {
            return new(CreateSuccessResult(queryContext, current.Value, current.Paging), HttpStatusCode.OK);
        }

        if (!options.WaitForFirstResult)
        {
            // The observable has not produced its first result yet — a transient, expected state (for example a page
            // past the end of the data, or a subscription that has not emitted yet), not a failure. Return a not-ready
            // result (no exception) with 202 Accepted so a caller does not read a pending query as a crash; the caller
            // can add the wait-for-first-result query string key to wait for the first result instead.
            return NotReadyResponse(queryContext);
        }

        try
        {
            var observable = (IObservable<T>)streamingData;
            var waitResult = await WaitForFirstResult(observable, context);

            if (waitResult.TimedOut)
            {
                return new(
                    QueryResult.Error(
                        queryContext.CorrelationId,
                        $"Timed out waiting {options.WaitForFirstResultTimeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds for the first observable query result."),
                    HttpStatusCode.RequestTimeout);
            }

            if (waitResult.CompletedWithoutResult)
            {
                return new(
                    QueryResult.Error(queryContext.CorrelationId, "Observable query completed before producing its first result."),
                    HttpStatusCode.InternalServerError);
            }

            return new(CreateSuccessResult(queryContext, waitResult.Value, waitResult.Paging), HttpStatusCode.OK);
        }
        catch (InvalidCastException exception)
        {
            return new(QueryResult.Error(queryContext.CorrelationId, exception), HttpStatusCode.InternalServerError);
        }
    }

    static async Task<ObservableQueryHttpResponse> CreateRequestResponse<T>(ObservableQueryHttpContext context, object streamingData)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.Request!.RequestAborted);
        ConfigureDeadline<T>(deadline, context.Options, streamingData);

        // Only this request's consumer invokes scoped collaborators. Producer callbacks enqueue values with their paging,
        // so their ambient identity cannot leak into interception and no asynchronous callback outlives the scope.
        var services = context.Request!.RequestServices;
        try
        {
            var principal = PrincipalFor(context);
            using var identity = BeginRequestEmissionIdentity(context, services, principal);
            var processing = new EmissionProcessingContext(
                context,
                services.GetRequiredService<IReadModelInterceptors>(),
                services.GetRequiredService<IObservableQueryEmissionGuards>(),
                principal,
                deadline.Token);
            return streamingData is IAsyncEnumerable<T> enumerable
                ? await CreateEnumerableResponse(processing, enumerable)
                : await CreateObservableResponse(processing, (IObservable<T>)streamingData);
        }
        catch (OperationCanceledException) when (context.Request.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return new(
                QueryResult.Error(
                    context.Query.CorrelationId,
                    $"Timed out waiting {context.Options.WaitForFirstResultTimeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds for the first observable query result."),
                HttpStatusCode.RequestTimeout);
        }
        catch (Exception error) when (!IsFatal(error))
        {
            GetLogger(services).ObservableHttpQueryFailed(error, context.Query.CorrelationId);
            return new(QueryResult.Error(context.Query.CorrelationId, error), HttpStatusCode.InternalServerError);
        }
    }

    static void ConfigureDeadline<T>(CancellationTokenSource deadline, ObservableQueryHttpOptions options, object streamingData)
    {
        if (options.WaitForFirstResult && streamingData is IObservable<T>)
        {
            deadline.CancelAfter(options.WaitForFirstResultTimeout);
        }
    }

    static ClaimsPrincipal? PrincipalFor(ObservableQueryHttpContext context) =>
        context.Request is { } request
            ? ObservableQuerySubscriptionHttpRequestContext.CaptureEmissionPrincipal(request, context.Query.AuthorizedPrincipal)
            : context.Query.AuthorizedPrincipal;

    static IDisposable BeginRequestEmissionIdentity(ObservableQueryHttpContext context, IServiceProvider services, ClaimsPrincipal? principal)
    {
        var request = context.Request!;
        var tenant = context.Query.EmissionTenant ?? services.GetService<TenantIdAccessor>()?.Current;
        var nativeRequest = context.Query.NativeEmissionRequest ??
            (services.GetService<IAuthorizationPolicyRuntime>() as IAuthorizationEmissionRuntime)?.CaptureLiveRequest(services);

        return ObservableEmissionIdentity.Begin(request, services, principal!, tenant, nativeRequest);
    }

    static async Task<ObservableQueryHttpResponse> CreateObservableResponse<T>(EmissionProcessingContext processing, IObservable<T> streamingData)
    {
        var queryContext = processing.Http.Query;
        if (!processing.Http.Options.WaitForFirstResult)
        {
            return TryGetCurrentValue(streamingData, queryContext, out var current)
                ? await ProcessEmission<T>(processing, current.Value, current.Paging)
                : NotReadyResponse(queryContext);
        }

        var emissions = Channel.CreateUnbounded<(T Value, PagingInfo Paging)>(new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
        using var subscription = streamingData.Subscribe(System.Reactive.Observer.Create<T>(
            value => emissions.Writer.TryWrite((value, ObservableQueryPaging.CaptureFor(value, queryContext))),
            error => emissions.Writer.TryComplete(error),
            () => emissions.Writer.TryComplete()));

        var cachedResponse = await ProcessUnreplayedCache(processing, streamingData, emissions.Reader);
        if (cachedResponse is { StatusCode: not HttpStatusCode.Accepted } readyResponse)
        {
            return readyResponse;
        }

        await foreach (var (value, paging) in emissions.Reader.ReadAllAsync(processing.Token))
        {
            var response = await ProcessEmission<T>(processing, value, paging);
            if (response.StatusCode != HttpStatusCode.Accepted)
            {
                return response;
            }
        }

        return new(QueryResult.Error(queryContext.CorrelationId, "Observable query completed before producing its first result."), HttpStatusCode.InternalServerError);
    }

    static async Task<ObservableQueryHttpResponse?> ProcessUnreplayedCache<T>(
        EmissionProcessingContext processing,
        IObservable<T> streamingData,
        ChannelReader<(T Value, PagingInfo Paging)> emissions)
    {
        // Replay subjects supply their current value while subscribing. Other Value-bearing observables may
        // not replay (including a completed BehaviorSubject), so process their cache if no value was queued.
        if (!emissions.TryPeek(out _) && TryGetCurrentValue(streamingData, processing.Http.Query, out var cached))
        {
            return await ProcessEmission<T>(processing, cached.Value, cached.Paging);
        }

        return null;
    }

    static async Task<ObservableQueryHttpResponse> ProcessEmission<T>(EmissionProcessingContext processing, object? value, PagingInfo paging)
    {
        var queryContext = processing.Http.Query;
        var token = processing.Token;
        token.ThrowIfCancellationRequested();
        var data = await processing.Interceptors.InterceptEmission(typeof(T), value, processing.Http.Request!.RequestServices);
        token.ThrowIfCancellationRequested();
        var verdict = await Guard(processing);
        token.ThrowIfCancellationRequested();

        return verdict switch
        {
            ObservableQueryEmissionVerdict.Suppress => NotReadyResponse(queryContext),
            ObservableQueryEmissionVerdict.DenyAndTerminate => new(QueryResult.Unauthorized(queryContext.CorrelationId), HttpStatusCode.Forbidden),
            ObservableQueryEmissionVerdict.Unavailable => UnavailableResponse(processing.Http),
            _ => new(CreateSuccessResult(queryContext, data, paging), HttpStatusCode.OK)
        };
    }

    static ObservableQueryHttpResponse NotReadyResponse(QueryContext queryContext)
    {
        var result = QueryResult.NotReady(queryContext.CorrelationId);
        result.NotReadyHint = NotReadyHint;
        return new(result, HttpStatusCode.Accepted);
    }

    static ObservableQueryHttpResponse UnavailableResponse(ObservableQueryHttpContext context)
    {
        context.Request!.SetResponseHeader("Retry-After", "1");
        return new(QueryResult.Retryable(context.Query.CorrelationId, "The emission check is temporarily unavailable."), HttpStatusCode.ServiceUnavailable);
    }

    static async Task<ObservableQueryHttpResponse> CreateEnumerableResponse<T>(EmissionProcessingContext processing, IAsyncEnumerable<T> enumerable)
    {
        var queryContext = processing.Http.Query;
        var values = new List<object>();
        await foreach (var value in enumerable.WithCancellation(processing.Token))
        {
            var response = await ProcessEmission<T>(processing with { IsFirstEmission = values.Count == 0 }, value, ObservableQueryPaging.Capture(queryContext));
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable)
            {
                return response;
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                values.Add(response.Result.Data);
            }
        }

        return new(CreateSuccessResult(queryContext, values, ObservableQueryPaging.Capture(queryContext)), HttpStatusCode.OK);
    }

    static Task<ObservableQueryEmissionVerdict> Guard(EmissionProcessingContext processing)
    {
        var queryContext = processing.Http.Query;
        var request = processing.Http.Request!;

        return processing.Guards.HasGuards
            ? processing.Guards.Guard(new ObservableQueryEmissionContext(
                queryContext.Name,
                queryContext.Arguments ?? QueryArguments.Empty,
                processing.Principal,
                queryContext.CorrelationId,
                request.RequestServices,
                processing.IsFirstEmission,
                processing.Token)
            {
                SubscriptionScopeSnapshot = queryContext.SubscriptionScopeSnapshot
            })
            : Task.FromResult(ObservableQueryEmissionVerdict.Allow);
    }

    static ILogger GetLogger(IServiceProvider services) =>
        services.GetService<ILoggerFactory>()?.CreateLogger(typeof(ObservableQueryHttp).FullName!) ?? NullLogger.Instance;

    static bool IsFatal(Exception error) => error is OutOfMemoryException or StackOverflowException or
        AccessViolationException or AppDomainUnloadedException or BadImageFormatException or
        CannotUnloadAppDomainException or InvalidProgramException;

    static async Task<ObservableWaitResult<T>> WaitForFirstResult<T>(IObservable<T> observable, ObservableQueryHttpContext context)
    {
        var taskCompletionSource = new TaskCompletionSource<ObservableWaitResult<T>>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            using var subscription = observable.Subscribe(System.Reactive.Observer.Create<T>(
                value => taskCompletionSource.TrySetResult(new(false, false, value, ObservableQueryPaging.CaptureFor(value, context.Query))),
                exception => taskCompletionSource.TrySetException(exception),
                () => taskCompletionSource.TrySetResult(new(false, true, default!, PagingInfo.NotPaged))));

            return await taskCompletionSource.Task.WaitAsync(context.Options.WaitForFirstResultTimeout, context.CancellationToken);
        }
        catch (TimeoutException)
        {
            return new(true, false, default!, PagingInfo.NotPaged);
        }
    }

    static QueryResult CreateSuccessResult(QueryContext queryContext, object? data, PagingInfo paging) =>
        new()
        {
            CorrelationId = queryContext.CorrelationId,
            Data = data!,
            IsAuthorized = true,
            ValidationResults = [],
            ExceptionMessages = [],
            ExceptionStackTrace = string.Empty,
            Paging = ObservableQueryPaging.ReportsPaging(data?.GetType()) ? paging : PagingInfo.NotPaged
        };

    static bool TryGetCurrentValue(object streamingData, QueryContext queryContext, out (object? Value, PagingInfo Paging) current)
    {
        var valueProperty = streamingData.GetType().GetProperty("Value");
        if (valueProperty is not null)
        {
            var value = valueProperty.GetValue(streamingData);
            current = (value, ObservableQueryPaging.CaptureFor(value, queryContext));
            return true;
        }

        current = default;
        return false;
    }

    static bool TryGetValue(IReadOnlyDictionary<string, string> values, string key, out string value)
    {
        if (values.TryGetValue(key, out value!))
        {
            return true;
        }

        var matchedValue = values
            .Where(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Value)
            .FirstOrDefault();

        if (matchedValue is not null)
        {
            value = matchedValue;
            return true;
        }

        value = string.Empty;
        return false;
    }
    readonly record struct ObservableWaitResult<T>(bool TimedOut, bool CompletedWithoutResult, T Value, PagingInfo Paging);

    sealed record EmissionProcessingContext(
        ObservableQueryHttpContext Http,
        IReadModelInterceptors Interceptors,
        IObservableQueryEmissionGuards Guards,
        ClaimsPrincipal? Principal,
        CancellationToken Token)
    {
        /// <summary>
        /// Gets whether this emission precedes the first delivered result.
        /// </summary>
        public bool IsFirstEmission { get; init; } = true;
    }
}
