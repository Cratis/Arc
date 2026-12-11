// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.DependencyInjection;
using Cratis.Types;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Resolves the command keys declared by the command's discoverable validator constructors, after authorization and before validation.
/// </summary>
/// <remarks>
/// Validators are constructed synchronously, so an asynchronous key must be resolved before the validation filter runs. Handle and Provide
/// parameters are resolved lazily when their arguments are resolved, and share the same per-unit-of-work cache.
/// </remarks>
/// <param name="types">The type discovery used to find the command's validators.</param>
[Singleton]
internal sealed class CommandKeyResolutionFilter(ITypes types) : IPreValidationCommandFilter
{
    readonly ConcurrentDictionary<Type, Type[]> _resolversByCommandType = new();

    /// <inheritdoc/>
    public async Task<CommandResult> OnExecution(CommandContext context)
    {
        try
        {
            foreach (var resolverType in _resolversByCommandType.GetOrAdd(context.Type, static (type, discovery) => ResolversFor(discovery, type), types))
            {
                await CommandKeyResolutions.ResolveAsync(context, resolverType);
            }
        }
        catch (ReadModelKeyResolutionDenied)
        {
            return CommandResult.Unauthorized(context.CorrelationId);
        }

        return CommandResult.Success(context.CorrelationId);
    }

    static Type ModelOf(Type validator) =>
        validator.GetInterfaces()
            .Single(_ => _.IsGenericType && _.GetGenericTypeDefinition() == typeof(IDiscoverableValidator<>))
            .GetGenericArguments()[0];

    static Type[] ResolversFor(ITypes types, Type commandType) =>
        [.. types.FindMultiple(typeof(IDiscoverableValidator<>))
            .Where(validator => ModelOf(validator) == commandType)
            .SelectMany(validator => DiscoverableValidators.PublicConstructorsOf(validator).OrderByDescending(_ => _.GetParameters().Length).Take(1))
            .SelectMany(constructor => constructor.GetParameters())
            .Select(LookUpByKeyProviderDeclarations.ResolverFor)
            .OfType<CommandKeyResolverDeclarationAttribute>()
            .Select(declaration => declaration.ResolverType)
            .Distinct()];
}
