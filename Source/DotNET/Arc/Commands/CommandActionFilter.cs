// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.DependencyInjection;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Identity.Approvals;
using Cratis.Arc.Slices;
using Cratis.Arc.Validation;
using Cratis.Traces;
using Cratis.Types;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Arc.Commands;

/// <summary>
/// Represents a <see cref="IAsyncActionFilter"/> for providing a proper <see cref="CommandResult{T}"/> for post actions.
/// </summary>
/// <param name="contextModifier">The <see cref="ICommandContextModifier"/> to use for setting the current command context.</param>
/// <param name="contextValuesBuilder">The <see cref="ICommandContextValuesBuilder"/> to use for building command context values.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
public class CommandActionFilter(
    ICommandContextModifier contextModifier,
    ICommandContextValuesBuilder contextValuesBuilder,
    IActivitySource<CommandActionFilter> activitySource) : IAsyncActionFilter
{
    /// <inheritdoc/>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (InvolvesApprovalGatedType(context))
        {
            RefuseForApproval(context);
            return;
        }

        if (context.HttpContext.Request.Method != HttpMethod.Post.Method)
        {
            await next();
            return;
        }

        using var receipt = OperationContextScope.BeginIfNotSet(context.HttpContext.RequestServices);
        var commandContext = EstablishCommandContext(context);
        var routeTemplate = context.ActionDescriptor.AttributeRouteInfo?.Template ?? context.ActionDescriptor.DisplayName ?? string.Empty;
        using var span = activitySource.OnCommand(routeTemplate);
        span.Activity?.SetTag(WellKnownTelemetryNames.HttpRoute, routeTemplate);
        if (ShouldExecute(context) && context.IsAspNetResult())
        {
            await next();
            return;
        }

        await ExecuteCommand(context, next, commandContext);
    }

    static bool InvolvesApprovalGatedType(ActionExecutingContext context) =>
        context.ActionDescriptor.Parameters.Any(parameter => RequiresApproval(context, parameter.ParameterType)) ||
        context.ActionArguments.Values.Any(argument => argument is not null && RequiresApproval(context, argument.GetType()));

    static bool RequiresApproval(ActionExecutingContext context, Type type) =>
        ApprovalGate.RequiresApproval(type) ||
        (context.HttpContext.RequestServices?.GetService<IModelMetadataProvider>()?.GetMetadataForType(type).ElementMetadata?.ModelType is { } elementType &&
         ApprovalGate.RequiresApproval(elementType));

    static async Task ExecuteCommand(ActionExecutingContext context, ActionExecutionDelegate next, CommandContext commandContext)
    {
        // An MVC action is not a pipeline decision invocation.
        var shouldExecute = ShouldExecute(context);
        var scopes = ResolveScopes(context, shouldExecute);
        List<ICommandExecutionScope> begunScopes = [];
        ActionExecutedContext? result = null;
        Exception? actionException = null;
        var validationResult = context.ShouldIgnoreValidation()
            ? []
            : context.ModelState.SelectMany(_ => _.Value!.Errors.Select(e => e.ToValidationResult(_.Key))).ToList();
        try
        {
            if (shouldExecute)
            {
                var errorsBefore = context.ModelState.SelectMany(_ => _.Value!.Errors).ToArray();

                try
                {
                    foreach (var scope in scopes)
                    {
                        begunScopes.Add(scope);
                        scope.Begin(commandContext);
                    }
                    foreach (var scope in begunScopes.OfType<IAsyncCommandExecutionScope>()) await scope.BeginAsync(commandContext);
                    result = await next();
                }
                catch (Exception exception)
                {
                    actionException = exception;
                }

                AddAdditionalValidationResultsAfterActionExecute(context, validationResult, errorsBefore);
            }

            var commandResult = CreateResult(context, result, validationResult, actionException);
            await CompleteScopes(commandContext, [.. begunScopes], commandResult);

            var logger = context.HttpContext.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger<CommandActionFilter>()
                ?? NullLogger<CommandActionFilter>.Instance;
            ExceptionResponseMapping.Apply(commandResult, context.HttpContext.RequestServices, logger);
            ExceptionDetailRedactor.Redact(commandResult, ExceptionDetailRedactor.ExposeFor(context.HttpContext.RequestServices), logger);
            PublishResult(context, result, commandResult);
        }
        finally
        {
            EndScopes(commandContext, [.. begunScopes], begunScopes.Count - 1);
        }
    }

    static void PublishResult(ActionExecutingContext context, ActionExecutedContext? executed, CommandResult<object> result)
    {
        // Completion can refuse the command after the action produced a response.
        if (!result.IsSuccess)
        {
            result.Response = null;
        }
        context.HttpContext.Response.SetResponseStatusCode(result);
        var actualResult = new ObjectResult(result);
        if (executed is not null)
        {
            executed.Result = actualResult;
        }
        else
        {
            context.Result = actualResult;
        }
    }

    static bool ShouldExecute(ActionExecutingContext context) =>
        (context.ModelState.IsValid || context.ShouldIgnoreValidation()) && !IsValidationRequest(context);

    static ICommandExecutionScope[] ResolveScopes(ActionExecutingContext context, bool shouldExecute)
    {
        if (!shouldExecute) return [];
        var services = context.HttpContext.RequestServices;
        var discovered = services?.GetService<IInstancesOf<ICommandExecutionScope>>();
        return discovered is null ? [] : [.. DiscoveredInstances.ResolvedFrom(services, discovered)];
    }

    static CommandResult<object> CreateResult(ActionExecutingContext context, ActionExecutedContext? executed, List<ValidationResult> validationResults, Exception? actionException)
    {
        if (UnauthorizedCause.IsCauseOf(actionException ?? executed?.Exception))
        {
            ClearException(executed);
            return new CommandResult<object>
            {
                CorrelationId = context.HttpContext.GetCorrelationId(),
                IsAuthorized = false
            };
        }

        var result = new CommandResult<object>
        {
            CorrelationId = context.HttpContext.GetCorrelationId(),
            ValidationResults = FilterValidationResults(validationResults, context.ShouldTreatWarningsAsErrors(), GetIgnoreWarningsFromRequest(context)),
            Response = (executed?.Result as ObjectResult)?.Value
        };
        if ((actionException ?? executed?.Exception) is { } exception)
        {
            result.ExceptionResponseCandidate = exception is IValidationFailure ? null : new(exception);
            result.ExceptionStackTrace = exception.StackTrace ?? string.Empty;
            result.ExceptionMessages = CollectMessages(exception);
            ClearException(executed);
        }
        return result;
    }

    static void ClearException(ActionExecutedContext? executed)
    {
        if (executed is not null) executed.Exception = null;
    }

    static string[] CollectMessages(Exception? exception)
    {
        var messages = new List<string>();
        while (exception is not null)
        {
            messages.Add(exception.Message);
            exception = exception.InnerException;
        }
        return [.. messages];
    }

    static (object Command, Type CommandType) ResolveCommand(ActionExecutingContext context)
    {
        var bodyParam = context.ActionDescriptor.Parameters
            .FirstOrDefault(p => p.BindingInfo?.BindingSource == BindingSource.Body);

        if (bodyParam is not null && context.ActionArguments.TryGetValue(bodyParam.Name, out var commandObj) && commandObj is not null)
        {
            return (commandObj, commandObj.GetType());
        }

        return (new object(), typeof(object));
    }

    static SliceLocation ResolveSliceLocation(ActionExecutingContext context, Type commandType) =>
        context.ActionDescriptor is ControllerActionDescriptor { ControllerTypeInfo: { } controllerType }
            ? SliceLocation.For(controllerType)
            : SliceLocation.For(commandType);

    static async Task CompleteScopes(CommandContext context, ICommandExecutionScope[] scopes, CommandResult result)
    {
        foreach (var scope in scopes.AsEnumerable().Reverse())
        {
            try
            {
                await scope.Complete(context, result);
            }
            catch (Exception exception)
            {
                result.MergeWith(CommandResult.FromException(context.CorrelationId, exception));
            }
        }
    }

    static void EndScopes(CommandContext context, ICommandExecutionScope[] scopes, int index)
    {
        if (index < 0) return;
        try
        {
            if (scopes[index] is ICommandInvocationExecutionScope scope) scope.End(context);
        }
        finally
        {
            EndScopes(context, scopes, index - 1);
        }
    }

    static bool IsValidationRequest(ActionExecutingContext context) =>
        context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<CommandValidationEndpointMetadata>() is not null ||
        context.ActionDescriptor.EndpointMetadata.OfType<CommandValidationEndpointMetadata>().Any();

    static bool GetIgnoreWarningsFromRequest(ActionExecutingContext context)
    {
        if (context.HttpContext.Request.Headers.TryGetValue("X-Ignore-Warnings", out var value))
        {
            return bool.TryParse(value, out var ignoreWarnings) && ignoreWarnings;
        }
        return false;
    }

    static ValidationResult[] FilterValidationResults(List<ValidationResult> validationResults, bool treatWarningsAsErrors, bool ignoreWarnings)
    {
        if (ignoreWarnings)
        {
            return validationResults.Where(v => v.Severity == ValidationResultSeverity.Error).ToArray();
        }

        if (treatWarningsAsErrors)
        {
            return validationResults.Where(v => v.Severity >= ValidationResultSeverity.Warning).ToArray();
        }

        return validationResults.Where(v => v.Severity == ValidationResultSeverity.Error).ToArray();
    }

    static void AddAdditionalValidationResultsAfterActionExecute(ActionExecutingContext context, List<ValidationResult> validationResult, IEnumerable<ModelError> errorsBefore)
    {
        foreach (var (member, entry) in context.ModelState)
        {
            foreach (var error in entry.Errors.Where(_ => !errorsBefore.Contains(_)))
            {
                validationResult.Add(error.ToValidationResult(member));
            }
        }
    }

    void RefuseForApproval(ActionExecutingContext context)
    {
        using var approvalReceipt = OperationContextScope.BeginIfNotSet(context.HttpContext.RequestServices);
        var approvalContext = EstablishCommandContext(context);
        PublishResult(context, null, new CommandResult<object>
        {
            CorrelationId = approvalContext.CorrelationId,
            IsAuthorized = false,
            AuthorizationFailureReason = ApprovalGate.RefusalReason
        });
    }

    CommandContext EstablishCommandContext(ActionExecutingContext context)
    {
        var (command, commandType) = ResolveCommand(context);

        // The proxy generator places a controller's commands by the controller's namespace, so the slice location follows it.
        var sliceLocation = ResolveSliceLocation(context, commandType);

        var values = contextValuesBuilder.Build(command);
        var commandContext = new CommandContext(
            context.HttpContext.GetCorrelationId(),
            commandType,
            command,
            [],
            values,
            ServiceProvider: context.HttpContext.RequestServices,
            CancellationToken: context.HttpContext.RequestAborted)
        {
            ReceivedAt = OperationContextScope.Current ?? default,
            IsControllerAction = true,
            SliceLocation = sliceLocation
        };

        contextModifier.SetCurrent(commandContext);
        return commandContext;
    }
}
