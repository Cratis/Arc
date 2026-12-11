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
    readonly ConcurrentDictionary<Type, CommandKeyResolverDeclarationAttribute[]> _resolversByCommandType = new();

    /// <inheritdoc/>
    public async Task<CommandResult> OnExecution(CommandContext context)
    {
        try
        {
            foreach (var declaration in _resolversByCommandType.GetOrAdd(context.Type, static (type, discovery) => ResolversFor(discovery, type), types))
            {
                await CommandKeyResolutions.ResolveAsync(context, declaration);
            }
        }
        catch (ReadModelKeyResolutionDenied)
        {
            return CommandResult.Unauthorized(context.CorrelationId);
        }

        return CommandResult.Success(context.CorrelationId);
    }

    static CommandKeyResolverDeclarationAttribute[] ResolversFor(ITypes types, Type commandType) =>
        [.. types.FindMultiple(typeof(IDiscoverableValidator<>))
            .Where(validator => DiscoverableValidators.ModelTypeOf(validator) == commandType)
            .SelectMany(validator => DiscoverableValidators.PublicConstructorsOf(validator).OrderByDescending(_ => _.GetParameters().Length).Take(1))
            .SelectMany(constructor => constructor.GetParameters())
            .Select(LookUpByKeyProviderDeclarations.ResolverFor)
            .OfType<CommandKeyResolverDeclarationAttribute>()
            .DistinctBy(declaration => declaration.ResolverType)];
}
