// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Cratis.Arc.Commands;

/// <summary>
/// Reflection lookup for the shared declaration policy. Resolving a declaration performs no reads or enrollment.
/// </summary>
internal static class CommandAttributePolicy
{
    /// <summary>
    /// Resolves the inherited command profile and its assembly rollout declaration.
    /// </summary>
    /// <param name="commandType">The closed command type.</param>
    /// <returns>The shared profile resolution.</returns>
    internal static (int Mode, int ReadProtection, string? Conflict) ResolveCommand(Type commandType)
    {
        var attributes = commandType.GetCustomAttributes(true);
        return AttributePrecedencePolicy.ResolveCommand(
            attributes.Any(_ => _ is IProtectedDecisionAttribute),
            attributes.Any(_ => _ is IUnprotectedDecisionAttribute),
            ReadProtection(attributes),
            commandType.Assembly.GetCustomAttribute<ReadProtectionAttribute>() is { } assemblyDeclaration ? (int)assemblyDeclaration.Mode : null);
    }

    /// <summary>
    /// Records parameter advisory status and method-body declarations without executing reads.
    /// </summary>
    /// <param name="readModelType">The closed read-model type.</param>
    /// <param name="method">The ambient Handle or Provide method, when applicable.</param>
    /// <param name="parameter">The injected parameter, when applicable.</param>
    /// <returns>The shared read declarations.</returns>
    internal static (bool Advisory, bool MethodBodyUnprotected) ResolveRead(Type readModelType, MethodInfo? method = null, ParameterInfo? parameter = null) =>
        AttributePrecedencePolicy.ResolveRead(
            parameter is not null && HasUnprotected(Attribute.GetCustomAttributes(parameter, true)),
            HasUnprotected(readModelType.GetCustomAttributes(true)),
            method is not null && HasUnprotected(Attribute.GetCustomAttributes(method, true)));

    /// <summary>
    /// Resolves the inherited lookup declaration in every read-protection mode.
    /// </summary>
    /// <param name="commandType">The command type.</param>
    /// <param name="parameter">The injected parameter.</param>
    /// <param name="isReadModel">Whether the parameter is a recognized read model.</param>
    /// <returns>The shared lookup resolution.</returns>
    internal static (string? Property, string? Conflict) ResolveLookup([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type commandType, ParameterInfo parameter, bool isReadModel)
    {
        var lookup = Attribute.GetCustomAttributes(parameter, typeof(LookUpByAttribute), true).OfType<LookUpByAttribute>().FirstOrDefault();
        var property = lookup?.Property;
        var lookups = LookUpByKeyProviderDeclarations.For(parameter).ToArray();
        var providers = lookups.Count(declaration => LookUpByKeyProviderDeclarations.IsProvider(declaration) || LookUpByKeyProviderDeclarations.IsResolver(declaration));
        var mixed = providers > 0 && lookups.Any(attribute => attribute is LookUpByAttribute);
        return AttributePrecedencePolicy.ResolveLookup(property, isReadModel, name => lookup?.Parameter is not null || commandType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Any(_ => _.Name == name), (providers > 0, providers > 1 || mixed));
    }

    /// <summary>
    /// Reports a profile conflict at the pipeline's existing guarded conflict boundary.
    /// </summary>
    /// <param name="commandType">The command type.</param>
    /// <param name="conflict">The resolved conflict.</param>
    /// <exception cref="CommandCannotBeBothProtectedAndUnprotected">Both protection declarations were found.</exception>
    /// <exception cref="ConflictingReadProtection">An unprotected command explicitly enables read protection.</exception>
    internal static void ThrowIfConflicting(Type commandType, string? conflict)
    {
        if (conflict == AttributePrecedencePolicy.ProtectionConflict)
        {
            throw new CommandCannotBeBothProtectedAndUnprotected(commandType);
        }

        if (conflict == AttributePrecedencePolicy.ReadProtectionConflict)
        {
            throw new ConflictingReadProtection(commandType);
        }
    }

    /// <summary>
    /// Reports an invalid explicit lookup without changing argument resolution.
    /// </summary>
    /// <param name="commandType">The command type.</param>
    /// <param name="property">The declared property name.</param>
    /// <param name="conflict">The resolved conflict.</param>
    /// <exception cref="InvalidLookUpBy">The property is missing or the parameter is not a read model.</exception>
    internal static void ThrowIfInvalidLookup(Type commandType, string property, string? conflict)
    {
        if (conflict == AttributePrecedencePolicy.LookupConflict)
        {
            throw new InvalidLookUpBy(commandType, property);
        }
    }

    /// <summary>
    /// Checks either lookup form without activating a provider.
    /// </summary>
    /// <param name="parameter">The read-model parameter.</param>
    /// <returns>Whether a lookup is explicitly declared.</returns>
    internal static bool HasExplicitLookup(ParameterInfo parameter) => parameter.GetCustomAttributesData().Any(attribute => attribute.AttributeType == typeof(LookUpByAttribute)) ||
        LookUpByKeyProviderDeclarations.For(parameter).Any(declaration => LookUpByKeyProviderDeclarations.IsProvider(declaration) || LookUpByKeyProviderDeclarations.IsResolver(declaration));

    /// <summary>
    /// Validates and reads the provider-backed lookup declaration.
    /// </summary>
    /// <param name="parameter">The read-model parameter.</param>
    /// <param name="commandType">The command type.</param>
    /// <returns>The provider declaration, or null for a legacy lookup.</returns>
    internal static ILookUpByKeyProvider? ResolveKeyProvider(ParameterInfo parameter, Type commandType) => ReadModelKeyProviders.Validate(parameter, commandType);

    /// <summary>
    /// Validates and reads the command-aware key resolver declaration.
    /// </summary>
    /// <param name="parameter">The read-model parameter.</param>
    /// <param name="commandType">The command type.</param>
    /// <returns>The resolver declaration, or null.</returns>
    internal static CommandKeyResolverDeclarationAttribute? ResolveKeyResolver(ParameterInfo parameter, Type commandType) => ReadModelKeyProviders.ValidateResolver(parameter, commandType);

    static int? ReadProtection(IEnumerable<object> attributes) => attributes.OfType<ReadProtectionAttribute>().Select(_ => (int?)_.Mode).FirstOrDefault();

    static bool HasUnprotected(IEnumerable<object> attributes) => attributes.Any(_ => _ is IUnprotectedDecisionAttribute);
}
