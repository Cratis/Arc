// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cratis.Arc.Authorization;
using Cratis.Arc.DependencyInjection;
using Cratis.Arc.Identity.Approvals;
using Cratis.Arc.Observability;
using Cratis.Arc.Tenancy;
using Cratis.Arc.Validation;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Cratis.Monads;
using Cratis.Traces;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OneOf;

namespace Cratis.Arc.Commands;

/// <summary>
/// Represents an implementation of <see cref="ICommandPipeline"/>.
/// </summary>
/// <param name="correlationIdAccessor">The <see cref="ICorrelationIdAccessor"/> to use for accessing correlation IDs.</param>
/// <param name="commandFilters">The <see cref="ICommandFilters"/> to use for filtering commands.</param>
/// <param name="handlerProviders">The <see cref="ICommandHandlerProviders"/> to use for finding command handlers.</param>
/// <param name="valueHandlers">The <see cref="ICommandResponseValueHandlers"/> to use for handling response values.</param>
/// <param name="contextModifier">The <see cref="ICommandContextModifier"/> to use for setting the current command context.</param>
/// <param name="contextValuesBuilder">The <see cref="ICommandContextValuesBuilder"/> to use for building command context values.</param>
/// <param name="argumentResolver">The <see cref="ICommandHandlerArgumentResolver"/> to use for resolving handler arguments.</param>
/// <param name="executionScopes">The discovered <see cref="ICommandExecutionScope"/> implementations that participate in every command's execution.</param>
/// <param name="scopeFactory">The <see cref="IServiceScopeFactory"/> used to create a dedicated service scope when no <see cref="IServiceProvider"/> is provided.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
[Singleton]
public class CommandPipeline(
    ICorrelationIdAccessor correlationIdAccessor,
    ICommandFilters commandFilters,
    ICommandHandlerProviders handlerProviders,
    ICommandResponseValueHandlers valueHandlers,
    ICommandContextModifier contextModifier,
    ICommandContextValuesBuilder contextValuesBuilder,
    ICommandHandlerArgumentResolver argumentResolver,
    IInstancesOf<ICommandExecutionScope> executionScopes,
    IServiceScopeFactory scopeFactory,
    IActivitySource<CommandPipeline> activitySource) : ICommandPipelineWithCancellation
{
    /// <inheritdoc/>
    public async Task<CommandResult> Execute(object command, ValidationResultSeverity? allowedSeverity = default)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Execute(command, scope.ServiceProvider, allowedSeverity, CancellationToken.None);
    }

    /// <inheritdoc/>
    public async Task<CommandResult> Execute(object command, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Execute(command, scope.ServiceProvider, allowedSeverity, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CommandResult<TResult>> Execute<TResult>(object command, ValidationResultSeverity? allowedSeverity = default)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Execute<TResult>(command, scope.ServiceProvider, allowedSeverity, CancellationToken.None);
    }

    /// <inheritdoc/>
    public async Task<CommandResult<TResult>> Execute<TResult>(object command, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Execute<TResult>(command, scope.ServiceProvider, allowedSeverity, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CommandResult> Validate(object command, ValidationResultSeverity? allowedSeverity = default)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Validate(command, scope.ServiceProvider, allowedSeverity, CancellationToken.None);
    }

    /// <inheritdoc/>
    public async Task<CommandResult> Validate(object command, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await Validate(command, scope.ServiceProvider, allowedSeverity, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<CommandResult> Execute(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity = default) =>
        Execute(command, serviceProvider, allowedSeverity, CancellationToken.None);

    /// <inheritdoc/>
    public async Task<CommandResult> Execute(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var receipt = OperationContextScope.BeginPipeline(serviceProvider);
        using var span = activitySource.Execute(TypeNameOf(command.GetType()));
        OperationActivity.AddCommandType(span.Activity, command.GetType());
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await ExecuteCore(command, serviceProvider, allowedSeverity, null, span.Activity, cancellationToken);
            RecordCommand(span.Activity, serviceProvider, command.GetType(), result, started, cancellationToken);
            return result;
        }
        catch (Exception ex)
        {
            RecordCommandFailure(span.Activity, serviceProvider, command.GetType(), ex, started, cancellationToken);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<CommandResult<TResult>> Execute<TResult>(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity = default) =>
        Execute<TResult>(command, serviceProvider, allowedSeverity, CancellationToken.None);

    /// <inheritdoc/>
    public async Task<CommandResult<TResult>> Execute<TResult>(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        var result = await Execute(command, serviceProvider, allowedSeverity, cancellationToken);
        if (result is CommandResult<TResult> typed)
        {
            return typed;
        }

        // The pipeline builds the result as CommandResult<runtimeTypeOfResponse>, which is not CommandResult<TResult>
        // even when the response is assignable to TResult (generics are invariant, so CommandResult<Dog> is not a
        // CommandResult<IAnimal>). Re-wrap when there is no response, or the response is a TResult — covering both the
        // failure/no-response case and a TResult that is an interface or base type. Only a genuine type mismatch falls
        // through to the cast, which still throws the documented InvalidCastException.
        var response = result.ResponseValue;
        if (response is null || response is TResult)
        {
            return new CommandResult<TResult>
            {
                CorrelationId = result.CorrelationId,
                IsAuthorized = result.IsAuthorized,
                ValidationResults = result.ValidationResults,
                ExceptionMessages = result.ExceptionMessages,
                ExceptionStackTrace = result.ExceptionStackTrace,
                ExceptionResponseCandidate = result.ExceptionResponseCandidate,
                ErrorCode = result.ErrorCode,
                Feedback = result.Feedback,
                AuthorizationFailureReason = result.AuthorizationFailureReason,
                AuthorizationConfigurationFailed = result.AuthorizationConfigurationFailed,
                Recovery = result.Recovery,
                IsRetryable = result.IsRetryable,
                IsMissingHandler = result.IsMissingHandler,
                OperationOutcomes = result.OperationOutcomes,
                Response = response is TResult typedResponse ? typedResponse : default
            };
        }

        return (CommandResult<TResult>)result;
    }

    /// <summary>
    /// Executes a command for a hosted transport, preparing authentication and an owned identity-bound scope when required.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="requestServices">The original request provider.</param>
    /// <param name="allowedSeverity">The validation severity threshold.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>The command result.</returns>
    public async Task<CommandResult> ExecuteHosted(object command, IServiceProvider requestServices, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        // The span starts before authorization is prepared, so a request turned away on the way in is traced and
        // measured like one turned away inside the pipeline.
        using var span = activitySource.Execute(TypeNameOf(command.GetType()));
        OperationActivity.AddCommandType(span.Activity, command.GetType());
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await ExecuteHostedCore(command, requestServices, allowedSeverity, span.Activity, cancellationToken);
            RecordCommand(span.Activity, requestServices, command.GetType(), result, started, cancellationToken);
            return result;
        }
        catch (Exception ex)
        {
            RecordCommandFailure(span.Activity, requestServices, command.GetType(), ex, started, cancellationToken);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<CommandResult> Validate(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity = default) =>
        Validate(command, serviceProvider, allowedSeverity, CancellationToken.None);

    /// <inheritdoc/>
    public async Task<CommandResult> Validate(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var receipt = OperationContextScope.BeginPipeline(serviceProvider);
        using var span = activitySource.Validate(TypeNameOf(command.GetType()));
        OperationActivity.AddCommandType(span.Activity, command.GetType());
        try
        {
            var result = await ValidateCore(command, serviceProvider, allowedSeverity, null, span.Activity, cancellationToken);
            RecordValidation(span.Activity, result, cancellationToken);
            return result;
        }
        catch (Exception ex)
        {
            RecordValidationFailure(span.Activity, ex, cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// Gets the telemetry name of a command type.
    /// </summary>
    /// <param name="type">The command type.</param>
    /// <returns>The full name, or the short name when there is none.</returns>
    internal static string TypeNameOf(Type type) => type.FullName ?? type.Name;

    /// <summary>
    /// Gets the authorization declaration of a command type, recording a configuration failure as a null result.
    /// </summary>
    /// <param name="commandType">The command type.</param>
    /// <param name="services">The request services.</param>
    /// <param name="activity">The active span, if any.</param>
    /// <returns>The declaration, or null when authorization is misconfigured.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">The declarations are unavailable; reported as a null result.</exception>
    internal static AuthorizationDeclaration? GetHostedDeclaration(Type commandType, IServiceProvider services, Activity? activity)
    {
        try
        {
            var declarations = services.GetService<AuthorizationDeclarations>() ??
                throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.");
            return declarations.For(commandType);
        }
        catch (Exception exception) when (exception is InvalidAuthorizationConfiguration or AmbiguousAuthorizationLevel)
        {
            OperationActivity.RecordException(activity, exception);
            services.GetService<ILogger<CommandPipeline>>()?.AuthorizationConfigurationFailed(exception);
            return null;
        }
    }

    /// <summary>
    /// Ensures protected command decisions are supported by the request services.
    /// </summary>
    /// <param name="services">The request services.</param>
    /// <exception cref="ProtectedDecisionsRequireCommandAwareReader">Protected decisions have no command-aware reader.</exception>
    internal static void EnsureDecisionSupport(IServiceProvider services)
    {
        CommandDecisionPolicy.ThrowIfConflicting();
        if (CommandDecisionPolicy.IsProtected)
        {
            var support = services.GetService<ICommandProtectedDecisionSupport>() ??
                throw new ProtectedDecisionsRequireCommandAwareReader();
            support.EnsureSupported(services);
        }
    }

    /// <summary>
    /// Records the outcome of a command on its span and metrics.
    /// </summary>
    /// <param name="activity">The active span, if any.</param>
    /// <param name="serviceProvider">The request services.</param>
    /// <param name="commandType">The command type.</param>
    /// <param name="result">The result, or null when the command failed.</param>
    /// <param name="started">The start timestamp.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    internal static void RecordCommand(Activity? activity, IServiceProvider serviceProvider, Type commandType, CommandResult? result, long started, CancellationToken cancellationToken)
    {
        var metrics = serviceProvider.GetService<PipelineMetrics>();
        var measured = metrics?.CommandsEnabled == true;
        if (activity is not { IsAllDataRequested: true } && !measured)
        {
            return;
        }

        var outcome = result is null ? OperationOutcomes.ForException(cancellationToken) : OperationOutcomes.For(result, cancellationToken);
        if (result is not null)
        {
            OperationActivity.AddCorrelationId(activity, result.CorrelationId);
        }

        OperationActivity.RecordOutcome(activity, WellKnownTelemetryNames.CommandOutcome, outcome, result?.ValidationResults ?? []);
        if (measured)
        {
            metrics!.RecordCommand(TypeNameOf(commandType), outcome, Stopwatch.GetElapsedTime(started));
        }
    }

    /// <summary>
    /// Records a command failure on its span and metrics.
    /// </summary>
    /// <param name="activity">The active span, if any.</param>
    /// <param name="serviceProvider">The request services.</param>
    /// <param name="commandType">The command type.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="started">The start timestamp.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    internal static void RecordCommandFailure(Activity? activity, IServiceProvider serviceProvider, Type commandType, Exception exception, long started, CancellationToken cancellationToken)
    {
        OperationActivity.RecordException(activity, exception);
        RecordCommand(activity, serviceProvider, commandType, null, started, cancellationToken);
    }

    /// <summary>
    /// Records the outcome of a validation on its span.
    /// </summary>
    /// <param name="activity">The active span, if any.</param>
    /// <param name="result">The result.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    internal static void RecordValidation(Activity? activity, CommandResult result, CancellationToken cancellationToken)
    {
        if (activity is { IsAllDataRequested: true })
        {
            OperationActivity.AddCorrelationId(activity, result.CorrelationId);
            OperationActivity.RecordOutcome(activity, WellKnownTelemetryNames.CommandOutcome, OperationOutcomes.For(result, cancellationToken), result.ValidationResults);
        }
    }

    /// <summary>
    /// Records a validation failure on its span.
    /// </summary>
    /// <param name="activity">The active span, if any.</param>
    /// <param name="exception">The failure.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    internal static void RecordValidationFailure(Activity? activity, Exception exception, CancellationToken cancellationToken)
    {
        OperationActivity.RecordException(activity, exception);
        OperationActivity.RecordOutcome(activity, WellKnownTelemetryNames.CommandOutcome, OperationOutcomes.ForException(cancellationToken), []);
    }

    /// <summary>
    /// Prepares validation-only HTTP authentication before any identity-bound command context providers run.
    /// </summary>
    /// <param name="command">The command to validate.</param>
    /// <param name="requestServices">The original request provider.</param>
    /// <param name="allowedSeverity">The severity threshold.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>The validation result.</returns>
    internal async Task<CommandResult> ValidateHosted(object command, IServiceProvider requestServices, ValidationResultSeverity? allowedSeverity, CancellationToken cancellationToken)
    {
        using var span = activitySource.Validate(TypeNameOf(command.GetType()));
        OperationActivity.AddCommandType(span.Activity, command.GetType());
        try
        {
            var result = await ValidateHostedCore(command, requestServices, allowedSeverity, span.Activity, cancellationToken);
            RecordValidation(span.Activity, result, cancellationToken);
            return result;
        }
        catch (Exception ex)
        {
            RecordValidationFailure(span.Activity, ex, cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// Reports a body-binding failure only after resource-free authorization, without creating a command context.
    /// </summary>
    /// <param name="request">The <see cref="UnboundCommandRefusalRequest"/> describing the unbound command.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>The authorization refusal or the original binding failure.</returns>
    internal Task<CommandResult> RefuseUnboundHosted(UnboundCommandRefusalRequest request, CancellationToken cancellationToken) =>
        new UnboundCommandRefusal(activitySource, GetCorrelationId, PrepareHostedType).Refuse(request, cancellationToken);

    static async ValueTask<PreparedAuthorization?> PrepareAuthorization(Type commandType, IServiceProvider services, PreparedAuthorization? supplied, CancellationToken cancellationToken)
    {
        var declarations = services.GetService<AuthorizationDeclarations>() ??
            throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.");
        if (supplied is not null || !declarations.For(commandType).RequiresAsynchronousEvaluation)
        {
            return supplied;
        }

        return await (services.GetService<AuthorizationEvaluation>() ??
            throw new InvalidAuthorizationConfiguration("Authorization evaluation is unavailable."))
            .Prepare(commandType, services, cancellationToken);
    }

    static bool AttachAuthorizedPrincipal(PreparedAuthorization? prepared, AuthorizationPrincipalLease lease, IServiceProvider services, out TenantId? boundTenant)
    {
        boundTenant = null;
        if (prepared is null)
        {
            return true;
        }

        if (!AuthorizationEvaluator.CheckRoles(prepared.Declaration, prepared.SelectedPrincipal, prepared.EvaluatesAnonymous))
        {
            return false;
        }

        if (prepared.PrincipalChanged)
        {
            lease.Attach(services.GetRequiredService<AuthorizationPrincipalScope>()
                .Begin(prepared.SelectedPrincipal!, services, out boundTenant));
        }

        return true;
    }

    static CommandResult MapException(CorrelationId correlationId, CommandContext? context, Exception exception)
    {
        if (UnauthorizedCause.IsCauseOf(exception) || ReadModelKeyResolutionDenied.IsCauseOf(exception))
        {
            return CommandResult.Unauthorized(correlationId);
        }

        try
        {
            if (context?.ServiceProvider?.GetService<IInstancesOf<ICommandExceptionMapper>>() is { } mappers)
            {
                foreach (var mapper in mappers)
                {
                    if (mapper.TryMap(context, exception, out var mapped))
                    {
                        return mapped;
                    }
                }
            }
        }
        catch (Exception mappingFailure)
        {
            // A failed mapper still fails the command and lets execution scopes roll back their pending work.
            return CommandResult.Error(correlationId, mappingFailure);
        }

        return CommandResult.FromException(correlationId, exception);
    }

    static bool IsWrapper(object value) => value switch
    {
#if NET11_0_OR_GREATER
        IUnion => true,
#endif
        IMonadValue => true,
        IOneOf => true,
        _ => false
    };

    static bool IsValueTuple(object? value) =>
        value?.GetType() is { IsGenericType: true } type && IsValueTupleDefinition(type.GetGenericTypeDefinition());

    static bool IsValueTupleDefinition(Type definition) =>
        definition == typeof(ValueTuple<>) ||
        definition == typeof(ValueTuple<,>) ||
        definition == typeof(ValueTuple<,,>) ||
        definition == typeof(ValueTuple<,,,>) ||
        definition == typeof(ValueTuple<,,,,>) ||
        definition == typeof(ValueTuple<,,,,,>) ||
        definition == typeof(ValueTuple<,,,,,,>) ||
        definition == typeof(ValueTuple<,,,,,,,>);

    static bool ContextValuesMatch(CommandContextValues actual, CommandContextValues original) =>
        actual.Count == original.Count && actual.All(pair => original.TryGetValue(pair.Key, out var previous) && Equals(previous, pair.Value));

    async Task<CommandResult> ExecuteHostedCore(object command, IServiceProvider requestServices, ValidationResultSeverity? allowedSeverity, Activity? activity, CancellationToken cancellationToken)
    {
        using var decisionPolicy = CommandDecisionPolicy.Begin(command.GetType(), requestServices);
        try
        {
            EnsureDecisionSupport(requestServices);
        }
        catch (Exception exception)
        {
            OperationActivity.RecordException(activity, exception);
            return CommandResult.FromException(GetCorrelationId(), exception);
        }
        using var receipt = OperationContextScope.BeginIfNotSet(requestServices);
        var declaration = GetHostedDeclaration(command.GetType(), requestServices, activity);
        if (declaration is null)
        {
            return CommandResult.AuthorizationConfigurationFailure(GetCorrelationId());
        }

        if (!declaration.RequiresAsynchronousEvaluation)
        {
            return await ExecuteCore(command, requestServices, allowedSeverity, null, activity, cancellationToken);
        }

        var (prepared, failure) = await PrepareHosted(command, requestServices, activity, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        if (!prepared!.PrincipalChanged)
        {
            return await ExecuteCore(command, requestServices, allowedSeverity, prepared, activity, cancellationToken);
        }

        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await ExecuteCore(command, scope.ServiceProvider, allowedSeverity, prepared, activity, cancellationToken);
    }

    async Task<CommandResult> ValidateHostedCore(object command, IServiceProvider requestServices, ValidationResultSeverity? allowedSeverity, Activity? activity, CancellationToken cancellationToken)
    {
        using var decisionPolicy = CommandDecisionPolicy.Begin(command.GetType(), requestServices);
        try
        {
            EnsureDecisionSupport(requestServices);
        }
        catch (Exception exception)
        {
            OperationActivity.RecordException(activity, exception);
            return CommandResult.FromException(GetCorrelationId(), exception);
        }
        using var receipt = OperationContextScope.BeginIfNotSet(requestServices);
        var declaration = GetHostedDeclaration(command.GetType(), requestServices, activity);
        if (declaration is null)
        {
            return CommandResult.AuthorizationConfigurationFailure(GetCorrelationId());
        }

        if (!declaration.RequiresAsynchronousEvaluation)
        {
            return await ValidateCore(command, requestServices, allowedSeverity, null, activity, cancellationToken);
        }

        var (prepared, failure) = await PrepareHosted(command, requestServices, activity, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        if (!prepared!.PrincipalChanged)
        {
            return await ValidateCore(command, requestServices, allowedSeverity, prepared, activity, cancellationToken);
        }

        using var scope = scopeFactory.CreateScope();
        using var ownership = AuthorizationExecutionScopes.Begin(scope.ServiceProvider);
        return await ValidateCore(command, scope.ServiceProvider, allowedSeverity, prepared, activity, cancellationToken);
    }

    Task<(PreparedAuthorization? Authorization, CommandResult? Failure)> PrepareHosted(object command, IServiceProvider services, Activity? activity, CancellationToken token) =>
        PrepareHostedType(command.GetType(), services, activity, token);

    async Task<(PreparedAuthorization? Authorization, CommandResult? Failure)> PrepareHostedType(Type commandType, IServiceProvider services, Activity? activity, CancellationToken token)
    {
        try
        {
            var authorization = await (services.GetService<AuthorizationEvaluation>() ??
                throw new InvalidAuthorizationConfiguration("Authorization evaluation is unavailable.")).Prepare(commandType, services, token);
            return (authorization, null);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (UnauthorizedCause.IsCauseOf(exception))
        {
            OperationActivity.RecordException(activity, exception);
            return (null, CommandResult.Unauthorized(GetCorrelationId()));
        }
        catch (InvalidAuthorizationConfiguration exception)
        {
            OperationActivity.RecordException(activity, exception);
            services.GetService<ILogger<CommandPipeline>>()?.AuthorizationConfigurationFailed(exception);
            return (null, CommandResult.AuthorizationConfigurationFailure(GetCorrelationId()));
        }
        catch (Exception exception)
        {
            OperationActivity.RecordException(activity, exception);
            services.GetService<ILogger<CommandPipeline>>()?.AuthorizationPreparationFailed(exception);
            return (null, CommandResult.Error(GetCorrelationId(), "An error occurred while preparing authorization."));
        }
    }

    async Task<CommandResult> ExecuteCore(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, PreparedAuthorization? suppliedAuthorization, Activity? activity, CancellationToken cancellationToken)
    {
        // The invocation's AsyncLocal frames (read protection, unit of work, operation boundary) are restored when
        // ExecuteInvocation returns, so AfterCommit runs outside all of them. Only an operation that declares AfterCommit
        // records anything here; otherwise nothing is set up after the commit.
        var afterCommit = new StrongBox<(CommandOperationExecution Operations, CommandContext Context, PreparedAuthorization? Authorization, TenantId? Tenant)?>();
        var result = await ExecuteInvocation(command, serviceProvider, allowedSeverity, suppliedAuthorization, activity, afterCommit, cancellationToken);
        if (afterCommit.Value is { } pending &&
            result.IsSuccess &&
            result.Recovery?.CommitDisposition == CommandCommitDisposition.Committed)
        {
            // The scheme-selected principal and tenant scopes ended with the invocation; re-establish exactly those (not the
            // transaction or read-protection frames) under the tenant bound at the original binding, never a re-resolved one.
            using var principalLease = new AuthorizationPrincipalLease();
            if (pending.Authorization is { PrincipalChanged: true })
            {
                if (pending.Tenant is not { } tenant)
                {
                    // No tenant to restore, so the hook is skipped and the outcomes stay Skipped.
                    return result;
                }

                try
                {
                    principalLease.Attach(serviceProvider.GetRequiredService<AuthorizationPrincipalScope>()
                        .Restore(pending.Authorization.SelectedPrincipal!, serviceProvider, tenant));
                }
                catch (Exception exception)
                {
                    // Never run a hook under the wrong tenant, and never change the committed outcome. Outcomes stay Skipped.
                    OperationActivity.RecordException(activity, exception);
                    return result;
                }
            }

            contextModifier.SetCurrent(pending.Context);
            await pending.Operations.RunAfterCommit(result);
        }

        return result;
    }

    async Task<CommandResult> ExecuteInvocation(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, PreparedAuthorization? suppliedAuthorization, Activity? activity, StrongBox<(CommandOperationExecution Operations, CommandContext Context, PreparedAuthorization? Authorization, TenantId? Tenant)?> afterCommit, CancellationToken cancellationToken)
    {
        using var execution = CommandValidationExecution.Suspend();
        using var decisionPolicy = CommandDecisionPolicy.Begin(command.GetType(), serviceProvider);
        var correlationId = GetCorrelationId();
        var result = CommandResult.Success(correlationId);
        using var principalLease = new AuthorizationPrincipalLease();
        using var identityLease = new AuthorizationPrincipalLease();
        using var snapshotLease = new AuthorizationPrincipalLease();
        CommandContext? commandContext = default;
        ICommandExecutionScope[]? scopes = default;
        var executionScopesCompleted = false;
        var begunScopeCount = 0;
        CommandOperationExecution? operations = null;
        PreparedAuthorization? preparedAuthorization = null;
        TenantId? principalTenant = null;
        var failureSource = CommandOperationFailureSource.Planning;
        CommandOperationFrame frame;
        try
        {
            frame = CommandOperationBoundary.Enter(command.GetType(), scopeFactory);
        }
        catch (Exception exception) when (exception is InvalidCommandOperation or MissingCommandUnionMetadata)
        {
            OperationActivity.RecordException(activity, exception);
            return CommandResult.FromException(correlationId, exception);
        }

        using var boundary = frame;
        using var invocationScopes = new InvocationScopes(() => commandContext, () => scopes, () => begunScopeCount);
        try
        {
            EnsureDecisionSupport(serviceProvider);
            handlerProviders.TryGetHandlerFor(command, out var commandHandler);
            if (commandHandler is null)
            {
                return CommandResult.MissingHandler(correlationId, command.GetType());
            }

            preparedAuthorization = await PrepareAuthorization(command.GetType(), serviceProvider, suppliedAuthorization, cancellationToken);
            if (!AttachAuthorizedPrincipal(preparedAuthorization, principalLease, serviceProvider, out principalTenant))
            {
                return CommandResult.Unauthorized(correlationId);
            }

            identityLease.Attach(EnterCallerIdentity(serviceProvider, preparedAuthorization, false));
            AuthorizationExecutionScopes.MarkWorkStarted(serviceProvider);
            OperationActivity.AddResolvedTenant(activity, serviceProvider);

            commandContext = CreateContext(command, serviceProvider, correlationId, allowedSeverity, preparedAuthorization, cancellationToken);
            contextModifier.SetCurrent(commandContext);

            // Materialized once so Begin and Complete are guaranteed to act on the same scope instances, and resolved
            // from the command's own scope rather than the provider that constructed this singleton, so an execution
            // scope depending on a scoped service is created in the scope the command runs in instead of the root.
            scopes = [.. DiscoveredInstances.ResolvedFrom(serviceProvider, executionScopes)];
            if (scopes.Any(scope => scope is ICommandOperationExecutionScope { IsCommitParticipant: true }))
            {
                AuthorizationCommandIdentity.MarkTransactional();
            }

            if (frame.MayParticipate)
            {
                frame.Validate(scopes);
            }

            foreach (var executionScope in scopes)
            {
                begunScopeCount++;
                executionScope.Begin(commandContext);
            }

            foreach (var executionScope in scopes.OfType<IAsyncCommandExecutionScope>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                await executionScope.BeginAsync(commandContext);
                cancellationToken.ThrowIfCancellationRequested();
            }

            var snapshot = OperationSnapshot.Begin(serviceProvider, () => commandContext.AuthorizedPrincipalSnapshot);
            snapshotLease.Attach(snapshot);
            result = await commandFilters.OnExecution(commandContext);
            if (snapshot.MembershipDenied)
            {
                return await CompleteExecutionScopes(CommandResult.Unauthorized(correlationId));
            }

            result = FilterValidationResults(result, commandContext);
            if (!result.IsSuccess)
            {
                return await CompleteExecutionScopes(result);
            }

            if (preparedAuthorization is null && commandContext.AuthorizedPrincipal is not null)
            {
                // Dynamically supplied scheme metadata was not visible before execution scopes began.
                throw new InvalidAuthorizationConfiguration($"Command '{command.GetType()}' selected an authentication scheme after execution scopes began.");
            }

            if (ApprovalGate.RequiresApproval(command.GetType()))
            {
                if (!HasCurrentAuthorizationVerdict())
                {
                    return await CompleteExecutionScopes(CommandResult.AuthorizationConfigurationFailure(correlationId));
                }

                if (snapshot.MembershipDenied)
                {
                    return await CompleteExecutionScopes(CommandResult.Unauthorized(correlationId));
                }

                // Approval can begin only after authorization, and never reaches argument resolution or the handler.
                var approval = await ApprovalGate.ForExecution(commandContext, serviceProvider);
                if (approval is not null)
                {
                    return await CompleteExecutionScopes(approval);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var resolution = await argumentResolver.Resolve(commandHandler, commandContext, serviceProvider, commandContext.AllowedSeverity);

            // Generated values run validators that can swallow the snapshot denial; reject before any such failure is reported.
            if (snapshot.MembershipDenied)
            {
                return await CompleteExecutionScopes(CommandResult.Unauthorized(correlationId));
            }

            result.MergeWith(resolution.ControlResult);
            result = FilterValidationResults(result, commandContext);
            if (!result.IsSuccess)
            {
                return await CompleteExecutionScopes(result);
            }

            commandContext = commandContext with { Dependencies = resolution.Arguments };

            cancellationToken.ThrowIfCancellationRequested();

            // A custom attribute evaluator can declare a policy without a recognized Authorize attribute, so
            // preparation may not have run. An omitted or replaced authorization filter must not turn that into
            // permission to invoke the handler. Re-resolve even after a successful no-policy filter: a custom
            // evaluator can change requirements on the same target between the filter and invocation. A cached
            // no-policy marker would hide that change. This repeats declaration lookup, not policy evaluation.
            if (!HasCurrentAuthorizationVerdict())
            {
                return await CompleteExecutionScopes(CommandResult.AuthorizationConfigurationFailure(correlationId));
            }

            bool HasCurrentAuthorizationVerdict()
            {
                var currentDeclaration = (serviceProvider.GetService<AuthorizationDeclarations>() ??
                    throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.")).For(command.GetType());
                var missingVerdict = commandContext.AuthorizedExecution is null &&
                    (preparedAuthorization?.Declaration.RequiresAsynchronousEvaluation == true ||
                     currentDeclaration.RequiresAsynchronousEvaluation);
                return !missingVerdict &&
                    (commandContext.AuthorizedExecution is not { } verdict ||
                     verdict.IsCurrent(command.GetType(), serviceProvider.GetRequiredService<ICurrentPrincipalAccessor>(), currentDeclaration));
            }

            // Read again: a context values provider or modifier can have resolved the tenant since the read above.
            OperationActivity.AddResolvedTenant(activity, serviceProvider);

            // The single choke point: a denied snapshot never reaches the handler.
            if (snapshot.MembershipDenied)
            {
                return await CompleteExecutionScopes(CommandResult.Unauthorized(correlationId));
            }

            var response = await Handle(commandHandler, commandContext);

            // Validate the entire graph before handlers run, including unions in later tuple elements.
            var values = CommandOperationExecution.Flatten(response).ToArray();
            if (values.Any(value => CommandOperationBoundary.IsBareCollection(value.GetType())))
            {
                throw new InvalidCommandOperation("Use CommandOperations instead of returning an ordinary collection of operation declarations.");
            }

            if (values.Any(value => value is ICommandOperation or CommandOperations))
            {
                if (!frame.MayParticipate)
                {
                    throw new InvalidCommandOperation("Declare operation return types explicitly using ICommandOperation, a concrete operation, or CommandOperations. Object-erased operations are unsupported.");
                }

                frame.Validate(scopes);
                var operationDeclarations = values.SelectMany(value => value switch
                {
                    ICommandOperation operation => [operation],
                    CommandOperations batch => batch,
                    _ => []
                });
                operations = new CommandOperationExecution(operationDeclarations, serviceProvider, frame);
                failureSource = CommandOperationFailureSource.ResponseHandling;
                var processed = await ProcessOperationResponse(values, commandContext, correlationId, result);
                commandContext = processed.CommandContext;
                result = FilterValidationResults(processed.Result, commandContext);
                operations.CaptureFailure(result, failureSource);
                if (result.IsSuccess)
                {
                    var disposition = CommandOperationExecution.Disposition(scopes, commandContext);
                    if (disposition is not (CommandCommitDisposition.NoCommit or CommandCommitDisposition.NotCommitted))
                    {
                        throw new InvalidCommandOperation("Operations cannot start after an early, unknown, or mixed business commit.");
                    }

                    failureSource = CommandOperationFailureSource.Execution;
                    await operations.Execute(cancellationToken);
                }
            }
            else if (response is not null)
            {
                var processedResult = await ProcessResponseValue(response, commandContext, correlationId, result);
                commandContext = processedResult.CommandContext;
                result = processedResult.Result;
            }
        }
        catch (InvalidAuthorizationConfiguration ex)
        {
            OperationActivity.RecordException(activity, ex);
            serviceProvider.GetService<ILogger<CommandPipeline>>()?.AuthorizationConfigurationFailed(ex);
            result.MergeWith(CommandResult.AuthorizationConfigurationFailure(correlationId));
            operations?.CaptureFailure(result, failureSource);
        }
        catch (Exception ex)
        {
            OperationActivity.RecordException(activity, ex);
            result.MergeWith(MapException(correlationId, commandContext, ex));
            operations?.CaptureFailure(result, ex is OperationCanceledException ? CommandOperationFailureSource.Cancellation : failureSource);
        }

        return await CompleteExecutionScopes(result);

        Task<CommandResult> CompleteExecutionScopes(CommandResult commandResult)
        {
            if (commandContext is null || scopes is null || executionScopesCompleted)
            {
                return Task.FromResult(commandResult);
            }

            executionScopesCompleted = true;
            if (operations is { HasAfterCommit: true })
            {
                afterCommit.Value = (operations, commandContext, preparedAuthorization, principalTenant);
            }

            operations?.CaptureFailure(commandResult, failureSource);
            return CompleteScopes(commandContext, scopes, frame.MayParticipate ? begunScopeCount : scopes.Length, operations, commandResult, activity);
        }
    }

    async Task<CommandResult> CompleteScopes(CommandContext context, ICommandExecutionScope[] scopes, int count, CommandOperationExecution? operations, CommandResult result, Activity? activity)
    {
        // Scopes nest: the last scope begun is the first completed, like using-blocks. Every scope completes
        // exactly once and in isolation — a failure completing one scope must never prevent the remaining
        // scopes from completing — and a failure becomes an exception outcome on the result rather than a
        // raw exception to the caller.
        for (var index = count - 1; index >= 0; index--)
        {
            operations?.RestoreFailure(result);
            try
            {
                await scopes[index].Complete(context, result);
            }
            catch (Exception ex)
            {
                OperationActivity.RecordException(activity, ex);
                result.MergeWith(CommandResult.FromException(context.CorrelationId, ex));
            }

            operations?.CaptureFailure(result, CommandOperationFailureSource.ScopeCompletion);
        }

        if (operations is not null)
        {
            await RecoverOperations(context, scopes, operations, result, activity);
        }

        // A response describes what the command produced, and it is bound onto the result as soon as the handler
        // returns it - before the scopes above complete, and therefore before a transaction has committed. Once
        // every scope has had its say, a command that did not succeed produced nothing the caller may act on, so
        // the response is taken back rather than serialized into an error response body.
        if (!result.IsSuccess)
        {
            result.ClearResponse();
        }

        return result;
    }

    async ValueTask RecoverOperations(CommandContext context, ICommandExecutionScope[] scopes, CommandOperationExecution operations, CommandResult result, Activity? activity)
    {
        var disposition = CommandCommitDisposition.Unknown;
        try
        {
            disposition = CommandOperationExecution.Disposition(scopes, context);
        }
        catch (Exception exception)
        {
            OperationActivity.RecordException(activity, exception);
            result.MergeWith(CommandResult.FromException(context.CorrelationId, exception));
            operations.CaptureFailure(result, CommandOperationFailureSource.ScopeCompletion);
        }

        await operations.Recover(result, disposition);
    }

    /// <summary>
    /// Runs the handler, in a handle span when anything listens.
    /// </summary>
    /// <param name="handler">The <see cref="ICommandHandler"/> to run.</param>
    /// <param name="context">The <see cref="CommandContext"/> to run it with.</param>
    /// <returns>The value the handler returned.</returns>
    /// <remarks>
    /// The span is started inside the async method, never here. A span started in a synchronous caller becomes
    /// Activity.Current on the caller's execution context, and the async method stopping it only restores its own
    /// context, so the stopped span would stay current for every span the pipeline starts afterwards.
    /// </remarks>
    ValueTask<object?> Handle(ICommandHandler handler, CommandContext context) =>
        activitySource.ActualSource.HasListeners() ? HandleTraced(handler, context) : handler.Handle(context);

    async ValueTask<object?> HandleTraced(ICommandHandler handler, CommandContext context)
    {
        using var activity = OperationActivity.StartCommandChild(activitySource.ActualSource, WellKnownTelemetryNames.CommandHandleSpan, context.Type);
        try
        {
            return await handler.Handle(context);
        }
        catch (Exception ex)
        {
            OperationActivity.RecordFailure(activity, ex, context.CancellationToken);
            throw;
        }
    }

    async Task<CommandResult> ValidateCore(object command, IServiceProvider serviceProvider, ValidationResultSeverity? allowedSeverity, PreparedAuthorization? suppliedAuthorization, Activity? activity, CancellationToken cancellationToken)
    {
        using var decisionPolicy = CommandDecisionPolicy.Begin(command.GetType(), serviceProvider);
        using var validation = CommandValidationExecution.Begin(command.GetType());
        var correlationId = GetCorrelationId();
        var result = CommandResult.Success(correlationId);
        using var principalLease = new AuthorizationPrincipalLease();
        try
        {
            EnsureDecisionSupport(serviceProvider);
            handlerProviders.TryGetHandlerFor(command, out var commandHandler);
            if (commandHandler is null)
            {
                return CommandResult.MissingHandler(correlationId, command.GetType());
            }

            var preparedAuthorization = await PrepareAuthorization(command.GetType(), serviceProvider, suppliedAuthorization, cancellationToken);
            if (!AttachAuthorizedPrincipal(preparedAuthorization, principalLease, serviceProvider, out _))
            {
                return CommandResult.Unauthorized(correlationId);
            }

            using var identityGuard = EnterCallerIdentity(serviceProvider, preparedAuthorization, true);
            AuthorizationExecutionScopes.MarkWorkStarted(serviceProvider);
            OperationActivity.AddResolvedTenant(activity, serviceProvider);
            var commandContext = CreateContext(command, serviceProvider, correlationId, allowedSeverity, preparedAuthorization, cancellationToken);
            contextModifier.SetCurrent(commandContext);

            // Run only filters (authorization and validation), skip handler execution and argument resolution
            using var snapshot = OperationSnapshot.Begin(serviceProvider, () => commandContext.AuthorizedPrincipalSnapshot);
            result = await commandFilters.OnExecution(commandContext);
            if (snapshot.MembershipDenied)
            {
                return CommandResult.Unauthorized(correlationId);
            }

            result = FilterValidationResults(result, commandContext);
            if (result.IsSuccess && ApprovalGate.ForValidation(commandContext, serviceProvider) is { } refusal)
            {
                result = refusal;
            }
        }
        catch (InvalidAuthorizationConfiguration ex)
        {
            OperationActivity.RecordException(activity, ex);
            serviceProvider.GetService<ILogger<CommandPipeline>>()?.AuthorizationConfigurationFailed(ex);
            result.MergeWith(CommandResult.AuthorizationConfigurationFailure(correlationId));
        }
        catch (Exception ex)
        {
            OperationActivity.RecordException(activity, ex);
            result.MergeWith(CommandResult.FromException(correlationId, ex));
        }

        return result;
    }

    CommandContext CreateContext(object command, IServiceProvider services, CorrelationId correlationId, ValidationResultSeverity? allowedSeverity, PreparedAuthorization? prepared, CancellationToken cancellationToken)
    {
        var severityPolicy = CommandValidationResults.ForCommand(command.GetType(), allowedSeverity);
        return new(
            correlationId,
            command.GetType(),
            command,
            [],
            BuildContextValues(command, services, prepared),
            severityPolicy.AllowedSeverity,
            ServiceProvider: services,
            CancellationToken: cancellationToken)
        {
            PreparedAuthorization = prepared,
            BlockUnknownValidationSeverity = severityPolicy.BlockUnknown,
            ReceivedAt = OperationContextScope.Current ?? default
        };
    }

    IDisposable EnterCallerIdentity(IServiceProvider services, PreparedAuthorization? prepared, bool forValidation)
    {
        var principal = prepared is { PrincipalChanged: true } changed ? changed.SelectedPrincipal : services.GetService<ICurrentPrincipalAccessor>()?.Current;
        var provenance = prepared?.PrincipalChanged == true ? CommandCallerProvenance.SchemeSelected : CommandCallerProvenance.Ambient;
        return forValidation
            ? AuthorizationCommandIdentity.EnterForValidation(principal, scopeFactory, provenance)
            : AuthorizationCommandIdentity.Enter(principal, scopeFactory, provenance);
    }

    CommandContextValues BuildContextValues(object command, IServiceProvider services, PreparedAuthorization? prepared)
    {
        var principalChanged = prepared?.PrincipalChanged == true;
        var builder = principalChanged
            ? services.GetRequiredService<ICommandContextValuesBuilder>()
            : services.GetService<ICommandContextValuesBuilder>() ?? contextValuesBuilder;

        if (builder is IScopedCommandContextValuesBuilder scoped)
        {
            return scoped.Build(command, services);
        }

        if (principalChanged)
        {
            throw new InvalidAuthorizationConfiguration("Scheme-selected commands require a scope-aware context values builder.");
        }

        return builder.Build(command);
    }

    async Task<(CommandContext CommandContext, CommandResult Result)> ProcessOperationResponse(
        object[] values,
        CommandContext commandContext,
        CorrelationId correlationId,
        CommandResult result)
    {
        var ordinary = values.Where(value => value is not ICommandOperation and not CommandOperations).ToArray();
        foreach (var value in ordinary)
        {
            valueHandlers.UpdateContext(commandContext, value);
        }

        object? response = null;
        foreach (var value in ordinary.Where(value => !IsOperationControl(value)))
        {
            if (!valueHandlers.CanHandle(commandContext, value))
            {
                if (response is not null)
                {
                    throw new MultipleUnhandledTupleValues([response, value]);
                }

                response = value;
                commandContext = commandContext with { Response = value };
            }
        }

        if (response is not null)
        {
            var withResponse = CreateCommandResultWithResponse(correlationId, response);
            withResponse.MergeWith(result);
            result = withResponse;
        }

        // Control values always precede events/other handlers, regardless of tuple order. Operations are exclusively
        // owned here, so even a broad custom response handler never sees or executes an operation declaration.
        foreach (var value in ordinary.Where(IsOperationControl))
        {
            if (value is CommandResult control)
            {
                result.MergeWith(control);
            }
            else
            {
                result.MergeWith(await valueHandlers.Handle(commandContext, value));
            }
        }

        result = FilterValidationResults(result, commandContext);
        if (result.IsSuccess)
        {
            foreach (var value in ordinary.Where(value => !IsOperationControl(value) && !ReferenceEquals(value, response)))
            {
                result.MergeWith(await valueHandlers.Handle(commandContext, value));
                if (!result.IsSuccess)
                {
                    break;
                }
            }
        }

        return (commandContext, result);
    }

    bool IsOperationControl(object value) => value is CommandResult or ValidationResult or AuthorizationResult or IEnumerable<ValidationResult>;

    object UnwrapValue(object value)
    {
        return value switch
        {
#if NET11_0_OR_GREATER
            IUnion union => UnwrapValue(CommandUnionValue.Active(union)),
#endif
            IMonadValue monad => UnwrapValue(monad.Value!),
            IOneOf oneOf => UnwrapValue(oneOf.Value),
            _ => value
        };
    }

    bool CanHandleValue(object value, CommandContext commandContext)
    {
        return value switch
        {
#if NET11_0_OR_GREATER
            IUnion union => CanHandleValue(CommandUnionValue.Active(union), commandContext),
#endif
            IMonadValue monad => RouteWrapper(monad, monad.Value!, commandContext) != WrapperRoute.Unhandled,
            IOneOf oneOf => RouteWrapper(oneOf, oneOf.Value, commandContext) != WrapperRoute.Unhandled,
            ITuple tuple => CanHandleTuple(tuple, commandContext),
            _ => valueHandlers.CanHandle(commandContext, value)
        };
    }

    /// <summary>
    /// The single routing decision for classification and dispatch. The wrapper's active value is probed once,
    /// then the wrapper itself at most once, so classification is linear in the nesting depth.
    /// </summary>
    /// <param name="wrapper">The <c>Result</c>, <c>Option</c>, <c>Catch</c> or <c>OneOf</c> wrapper.</param>
    /// <param name="inner">The wrapper's active value.</param>
    /// <param name="commandContext">The command context.</param>
    /// <returns>Where the wrapper goes: its active value, the wrapper itself, or nowhere.</returns>
    WrapperRoute RouteWrapper(object wrapper, object inner, CommandContext commandContext)
    {
        if (CanHandleValue(inner, commandContext))
        {
            return WrapperRoute.Inner;
        }

        return valueHandlers.CanHandle(commandContext, wrapper) ? WrapperRoute.Wrapper : WrapperRoute.Unhandled;
    }

    bool CanHandleTuple(ITuple tuple, CommandContext commandContext)
    {
        for (var i = 0; i < tuple.Length; i++)
        {
            var element = tuple[i];
            if (element is null)
            {
                continue;
            }

            if (!CanHandleValue(element, commandContext))
            {
                return false;
            }
        }

        return true;
    }

    async Task<(CommandContext CommandContext, CommandResult Result)> ProcessResponseValue(
        object response,
        CommandContext commandContext,
        CorrelationId correlationId,
        CommandResult result)
    {
        return response switch
        {
            ITuple tuple => await ProcessTupleResponse(tuple, commandContext, correlationId, result),
#if NET11_0_OR_GREATER
            IUnion union => await ProcessResponseValue(CommandUnionValue.Active(union), commandContext, correlationId, result),
#endif
            IMonadValue monad => await ProcessResponseValue(monad.Value!, commandContext, correlationId, result),
            IOneOf oneOf => await ProcessResponseValue(oneOf.Value, commandContext, correlationId, result),
            _ => await ProcessSimpleResponse(response, commandContext, correlationId, result)
        };
    }

    async Task<(CommandContext CommandContext, CommandResult Result)> ProcessTupleResponse(
        ITuple tuple,
        CommandContext commandContext,
        CorrelationId correlationId,
        CommandResult result)
    {
        var values = ExtractValuesFromTupleInOrder(tuple).ToList();

        foreach (var value in values)
        {
            valueHandlers.UpdateContext(commandContext, value);
        }

        // First pass: identify and set the response value
        // Handlers may check commandContext.Response, so we need to set it before checking possibility to handle
        var valuesToProcess = new List<(object Value, CommandContext Context)>();
        int responseIndex;
        (commandContext, result, responseIndex) = IdentifyTupleResponse(values, commandContext, correlationId, result);

        // Second pass: now that response is set, check which values can be handled
        // Some handlers may depend on commandContext.Response being set
        var insertAt = -1;
        for (var i = 0; i < values.Count; i++)
        {
            var value = values[i];
            if (CanHandleValue(value, commandContext))
            {
                RefuseDispatchedTupleContextUpdates(value, commandContext);
                valuesToProcess.Add((value, commandContext));
            }
            else if (i == responseIndex)
            {
                insertAt = valuesToProcess.Count;
            }
        }

        // Expand only after the recheck, so a wrapper accepted only there is still dispatched without expansion.
        if (insertAt >= 0 && ExpandSelectedTuple(values[responseIndex], commandContext, correlationId) is { } expansion)
        {
            valuesToProcess.InsertRange(insertAt, expansion.Handled.Select(value => (value, expansion.Context)));
            commandContext = expansion.Context;
            result = expansion.Result;
        }

        // Third pass: handle all values under the final context of the tuple they came from.
        foreach (var (value, context) in valuesToProcess)
        {
            result.MergeWith(await HandleValue(value, context));
        }

        return (commandContext, result);
    }

    (CommandContext CommandContext, CommandResult Result, int ResponseIndex) IdentifyTupleResponse(List<object> values, CommandContext commandContext, CorrelationId correlationId, CommandResult result)
    {
        object? responseValue = null;
        var responseIndex = -1;
        for (var i = 0; i < values.Count; i++)
        {
            var value = values[i];

            // Check if this value should be the response (non-handled value)
            // We need to check this WITHOUT the response being set yet
            if (CanHandleValue(value, commandContext))
            {
                continue;
            }

            var unwrappedValue = UnwrapValue(value);
            if (responseValue is not null)
            {
                // Multiple unhandled values - can't determine which should be the response
                throw new MultipleUnhandledTupleValues([responseValue, unwrappedValue]);
            }

            responseValue = unwrappedValue;
            responseIndex = i;
            commandContext = commandContext with { Response = unwrappedValue };
            result = CreateCommandResultWithResponse(correlationId, unwrappedValue);
        }

        return (commandContext, result, responseIndex);
    }

    IEnumerable<object> ExtractValuesFromTupleInOrder(ITuple tuple)
    {
        for (var i = 0; i < tuple.Length; i++)
        {
            if (tuple[i] is not null)
            {
                yield return tuple[i]!;
            }
        }
    }

    /// <summary>
    /// Finds the values to dispatch inside a wrapper that no handler accepts and whose active value is a value tuple.
    /// </summary>
    /// <param name="wrapper">The unaccepted wrapper element that became the response.</param>
    /// <param name="commandContext">The final command context, whose response is the wrapper's active value.</param>
    /// <param name="correlationId">The correlation id of the command.</param>
    /// <returns>The handled values, their final context and the command result; null when the shape stays as it is.</returns>
    /// <exception cref="MultipleUnhandledTupleValues">The selected tuple holds handled values and more than one unhandled value.</exception>
    /// <exception cref="ContextUpdateInSelectedTuple">A handled value would update the command context.</exception>
    (List<object> Handled, CommandContext Context, CommandResult Result)? ExpandSelectedTuple(object wrapper, CommandContext commandContext, CorrelationId correlationId)
    {
        if (!IsWrapper(wrapper) || !IsValueTuple(commandContext.Response))
        {
            return null;
        }

        var (candidates, unhandled, hasHandled) = ClassifySelectedTuple((ITuple)commandContext.Response!, commandContext with { Response = null });
        if (!hasHandled || unhandled.Count == 0)
        {
            return null;
        }

        if (unhandled.Count > 1)
        {
            throw new MultipleUnhandledTupleValues([unhandled[0], unhandled[1]]);
        }

        // As with the outer tuple, recheck every candidate once the response is known.
        var context = commandContext with { Response = unhandled[0] };
        var handled = candidates.Where(value => CanHandleValue(value, context)).ToList();
        RefuseSelectedTupleContextUpdates(handled, context);

        return (handled, context, CreateCommandResultWithResponse(correlationId, unhandled[0]));
    }

    (List<object> Candidates, List<object> Unhandled, bool HasHandled) ClassifySelectedTuple(ITuple tuple, CommandContext probe)
    {
        var candidates = new List<object>();
        var unhandled = new List<object>();
        var hasHandled = false;
        foreach (var value in ExtractValuesFromTupleInOrder(tuple))
        {
            if (CanHandleValue(value, probe))
            {
                candidates.Add(value);
                hasHandled = true;
                continue;
            }

            var active = UnwrapValue(value);
            if (IsWrapper(value) && IsValueTuple(active) &&
                ClassifySelectedTuple((ITuple)active, probe) is { HasHandled: true } inner)
            {
                candidates.AddRange(inner.Candidates);
                unhandled.AddRange(inner.Unhandled);
                hasHandled = true;
                probe = probe with { Response = inner.Unhandled.LastOrDefault() ?? probe.Response };
                continue;
            }

            candidates.Add(value);
            unhandled.Add(active);
            probe = probe with { Response = active };
        }

        return (candidates, unhandled, hasHandled);
    }

    void RefuseDispatchedTupleContextUpdates(object value, CommandContext context)
    {
        // Preflight fully handled selections before any tuple handler can perform a side effect.
        if (IsWrapper(value) && GetDispatchedTuple(value, context) is { } selectedTuple)
        {
            RefuseSelectedTupleContextUpdates(ExtractValuesFromTupleInOrder(selectedTuple), context);
        }
    }

    ITuple? GetDispatchedTuple(object value, CommandContext commandContext) => value switch
    {
        ITuple tuple => tuple,
#if NET11_0_OR_GREATER
        IUnion union => GetDispatchedTuple(CommandUnionValue.Active(union), commandContext),
#endif
        IMonadValue monad when RouteWrapper(monad, monad.Value!, commandContext) == WrapperRoute.Inner => GetDispatchedTuple(monad.Value!, commandContext),
        IOneOf oneOf when RouteWrapper(oneOf, oneOf.Value, commandContext) == WrapperRoute.Inner => GetDispatchedTuple(oneOf.Value, commandContext),
        _ => null
    };

    void RefuseSelectedTupleContextUpdates(IEnumerable<object> values, CommandContext context)
    {
        var probeValues = new CommandContextValues();
        probeValues.Merge(context.Values);
        var probe = context with { Values = probeValues };
        foreach (var value in values)
        {
            RefuseSelectedTupleContextUpdates(value, probe, context.Values);
        }
    }

    void RefuseSelectedTupleContextUpdates(object value, CommandContext probe, CommandContextValues originalValues)
    {
        valueHandlers.UpdateContext(probe, value);
        if (!ContextValuesMatch(probe.Values, originalValues))
        {
            throw new ContextUpdateInSelectedTuple(value.GetType());
        }

        switch (value)
        {
            case ITuple tuple:
                foreach (var element in ExtractValuesFromTupleInOrder(tuple))
                {
                    RefuseSelectedTupleContextUpdates(element, probe, originalValues);
                }

                break;
#if NET11_0_OR_GREATER
            case IUnion union:
                RefuseSelectedTupleContextUpdates(CommandUnionValue.Active(union), probe, originalValues);
                break;
#endif
            case IMonadValue monad when RouteWrapper(monad, monad.Value!, probe) == WrapperRoute.Inner:
                RefuseSelectedTupleContextUpdates(monad.Value!, probe, originalValues);
                break;
            case IOneOf oneOf when RouteWrapper(oneOf, oneOf.Value, probe) == WrapperRoute.Inner:
                RefuseSelectedTupleContextUpdates(oneOf.Value, probe, originalValues);
                break;
        }
    }

    async Task<(CommandContext CommandContext, CommandResult Result)> ProcessSimpleResponse(
        object response,
        CommandContext commandContext,
        CorrelationId correlationId,
        CommandResult result)
    {
        if (valueHandlers.CanHandle(commandContext, response))
        {
            result.MergeWith(await valueHandlers.Handle(commandContext, response));
        }
        else
        {
            commandContext = commandContext with { Response = response };
            result = CreateCommandResultWithResponse(correlationId, response);
        }

        return (commandContext, result);
    }

    async Task<CommandResult> HandleValue(object value, CommandContext commandContext)
    {
        return value switch
        {
            ITuple tuple => await HandleTuple(tuple, commandContext),
#if NET11_0_OR_GREATER
            IUnion union => await HandleValue(CommandUnionValue.Active(union), commandContext),
#endif
            IMonadValue monad => RouteWrapper(monad, monad.Value!, commandContext) == WrapperRoute.Wrapper
                ? await valueHandlers.Handle(commandContext, monad)
                : await HandleValue(monad.Value!, commandContext),
            IOneOf oneOf => RouteWrapper(oneOf, oneOf.Value, commandContext) == WrapperRoute.Wrapper
                ? await valueHandlers.Handle(commandContext, oneOf)
                : await HandleValue(oneOf.Value, commandContext),
            _ => await valueHandlers.Handle(commandContext, value)
        };
    }

    async Task<CommandResult> HandleTuple(ITuple tuple, CommandContext commandContext)
    {
        var result = CommandResult.Success(commandContext.CorrelationId);

        for (var i = 0; i < tuple.Length; i++)
        {
            var element = tuple[i];
            if (element is null)
            {
                continue;
            }

            result.MergeWith(await HandleValue(element, commandContext));
        }

        return result;
    }

    CorrelationId GetCorrelationId()
    {
        var correlationId = correlationIdAccessor.Current;
        if (correlationId == CorrelationId.NotSet)
        {
            correlationId = CorrelationId.New();
        }

        return correlationId;
    }

    /// <summary>
    /// Filters validation results based on the allowed severity level.
    /// </summary>
    /// <param name="result">The command result to filter. This method modifies the ValidationResults property.</param>
    /// <param name="context">The command context with the effective severity threshold.</param>
    /// <returns>The modified command result.</returns>
    /// <remarks>
    /// Without a policy or caller threshold, only errors block execution. An explicit threshold keeps results
    /// above it. Commands with a declared policy also keep Unknown results and cannot be loosened by the caller.
    /// </remarks>
    CommandResult FilterValidationResults(CommandResult result, CommandContext context)
    {
        result.ValidationResults = [.. CommandValidationResults.Blocking(result.ValidationResults, context.AllowedSeverity, context.BlockUnknownValidationSeverity)];
        return result;
    }

    CommandResult CreateCommandResultWithResponse(CorrelationId correlationId, object response)
    {
        if (CommandResultFactories.TryCreate(correlationId, response, out var result))
        {
            return result;
        }

        // Responses without a generated factory, such as a subtype of the declared response type, are wrapped through
        // reflection. That works under the JIT whatever the dynamic code settings say (an app built with PublishAot runs
        // under the JIT from dotnet run or a test host); only ahead-of-time compiled code cannot create the type.
        return CommandResultFactories.CreateWithoutFactory(correlationId, response, CommandResultFactories.CreateThroughReflection);
    }

    sealed class InvocationScopes(Func<CommandContext?> context, Func<ICommandExecutionScope[]?> scopes, Func<int> count) : IDisposable
    {
        public void Dispose()
        {
            if (context() is { } current && scopes() is { } begun)
            {
                End(current, begun, count() - 1);
            }
        }

        static void End(CommandContext current, ICommandExecutionScope[] begun, int index)
        {
            if (index < 0)
            {
                return;
            }
            try
            {
                (begun[index] as ICommandInvocationExecutionScope)?.End(current);
            }
            finally
            {
                // Even a faulty cleanup cannot leave another scope's invocation resources alive.
                End(current, begun, index - 1);
            }
        }
    }
}
