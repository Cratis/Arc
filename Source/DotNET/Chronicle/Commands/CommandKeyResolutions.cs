// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Resolves and caches command key resolver results once per command invocation within a unit of work.
/// </summary>
internal static class CommandKeyResolutions
{
    static readonly ConditionalWeakTable<object, ConcurrentDictionary<ResolutionKey, Resolution>> _caches = new();

    /// <summary>
    /// Resolves the key once per invocation, after confirming that the caller is currently authorized.
    /// </summary>
    /// <param name="context">The command invocation.</param>
    /// <param name="declaration">The declared resolver.</param>
    /// <returns>The key, or null when the resolver found none.</returns>
    /// <exception cref="InvalidLookUpBy">The resolver does not resolve keys for the command.</exception>
    /// <exception cref="ReadModelKeyResolutionDenied">The caller is not authorized or the resolver failed.</exception>
    /// <exception cref="OperationCanceledException">The command was cancelled.</exception>
    internal static async ValueTask<ReadModelKey?> ResolveAsync(CommandContext context, CommandKeyResolverDeclarationAttribute declaration)
    {
        var resolverType = declaration.ResolverType;
        context.CancellationToken.ThrowIfCancellationRequested();
        EnsureAuthorized(context);

        var resolution = CacheFor(context).GetOrAdd(new(resolverType, context.Command, context.Values), static _ => new());
        if (Interlocked.Exchange(ref resolution.Started, 1) == 0)
        {
            try
            {
                resolution.Source.SetResult(await Invoke(context, declaration));
            }
            catch (Exception ex)
            {
                resolution.Source.SetException(ex);
            }
        }

        var key = await resolution.Source.Task;
        context.CancellationToken.ThrowIfCancellationRequested();
        EnsureAuthorized(context);
        return key;
    }

    /// <summary>
    /// Reads an already resolved key without invoking the resolver, rechecking the caller first.
    /// </summary>
    /// <param name="context">The command invocation.</param>
    /// <param name="declaration">The declared resolver.</param>
    /// <param name="key">The resolved key, which is null when the resolver found none.</param>
    /// <returns>Whether the key was resolved before this call.</returns>
    /// <exception cref="ReadModelKeyResolutionDenied">The caller is not authorized or the resolution failed.</exception>
    /// <exception cref="OperationCanceledException">The command was cancelled.</exception>
    internal static bool TryGetResolved(CommandContext context, CommandKeyResolverDeclarationAttribute declaration, out ReadModelKey? key)
    {
        key = null;
        context.CancellationToken.ThrowIfCancellationRequested();
        EnsureAuthorized(context);
        if (!CacheFor(context).TryGetValue(new(declaration.ResolverType, context.Command, context.Values), out var resolution) || !resolution.Source.Task.IsCompleted)
        {
            return false;
        }

        key = resolution.Source.Task.GetAwaiter().GetResult();
        return true;
    }

    static void EnsureAuthorized(CommandContext context)
    {
        var services = context.ServiceProvider;
        var accessor = services?.GetService<ICurrentPrincipalAccessor>();
        if (!context.AuthorizationGranted)
        {
            throw new ReadModelKeyResolutionDenied(ReadModelKeyRefusal.NoCaller);
        }

        if (!AuthorizationCommandIdentity.TryGetCaller(accessor?.Current, out _, out var refusal))
        {
            throw new ReadModelKeyResolutionDenied(refusal);
        }

        if (context.AuthorizedExecution is { } verdict)
        {
            var declarations = services?.GetService<AuthorizationDeclarations>();
            if (accessor is null || declarations is null || !verdict.IsCurrent(context.Type, accessor, declarations.For(context.Type)))
            {
                throw new ReadModelKeyResolutionDenied(ReadModelKeyRefusal.CallerChanged);
            }
        }
    }

    static ConcurrentDictionary<ResolutionKey, Resolution> CacheFor(CommandContext context)
    {
        object owner = CommandTransaction.Current is { } unit ? unit : context.Values;
        return _caches.GetValue(owner, _ => new());
    }

    static async Task<ReadModelKey?> Invoke(CommandContext context, CommandKeyResolverDeclarationAttribute declaration)
    {
        var resolverType = declaration.ResolverType;
        var logger = context.ServiceProvider?.GetService<ILoggerFactory>()?.CreateLogger(typeof(CommandKeyResolutions).FullName!);
        ICommandKeyResolverInvoker resolver;
        try
        {
            var services = context.ServiceProvider ?? throw new InvalidOperationException("No command services are available.");
            resolver = (services.GetService(resolverType) ?? ActivatorUtilities.CreateInstance(services, resolverType)) as ICommandKeyResolverInvoker
                ?? throw new InvalidOperationException("The resolver does not implement ICommandKeyResolver.");
        }
        catch (Exception)
        {
            throw Failed(context, resolverType, logger);
        }

        if (!resolver.CommandType.IsAssignableFrom(context.Type))
        {
            throw new InvalidLookUpBy(context.Type, resolverType, "must implement ICommandKeyResolver<TCommand> for the declaring command");
        }

        try
        {
            var key = await resolver.Resolve(context.Command, context.CancellationToken);
            context.CancellationToken.ThrowIfCancellationRequested();
            return key;
        }
        catch (Exception)
        {
            throw Failed(context, resolverType, logger);
        }
    }

    static Exception Failed(CommandContext context, Type resolverType, ILogger? logger)
    {
        if (context.CancellationToken.IsCancellationRequested)
        {
            return new OperationCanceledException(context.CancellationToken);
        }

        logger?.KeyResolverFailed(context.Type, resolverType);
        return new ReadModelKeyResolutionDenied(ReadModelKeyRefusal.ResolverFailed);
    }

    sealed record ResolutionKey(Type Resolver, object Command, object Invocation)
    {
        public bool Equals(ResolutionKey? other) => other is not null && Resolver == other.Resolver && ReferenceEquals(Command, other.Command) && ReferenceEquals(Invocation, other.Invocation);

        public override int GetHashCode() => HashCode.Combine(Resolver, RuntimeHelpers.GetHashCode(Command), RuntimeHelpers.GetHashCode(Invocation));
    }

    sealed class Resolution
    {
        public int Started;
        public TaskCompletionSource<ReadModelKey?> Source { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
