// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Commands;
using Cratis.Arc.DependencyInjection;
using Cratis.Types;
using FluentValidation;

namespace Cratis.Arc.Validation;

/// <summary>
/// Represents an implementation of <see cref="IDiscoverableValidators"/> that can discover validators from assemblies.
/// </summary>
public class DiscoverableValidators : IDiscoverableValidators
{
    readonly Dictionary<Type, Type> _validatorTypesByModelType;
    readonly Func<IServiceProvider> _serviceProviderAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiscoverableValidators"/> class.
    /// </summary>
    /// <param name="types"><see cref="ITypes"/> for type discovery.</param>
    public DiscoverableValidators(ITypes types) : this(types, () => Internals.ServiceProvider)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DiscoverableValidators"/> class.
    /// </summary>
    /// <param name="types"><see cref="ITypes"/> for type discovery.</param>
    /// <param name="serviceProviderAccessor">Callback for getting the <see cref="IServiceProvider"/> to resolve validators from.</param>
    internal DiscoverableValidators(ITypes types, Func<IServiceProvider> serviceProviderAccessor)
    {
        _serviceProviderAccessor = serviceProviderAccessor;
        var candidates = types.FindMultiple(typeof(IDiscoverableValidator<>));
        var invalidValidators = candidates.Where(_ => !DerivesFromAbstractValidatorOf(_, DiscoverableModelTypeOf(_))).ToArray();

        if (invalidValidators.Length > 0)
        {
            throw new DiscoverableValidatorMustImplementAbstractValidator(invalidValidators[0]);
        }

        // Key by the model the validator declares through IDiscoverableValidator<T>; the check above has
        // already proven it derives from AbstractValidator<T> for that same model, whatever its intermediate bases.
        _validatorTypesByModelType = candidates.ToDictionary(DiscoverableModelTypeOf, _ => _);
    }

    /// <inheritdoc/>
    public bool HasValidatorFor(Type modelType) => _validatorTypesByModelType.ContainsKey(modelType);

    /// <inheritdoc/>
    public bool TryGet(Type modelType, [MaybeNullWhen(false)] out IValidator validator) =>
        TryGet(modelType, _serviceProviderAccessor(), out validator);

    /// <inheritdoc/>
    public bool TryGet(Type modelType, IServiceProvider serviceProvider, [MaybeNullWhen(false)] out IValidator validator)
    {
        if (_validatorTypesByModelType.TryGetValue(modelType, out var value))
        {
            var instance = CommandDecisionPolicy.ReadProtection == ReadProtectionMode.On
                ? ConstructForReadProtection(serviceProvider, value)
                : CommandDecisionPolicy.RefusesDiscoverableValidators
                    ? ConstructForProtectedDecision(serviceProvider, value)
                    : Construct(serviceProvider, value);
            validator = (instance as IValidator)!;
            return true;
        }

        validator = null;
        return false;
    }

    /// <summary>
    /// Gets the public constructors of a validator type.
    /// </summary>
    /// <param name="validatorType">The validator type.</param>
    /// <returns>The public constructors.</returns>
    internal static ConstructorInfo[] PublicConstructorsOf(Type validatorType) => validatorType.GetConstructors();

    /// <summary>
    /// Constructs a fresh validator using command-aware parameter resolution.
    /// </summary>
    /// <param name="serviceProvider">The executing command's provider.</param>
    /// <param name="validatorType">The validator type.</param>
    /// <returns>The freshly constructed validator.</returns>
    internal static object ConstructDependencies(IServiceProvider serviceProvider, Type validatorType)
    {
        var constructor = ConstructorOf(validatorType);
        var arguments = ResolveArguments(serviceProvider, validatorType, constructor);

        return constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);
    }

    /// <summary>
    /// Gets the model type a validator declares through <see cref="IDiscoverableValidator{T}"/>.
    /// </summary>
    /// <param name="type">The candidate validator type.</param>
    /// <returns>The model type.</returns>
    internal static Type ModelTypeOf(Type type) => DiscoverableModelTypeOf(type);

    static Type DiscoverableModelTypeOf(Type type) =>
        type.GetInterfaces()
            .Single(_ => _.IsGenericType && _.GetGenericTypeDefinition() == typeof(IDiscoverableValidator<>))
            .GetGenericArguments()[0];

    /// <summary>
    /// Determines whether a type derives from <see cref="AbstractValidator{T}"/> closed over the given model type.
    /// </summary>
    /// <param name="type">The candidate validator type.</param>
    /// <param name="modelType">The model type the validator must be for.</param>
    /// <returns>True when the type derives from <c>AbstractValidator&lt;modelType&gt;</c>; otherwise false.</returns>
    /// <remarks>
    /// This replaces <c>IsAssignableTo(typeof(AbstractValidator&lt;&gt;).MakeGenericType(modelType))</c>. Constructing a
    /// closed generic through <c>MakeGenericType</c> at runtime is not statically analyzable and breaks under
    /// NativeAOT/trimming, whereas reading the generic argument off an already-constructed base type in the chain is
    /// AOT-safe and preserves the exact "must be an AbstractValidator for this model" semantics — including rejecting a
    /// validator whose <see cref="AbstractValidator{T}"/> is closed over a different model type.
    /// </remarks>
    static bool DerivesFromAbstractValidatorOf(Type type, Type modelType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType &&
                current.GetGenericTypeDefinition() == typeof(AbstractValidator<>) &&
                current.GetGenericArguments()[0] == modelType)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Constructs a validator for a protected decision command, certifying supported dependencies only in an
    /// attested scope and refusing instances Arc did not construct (Arc#2831).
    /// </summary>
    /// <param name="serviceProvider">The executing <see cref="IServiceProvider"/>.</param>
    /// <param name="validatorType">The validator type to construct.</param>
    /// <returns>A validator constructed by Arc.</returns>
    /// <exception cref="DiscoverableValidatorRefusedInProtectedDecision">The dependency graph cannot be certified, or the provider supplied an instance Arc did not construct.</exception>
    /// <remarks>
    /// Constructor dependencies and Arc-owned configuration callbacks require an attested scope and a complete
    /// dependency preflight before activation. Parameterless validators without such configuration retain their
    /// existing registration behavior: registered instances must have been constructed by Arc, and unregistered
    /// validators are constructed directly by Arc.
    /// </remarks>
    static object ConstructForProtectedDecision(IServiceProvider serviceProvider, Type validatorType)
    {
        if (!ProtectedValidatorConstruction.IsDependencyFree(validatorType))
        {
            if (!ProtectedDecisionProviderAttestations.TryGetAttestation(serviceProvider, out _))
            {
                throw new DiscoverableValidatorRefusedInProtectedDecision(validatorType);
            }
            return CertifiedProtectedValidatorConstruction.Construct(serviceProvider, validatorType, RuntimeFeature.IsDynamicCodeSupported);
        }
        if (CertifiedProtectedValidatorConstruction.IsConfigured(serviceProvider, validatorType))
        {
            return CertifiedProtectedValidatorConstruction.Construct(serviceProvider, validatorType, RuntimeFeature.IsDynamicCodeSupported);
        }

        var registered = serviceProvider.GetService(validatorType);
        if (registered is null)
        {
            return ProtectedValidatorConstruction.Construct(validatorType);
        }

        return ProtectedValidatorConstruction.IsCertified(registered, validatorType)
            ? registered
            : throw DiscoverableValidatorRefusedInProtectedDecision.NotConstructedByArc(validatorType);
    }

    /// <summary>
    /// Constructs a validator from the supplied provider.
    /// </summary>
    /// <remarks>
    /// This follows command parameter binding semantics: nullable dependencies may resolve to null, while
    /// non-nullable dependencies that resolve to null fail with <see cref="CannotResolveValidatorDependency"/>.
    /// </remarks>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/> to resolve dependencies from.</param>
    /// <param name="validatorType">The validator type to construct.</param>
    /// <returns>The constructed validator instance.</returns>
    /// <exception cref="DiscoverableValidatorRefusedInProtectedDecision">The validator has a registration other than a plain transient binding.</exception>
    /// <remarks>
    /// The refusal depends on how the validator is registered, not on which model it validates: a validator of a child
    /// model reached through nested validation follows the same rule as the command's own validator. A plain transient
    /// binding is constructed fresh by Arc for the invocation, without consulting the provider, so its read-model
    /// dependencies resolve as protected reads. An unregistered validator is constructed the same way. Any other
    /// registration may share or supply an instance Arc did not construct for this invocation, and is refused.
    /// </remarks>
    static object ConstructForReadProtection(IServiceProvider serviceProvider, Type validatorType)
    {
        if (ProtectedValidatorConstruction.IsConventionTransient(serviceProvider, validatorType) ||
            serviceProvider.GetService(validatorType) is null)
        {
            return ConstructDependencies(serviceProvider, validatorType);
        }

        throw DiscoverableValidatorRefusedInProtectedDecision.NotTransientForReadProtection(validatorType);
    }

    static object Construct(IServiceProvider serviceProvider, Type validatorType)
    {
        // An explicitly registered validator wins, matching ActivatorUtilities.GetServiceOrCreateInstance.
        var registered = serviceProvider.GetService(validatorType);
        if (registered is not null)
        {
            return registered;
        }

        var constructor = ConstructorOf(validatorType);
        var arguments = ResolveArguments(serviceProvider, validatorType, constructor);

        return constructor.Invoke(arguments);
    }

    static ConstructorInfo ConstructorOf(Type validatorType) =>
        PublicConstructorsOf(validatorType)
            .OrderByDescending(_ => _.GetParameters().Length)
            .First();

    static object?[] ResolveArguments(IServiceProvider serviceProvider, Type validatorType, ConstructorInfo constructor) =>
        ParameterDependencyResolver.Resolve(
            serviceProvider,
            constructor.GetParameters(),
            parameter => new CannotResolveValidatorDependency(validatorType, parameter));
}
