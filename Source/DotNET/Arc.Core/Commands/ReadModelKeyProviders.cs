// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Commands;

/// <summary>The fail-closed entry point for caller-derived key providers.</summary>
internal static class ReadModelKeyProviders
{
    static readonly ConcurrentDictionary<Type, bool> _warnedProviders = new();

    /// <summary>Validates lookup forms before activating a provider.</summary>
    /// <param name="parameter">The parameter declaration.</param>
    /// <param name="commandType">The owning command type.</param>
    /// <returns>The provider declaration, or null.</returns>
    /// <exception cref="InvalidLookUpBy">Multiple lookup forms are declared.</exception>
    /// <exception cref="ReadModelKeyResolutionDenied">Provider activation failed.</exception>
    internal static ILookUpByKeyProvider? Validate(ParameterInfo parameter, Type commandType)
    {
        var declarations = LookUpByKeyProviderDeclarations.For(parameter).ToArray();
        var providers = declarations.Where(LookUpByKeyProviderDeclarations.IsProvider).ToArray();
        if (providers.Length == 0) return null;
        if (declarations.Any(LookUpByKeyProviderDeclarations.IsResolver))
        {
            throw new InvalidLookUpBy(commandType, providers[0].GetType(), "only one lookup form may be declared");
        }

        var providerType = providers[0].GetType();
        if (providers.Length > 1 || declarations.Any(attribute => attribute is LookUpByAttribute))
        {
            throw new InvalidLookUpBy(commandType, providerType, "only one lookup form may be declared");
        }

        return (ILookUpByKeyProvider)providers[0];
    }

    /// <summary>Validates lookup forms before a command key resolver is used.</summary>
    /// <param name="parameter">The parameter declaration.</param>
    /// <param name="commandType">The owning command type.</param>
    /// <returns>The resolver declaration, or null.</returns>
    /// <exception cref="InvalidLookUpBy">Multiple lookup forms are declared.</exception>
    internal static CommandKeyResolverDeclarationAttribute? ValidateResolver(ParameterInfo parameter, Type commandType)
    {
        var declarations = LookUpByKeyProviderDeclarations.For(parameter).ToArray();
        var resolvers = declarations.OfType<CommandKeyResolverDeclarationAttribute>().ToArray();
        if (resolvers.Length == 0) return null;
        if (resolvers.Length > 1 || declarations.Length > 1)
        {
            throw new InvalidLookUpBy(commandType, resolvers[0].ResolverType, "only one lookup form may be declared");
        }

        return resolvers[0];
    }

    /// <summary>Resolves a key only after checking the captured caller.</summary>
    /// <param name="attribute">The provider declaration.</param>
    /// <param name="request">The framework-only resolution context.</param>
    /// <returns>The provider's key.</returns>
    /// <exception cref="ReadModelKeyResolutionDenied">The caller or provider could not supply one key.</exception>
    internal static object Resolve(ILookUpByKeyProvider attribute, ReadModelKeyProviderRequest request)
    {
        if (!AuthorizationCommandIdentity.TryGetCaller(request.CurrentPrincipal, out var caller, out var refusal))
        {
            throw Denied(request, attribute.ProviderType, refusal);
        }

        var unidentified = UnidentifiedCallerRefusal(caller!, attribute.ProviderType);
        if (unidentified is { } reason && request.RefuseUnidentifiedCallers == true)
        {
            throw Denied(request, attribute.ProviderType, reason);
        }

        ReadModelKeyLookup lookup;
        try
        {
            lookup = attribute.Provider.Resolve(new ReadModelKeyContext(caller!, request.ReadModelType));
        }
        catch (Exception)
        {
            throw Denied(request, attribute.ProviderType, ReadModelKeyRefusal.ProviderFailed);
        }

        if (lookup.Outcome == ReadModelKeyLookupOutcome.Found && lookup.Key is not null and not "")
        {
            if (unidentified is not null && request.RefuseUnidentifiedCallers is null) WarnOnce(request, attribute.ProviderType);
            return lookup.Key;
        }

        throw Denied(request, attribute.ProviderType, lookup.Outcome == ReadModelKeyLookupOutcome.Ambiguous ? ReadModelKeyRefusal.Ambiguous : ReadModelKeyRefusal.Missing);
    }

    static ReadModelKeyRefusal? UnidentifiedCallerRefusal(CommandCaller caller, Type providerType)
    {
        if (typeof(IAcceptsAnyCaller).IsAssignableFrom(providerType)) return null;
        if (caller.IsSystem) return ReadModelKeyRefusal.SystemCaller;
        return caller.IsAuthenticated ? null : ReadModelKeyRefusal.UnauthenticatedCaller;
    }

    static void WarnOnce(ReadModelKeyProviderRequest request, Type providerType)
    {
        try
        {
            if (request.Logger?.IsEnabled(LogLevel.Warning) == true && _warnedProviders.TryAdd(providerType, true))
            {
                request.Logger.KeySuppliedToUnidentifiedCaller(providerType, request.CommandType);
            }
        }
        catch
        {
            // A diagnostic must not change the outcome of the lookup.
        }
    }

    static ReadModelKeyResolutionDenied Denied(ReadModelKeyProviderRequest request, Type providerType, ReadModelKeyRefusal reason)
    {
        request.Logger?.KeyResolutionRefused(request.CommandType, request.ReadModelType, providerType, reason);
        return new(reason);
    }
}
