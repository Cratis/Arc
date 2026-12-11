// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Cratis.Arc.Observability;
using Cratis.DependencyInjection;
using Cratis.Reflection;
using Cratis.Traces;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Validation;

/// <summary>
/// Represents an implementation of <see cref="IModelGraphValidator"/>.
/// </summary>
/// <param name="discoverableValidators">The <see cref="IDiscoverableValidators"/> to use for finding validators.</param>
/// <param name="validatorInvoker">The <see cref="IValidatorInvoker"/> to run a discovered validator with.</param>
[Singleton]
public class ModelGraphValidator(IDiscoverableValidators discoverableValidators, IValidatorInvoker validatorInvoker) : IModelGraphValidator
{
    /// <summary>
    /// Caches how to read the members worth walking, per type. Reflecting over a type's members and reading them is
    /// the dominant cost of a traversal, and queries run this on every request — unlike commands, which are
    /// comparatively rare. Neither the members of a type nor how to read them ever change, so both are resolved once
    /// and reused for the lifetime of the process.
    /// </summary>
    static readonly ConcurrentDictionary<Type, WalkableMember[]> _walkableProperties = new();

    /// <summary>
    /// Caches whether a type is a leaf, for the same reason.
    /// </summary>
    static readonly ConcurrentDictionary<Type, bool> _leafTypes = new();

    /// <inheritdoc/>
    public async Task<IEnumerable<ValidationResult>> Validate(ModelGraphValidationRequest request, CancellationToken cancellationToken = default)
    {
        await using var activation = new ProtectedValidatorActivationFrame();
        var results = new List<ValidationResult>();
        var spans = ValidatorSpans.For(request.ServiceProvider?.GetService<IActivitySource<ModelGraphValidator>>());
        var traversal = new Traversal(request, new HashSet<object>(ReferenceEqualityComparer.Instance), results, spans);
        await Validate(traversal, new Node(request.Instance, request.RootPath), cancellationToken);
        return results;
    }

    /// <summary>
    /// Gets the members of a type that are worth walking, along with how to read each one.
    /// </summary>
    /// <param name="type">The <see cref="Type"/> to get members for.</param>
    /// <returns>The members to descend into.</returns>
    /// <remarks>
    /// Members the Arc source generator registered for the exact type in <see cref="ModelGraphWalkers"/> are read
    /// through its statically typed getters; they are the same members, in the same order, as the reflection walk
    /// finds. Any other type is walked through reflection.
    /// </remarks>
    internal static WalkableMember[] GetWalkableProperties(Type type) =>
        _walkableProperties.GetOrAdd(type, static _ => ModelGraphWalkers.TryGet(_, out var members)
            ? [.. members.Select(WalkableMember.For)]
            : GetWalkablePropertiesThroughReflection(_));

    /// <summary>
    /// Gets the members of a type that are worth walking through reflection, along with how to read each one.
    /// </summary>
    /// <param name="type">The <see cref="Type"/> to get members for.</param>
    /// <param name="publicGettersOnly">Whether to exclude properties whose getter is not public, as composite keys require.</param>
    /// <returns>The members to descend into.</returns>
    /// <remarks>
    /// Indexer properties are excluded: they require index arguments, so reading one without any would throw
    /// "Parameter count mismatch". They show up on types such as <c>JsonElement</c> (<c>this[int]</c>) that can
    /// appear in an object-typed property graph. Write-only properties are excluded because there is nothing to read.
    /// <para>
    /// Trimming can remove the properties of a type only known at runtime, which the trim analyzer reports here. The
    /// method is not annotated with RequiresUnreferencedCode, since that would only move the warning to the traversal.
    /// </para>
    /// </remarks>
    internal static WalkableMember[] GetWalkablePropertiesThroughReflection(Type type, bool publicGettersOnly) =>
        [.. ReadablePropertiesThroughReflection(type, publicGettersOnly).Select(WalkableMember.For)];

    /// <summary>
    /// Gets the properties of a type, found through reflection, for the given binding flags.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <param name="flags">The binding flags.</param>
    /// <returns>The properties, in reflection order.</returns>
    internal static PropertyInfo[] PropertiesThroughReflection(Type type, BindingFlags flags) => type.GetProperties(flags);

    /// <summary>
    /// Gets readable public instance properties, preserving reflection order and excluding indexers.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <param name="publicGettersOnly">Whether to exclude properties whose getter is not public.</param>
    /// <returns>The readable properties, including their declared types and getters.</returns>
    internal static PropertyInfo[] ReadablePropertiesThroughReflection(Type type, bool publicGettersOnly = false) =>
        [.. PropertiesThroughReflection(type, BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0 && property.CanRead &&
                (!publicGettersOnly || property.GetMethod is { IsPublic: true }))];

    /// <summary>
    /// Gets the ordinary validation members, preserving the existing getter visibility contract.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>The members to descend into.</returns>
    internal static WalkableMember[] GetWalkablePropertiesThroughReflection(Type type) =>
        GetWalkablePropertiesThroughReflection(type, publicGettersOnly: false);

    /// <summary>
    /// Extends a member path with a property, in the casing the client uses.
    /// </summary>
    /// <param name="path">The path so far, or empty at the root.</param>
    /// <param name="member">The member being descended into.</param>
    /// <returns>The extended path.</returns>
    static string Extend(string path, WalkableMember member) =>
        string.IsNullOrEmpty(path) ? member.Name : $"{path}.{member.Name}";

    /// <summary>
    /// Determines whether a type is a leaf for traversal purposes — a single value whose public properties describe
    /// its internals rather than further model to validate.
    /// </summary>
    /// <param name="type">The <see cref="Type"/> to check.</param>
    /// <returns>True when the type should not be descended into; otherwise false.</returns>
    /// <remarks>
    /// This defers to the framework's own answer to "is this a single value" rather than keeping a private list of
    /// types, which drifts: a hand-maintained list here already omitted <see cref="DateOnly"/> and
    /// <see cref="TimeOnly"/>, so the walker reflected over their calendar components on every request. Deferring
    /// means new value types are picked up wherever the rest of the framework picks them up.
    /// </remarks>
    static bool IsLeaf(Type type) =>
        _leafTypes.GetOrAdd(type, static _ => _.IsAPrimitiveType() || _.IsEnum);

    /// <summary>
    /// Runs a validator through the invoker, using the kind-aware overload only when the request carries a kind.
    /// </summary>
    /// <param name="node">The instance to validate and its member path from the graph root.</param>
    /// <param name="validator">The <see cref="IValidator"/> to run.</param>
    /// <param name="kind">What the graph is validated for, or null when not known.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> for cancelling the validation.</param>
    /// <returns>The <see cref="ValidationResult"/> collection describing the outcome.</returns>
    /// <remarks>
    /// A request without a kind keeps the original call, so an invoker written before the overload existed is never
    /// asked something it does not know.
    /// </remarks>
    Task<IEnumerable<ValidationResult>> InvokeValidator(Node node, IValidator validator, ValidationTargetKind? kind, CancellationToken cancellationToken) =>
        kind is null
            ? validatorInvoker.Invoke(node.Instance, validator, node.Path, cancellationToken)
            : validatorInvoker.Invoke(node.Instance, validator, node.Path, kind, cancellationToken);

    async Task<IEnumerable<ValidationResult>> Invoke(Traversal traversal, Node node, IValidator validator, CancellationToken cancellationToken)
    {
        var kind = traversal.Request.Kind;
        using var activity = traversal.Spans?.Start(validator.GetType());
        if (activity is null)
        {
            return await InvokeValidator(node, validator, kind, cancellationToken);
        }

        try
        {
            var results = (await InvokeValidator(node, validator, kind, cancellationToken)).ToArray();
            if (activity.IsAllDataRequested)
            {
                activity.SetTag(WellKnownTelemetryNames.ValidationResultCount, results.Length);
            }

            return results;
        }
        catch (Exception ex)
        {
            OperationActivity.RecordFailure(activity, ex, cancellationToken);
            throw;
        }
    }

    async Task Validate(Traversal traversal, Node node, CancellationToken cancellationToken, bool skipOwnValidator = false)
    {
        var instance = node.Instance;
        var instanceType = instance.GetType();

        // Guard against cycles in arbitrary object graphs. Some types — notably
        // System.Text.Json.Nodes.JsonNode — hold a back-reference from every child to its parent, so
        // blindly walking child properties would recurse forever and overflow the stack. Only reference
        // types can participate in a cycle; value types are boxed afresh on each access, so tracking them
        // would never dedupe and would only add overhead. ReferenceEqualityComparer keys on identity, so
        // distinct-but-equal instances (e.g. two equal concept values in a list) are still each validated.
        if (!instanceType.IsValueType && !traversal.Visited.Add(instance))
        {
            return;
        }

        var ignoredConceptRuleMembers = skipOwnValidator
            ? null
            : await ValidateOwn(traversal, node, cancellationToken);

        if (IsLeaf(instanceType))
        {
            return;
        }

        if (instanceType.IsArray || typeof(IEnumerable).IsAssignableFrom(instanceType))
        {
            await ValidateElements(traversal, node, cancellationToken);
            return;
        }

        await ValidateMembers(traversal, node, ignoredConceptRuleMembers, cancellationToken);
    }

    async Task<IReadOnlySet<string>?> ValidateOwn(Traversal traversal, Node node, CancellationToken cancellationToken)
    {
        var request = traversal.Request;
        if (!TryGetValidator(request.ServiceProvider, node.Instance.GetType(), out var validator))
        {
            return null;
        }

        CertifiedProtectedValidatorConstruction.VerifyInvocation(validator, request.ServiceProvider);
        traversal.Results.AddRange(await Invoke(traversal, node, validator, cancellationToken));

        // A validator can suppress a cross-cutting concept validator for one of its own properties (see
        // BaseValidator<T>.RuleFor(...).IgnoreConceptRules()) — typically because that property names an
        // entity the model itself is creating, rather than referencing one that must already exist. The
        // exclusion only ever applies to this validator's own direct properties, captured fresh at this
        // level and never inherited by grandchildren, so a sibling property or an unrelated model carrying
        // the same concept type is unaffected.
        return (validator as IHasIgnoredConceptRuleMembers)?.IgnoredConceptRuleMembers;
    }

    async Task ValidateElements(Traversal traversal, Node node, CancellationToken cancellationToken)
    {
        foreach (var element in (IEnumerable)node.Instance)
        {
            if (element is null) continue;
            await Validate(traversal, node with { Instance = element }, cancellationToken);
        }
    }

    async Task ValidateMembers(Traversal traversal, Node node, IReadOnlySet<string>? ignoredConceptRuleMembers, CancellationToken cancellationToken)
    {
        foreach (var member in GetWalkableProperties(node.Instance.GetType()))
        {
            var memberValue = member.Read(node.Instance);
            if (memberValue is not null)
            {
                var skipMemberOwnValidator = ignoredConceptRuleMembers?.Contains(member.Name) ?? false;
                await Validate(traversal, new Node(memberValue, Extend(node.Path, member)), cancellationToken, skipMemberOwnValidator);
            }
        }
    }

    /// <summary>
    /// Resolves a validator for the given model type, preferring the operation-scoped <see cref="IServiceProvider"/>
    /// so the validator and its dependencies resolve from the same scope as the operation being validated.
    /// </summary>
    /// <param name="serviceProvider">The optional scoped <see cref="IServiceProvider"/> to resolve from.</param>
    /// <param name="modelType">The type to resolve a validator for.</param>
    /// <param name="validator">The resolved <see cref="IValidator"/> when found.</param>
    /// <returns>True if a validator was found; otherwise false.</returns>
    bool TryGetValidator(IServiceProvider? serviceProvider, Type modelType, [MaybeNullWhen(false)] out IValidator validator) =>
        serviceProvider is { } provider
            ? discoverableValidators.TryGet(modelType, provider, out validator)
            : discoverableValidators.TryGet(modelType, out validator);

    sealed record Node(object Instance, string Path);

    sealed record Traversal(ModelGraphValidationRequest Request, HashSet<object> Visited, List<ValidationResult> Results, ValidatorSpans? Spans);
}
