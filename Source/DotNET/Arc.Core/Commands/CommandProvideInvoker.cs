// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.DependencyInjection;
using Cratis.Arc.Observability;
using Cratis.DependencyInjection;
using Cratis.Monads;
using Cratis.Tasks;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using OneOf;

namespace Cratis.Arc.Commands;

/// <summary>
/// Represents an implementation of <see cref="ICommandProvideInvoker"/>.
/// </summary>
[Singleton]
public class CommandProvideInvoker : ICommandProvideInvoker
{
    readonly ConcurrentDictionary<Type, MethodInfo?> _provideMethodsByCommandType = new();
    readonly ActivitySource? _activitySource;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandProvideInvoker"/> class, without tracing.
    /// </summary>
    public CommandProvideInvoker()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandProvideInvoker"/> class.
    /// </summary>
    /// <param name="activitySource">The <see cref="IActivitySource{T}"/> to trace <c>Provide()</c> on.</param>
    public CommandProvideInvoker(IActivitySource<CommandProvideInvoker> activitySource)
    {
        _activitySource = activitySource.ActualSource;
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<object>> Invoke(CommandContext context, IServiceProvider serviceProvider)
    {
        var provideMethod = _provideMethodsByCommandType.GetOrAdd(context.Type, type => type.GetProvideMethod());
        if (provideMethod is null)
        {
            return [];
        }

        using var activity = _activitySource is null
            ? null
            : OperationActivity.StartCommandChild(_activitySource, WellKnownTelemetryNames.CommandProvideSpan, context.Type);
        try
        {
            var arguments = await ResolveArguments(context, provideMethod, serviceProvider);
            using var body = serviceProvider.GetService<ICommandProtectedDecisionSupport>()?.BeginMethodBody(provideMethod);
            var invocationResult = Invoke(provideMethod, context.Command, arguments);
            var (_, value) = await AwaitableHelpers.AwaitIfNeeded(invocationResult);
            return Flatten(value);
        }
        catch (Exception ex)
        {
            OperationActivity.RecordFailure(activity, ex, context.CancellationToken);
            throw;
        }
    }

    static async ValueTask<object?[]?> ResolveArguments(CommandContext context, MethodInfo provideMethod, IServiceProvider serviceProvider)
    {
        var parameters = provideMethod.GetParameters();
        if (parameters.Length == 0)
        {
            return null;
        }

        using var batch = ParameterDependencyBatch.Begin(serviceProvider, parameters);
        foreach (var parameter in batch.Parameters)
        {
            batch.Set(parameter, await ResolveArgument(context, serviceProvider, parameter));
        }
        return batch.Arguments;
    }

    static async ValueTask<object?> ResolveArgument(CommandContext context, IServiceProvider serviceProvider, ParameterInfo parameter) =>
        parameter.ParameterType == typeof(CancellationToken)
            ? context.CancellationToken
            : await ParameterDependencyResolver.ResolveAsync(
                serviceProvider,
                parameter,
                _ => new CannotResolveCommandDependency(parameter));

    static object? Invoke(MethodInfo provideMethod, object command, object?[]? arguments)
    {
        try
        {
            return provideMethod.Invoke(command, arguments);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    static List<object> Flatten(object? value)
    {
        value = Unwrap(value);
        if (value is null)
        {
            return [];
        }

        if (value is ITuple tuple)
        {
            var values = new List<object>(tuple.Length);
            for (var i = 0; i < tuple.Length; i++)
            {
                if (Unwrap(tuple[i]) is { } element)
                {
                    values.Add(element);
                }
            }

            return values;
        }

        return [value];
    }

    static object? Unwrap(object? value) => value switch
    {
        IMonadValue monad => Unwrap(monad.Value),
        IOneOf oneOf => Unwrap(oneOf.Value),
        _ => value
    };
}
