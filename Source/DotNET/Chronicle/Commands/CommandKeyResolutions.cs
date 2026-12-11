// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Resolves and caches command key resolver results once per unit of work.
/// </summary>
internal static class CommandKeyResolutions
{
    static readonly ConditionalWeakTable<object, ConcurrentDictionary<Type, Lazy<Task<ReadModelKey?>>>> _caches = new();
    static readonly ConcurrentDictionary<Type, (Type Contract, MethodInfo Method)?> _contracts = new();

    /// <summary>
    /// Resolves the key once per unit of work, after checking the captured caller on every call.
    /// </summary>
    /// <param name="context">The command invocation.</param>
    /// <param name="resolverType">The declared resolver type.</param>
    /// <returns>The key, or null when the resolver found none.</returns>
    /// <exception cref="InvalidLookUpBy">The resolver does not resolve keys for the command.</exception>
    /// <exception cref="ReadModelKeyResolutionDenied">The caller is unavailable or the resolver failed.</exception>
    internal static async ValueTask<ReadModelKey?> ResolveAsync(CommandContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type resolverType)
    {
        var method = MethodFor(context.Type, resolverType);
        var logger = context.ServiceProvider?.GetService<ILoggerFactory>()?.CreateLogger(typeof(CommandKeyResolutions).FullName!);
        if (!AuthorizationCommandIdentity.TryGetCaller(context.ServiceProvider?.GetService<ICurrentPrincipalAccessor>()?.Current, out _, out var refusal))
        {
            throw new ReadModelKeyResolutionDenied(refusal);
        }

        var cache = CacheFor(context);
        var task = cache.GetOrAdd(resolverType, static (type, state) => new(() => Invoke(state.Context, type, state.Method, state.Logger)), (Context: context, Method: method, Logger: logger)).Value;
        return await task;
    }

    /// <summary>
    /// Reads an already resolved key without invoking the resolver.
    /// </summary>
    /// <param name="context">The command invocation.</param>
    /// <param name="resolverType">The declared resolver type.</param>
    /// <param name="key">The resolved key, which is null when the resolver found none.</param>
    /// <returns>Whether the key was resolved before this call.</returns>
    /// <exception cref="ReadModelKeyResolutionDenied">The resolution failed.</exception>
    internal static bool TryGetResolved(CommandContext context, Type resolverType, out ReadModelKey? key)
    {
        key = null;
        if (!CacheFor(context).TryGetValue(resolverType, out var lazy) || !lazy.IsValueCreated || !lazy.Value.IsCompleted)
        {
            return false;
        }

        key = lazy.Value.GetAwaiter().GetResult();
        return true;
    }

    static ConcurrentDictionary<Type, Lazy<Task<ReadModelKey?>>> CacheFor(CommandContext context)
    {
        object owner = CommandTransaction.Current is { } unit ? unit : context.Values;
        return _caches.GetValue(owner, _ => new());
    }

    static MethodInfo MethodFor(Type commandType, Type resolverType)
    {
        var contract = _contracts.GetOrAdd(resolverType, ContractOf);
        if (contract is not { } found || !found.Contract.GetGenericArguments()[0].IsAssignableFrom(commandType))
        {
            throw new InvalidLookUpBy(commandType, resolverType, "must implement ICommandKeyResolver<TCommand> for the declaring command");
        }

        return found.Method;
    }

    static (Type Contract, MethodInfo Method)? ContractOf(Type resolverType)
    {
        var contract = resolverType.GetInterfaces().FirstOrDefault(_ => _.IsGenericType && _.GetGenericTypeDefinition() == typeof(ICommandKeyResolver<>));
        return contract is null ? null : (contract, contract.GetMethod(nameof(ICommandKeyResolver<object>.Resolve))!);
    }

    static async Task<ReadModelKey?> Invoke(CommandContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type resolverType, MethodInfo method, ILogger? logger)
    {
        try
        {
            var services = context.ServiceProvider ?? throw new InvalidOperationException("No command services are available.");
            var resolver = services.GetService(resolverType) ?? ActivatorUtilities.CreateInstance(services, resolverType);
            return await (ValueTask<ReadModelKey?>)method.Invoke(resolver, [context.Command, context.CancellationToken])!;
        }
        catch (Exception) when (!context.CancellationToken.IsCancellationRequested)
        {
            logger?.KeyResolverFailed(context.Type, resolverType);
            throw new ReadModelKeyResolutionDenied(ReadModelKeyRefusal.ResolverFailed);
        }
    }
}
