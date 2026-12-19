// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Types;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Resolves explicit authorization declarations before consulting baseline fallback evaluators.
/// </summary>
/// <param name="anonymousEvaluators">The anonymous declarations.</param>
/// <param name="attributeEvaluators">The restricted declarations.</param>
public class AuthorizationDeclarations(
    IInstancesOf<IAnonymousEvaluator> anonymousEvaluators,
    IInstancesOf<IAuthorizationAttributeEvaluator> attributeEvaluators)
{
    readonly IEnumerable<IFallbackAuthorizationEvaluator> _fallbackEvaluators = [];

    /// <summary>
    /// Resolves explicit declarations and discovers baseline requirements by convention.
    /// </summary>
    /// <param name="anonymousEvaluators">The anonymous declarations.</param>
    /// <param name="attributeEvaluators">The restricted declarations.</param>
    /// <param name="fallbackEvaluators">Baseline requirements used only when no explicit declaration applies.</param>
    public AuthorizationDeclarations(
        IInstancesOf<IAnonymousEvaluator> anonymousEvaluators,
        IInstancesOf<IAuthorizationAttributeEvaluator> attributeEvaluators,
        IInstancesOf<IFallbackAuthorizationEvaluator> fallbackEvaluators) : this(anonymousEvaluators, attributeEvaluators) =>
        _fallbackEvaluators = fallbackEvaluators;

    /// <summary>
    /// Resolves the effective declaration on a type.
    /// </summary>
    /// <param name="type">The declared type.</param>
    /// <returns>The declaration.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">A required scope is blank.</exception>
    public AuthorizationDeclaration For(Type type)
    {
        var declaration = Resolve(type, evaluator => evaluator.IsAnonymousAllowed(type), evaluator => evaluator.GetAuthorizationRequirements(type));
        var resolved = declaration.IsExplicit ? declaration : Baseline(_fallbackEvaluators.SelectMany(evaluator => evaluator.GetAuthorizationRequirements(type)));
        return resolved with { RequiredScopes = RequiredScopesOf(type, null) };
    }

    /// <summary>
    /// Resolves the effective declaration on a method, falling back to its declaring type.
    /// </summary>
    /// <param name="method">The declared method.</param>
    /// <returns>The declaration.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">A required scope is blank.</exception>
    public AuthorizationDeclaration For(MethodInfo method) => For(method, method.DeclaringType);

    /// <summary>
    /// Reads the scopes a method and its effective type require, as one ordinal sorted set.
    /// </summary>
    /// <param name="type">The effective type, if any.</param>
    /// <param name="method">The method, if any.</param>
    /// <returns>The required scopes.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">A required scope is blank.</exception>
    internal static string[] RequiredScopesOf(Type? type, MethodInfo? method)
    {
        IEnumerable<RequiresScopeAttribute> attributes = [];
        if (method is not null)
        {
            attributes = attributes.Concat(method.GetCustomAttributes<RequiresScopeAttribute>(true));
        }

        if (type is not null)
        {
            attributes = attributes.Concat(type.GetCustomAttributes<RequiresScopeAttribute>(true));
        }

        var scopes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var attribute in attributes)
        {
            if (string.IsNullOrWhiteSpace(attribute.Scope))
            {
                throw new InvalidAuthorizationConfiguration($"A required scope on '{method as MemberInfo ?? type}' is blank.");
            }

            scopes.Add(attribute.Scope);
        }

        return [.. scopes];
    }

    /// <summary>
    /// Resolves the effective declaration on a method, falling back to the type on which it is used.
    /// </summary>
    /// <param name="method">The declared method.</param>
    /// <param name="type">The effective type, if any.</param>
    /// <returns>The declaration.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">A required scope is blank.</exception>
    internal AuthorizationDeclaration For(MethodInfo method, Type? type) =>
        ResolveMethod(method, type) with { RequiredScopes = RequiredScopesOf(type, method) };

    static AuthorizationDeclaration Baseline(IEnumerable<AuthorizationRequirement> requirements) =>
        new(false, false, Copy(requirements));

    /// <summary>
    /// Copies requirements so a declaration never shares role or scheme lists with an evaluator that could mutate them later.
    /// </summary>
    /// <param name="requirements">The evaluator's requirements.</param>
    /// <returns>Independent copies.</returns>
    static AuthorizationRequirement[] Copy(IEnumerable<AuthorizationRequirement> requirements) =>
        requirements.Select(requirement => requirement with
        {
            AnyOfRoles = requirement.AnyOfRoles.ToArray(),
            AuthenticationSchemes = requirement.AuthenticationSchemes.ToArray()
        }).ToArray();

    AuthorizationDeclaration Resolve(
        MemberInfo member,
        Func<IAnonymousEvaluator, bool?> ask,
        Func<IAuthorizationAttributeEvaluator, IEnumerable<AuthorizationRequirement>> requirementsOf)
    {
        var answers = anonymousEvaluators.Select(evaluator => (Evaluator: evaluator, Answer: ask(evaluator)))
            .Where(result => result.Answer.HasValue).ToArray();
        var anonymous = answers.FirstOrDefault(result => result.Answer == true).Evaluator;
        var restricted = answers.FirstOrDefault(result => result.Answer == false).Evaluator;
        if (anonymous is not null && restricted is not null)
        {
            throw new AmbiguousAuthorizationLevel(member, anonymous.GetType(), restricted.GetType());
        }

        var requirements = attributeEvaluators.Select(evaluator => (Evaluator: evaluator, Requirements: Copy(requirementsOf(evaluator)))).ToArray();
        if (anonymous is not null && requirements.FirstOrDefault(result => result.Requirements.Length > 0).Evaluator is { } conflicting)
        {
            throw new AmbiguousAuthorizationLevel(member, anonymous.GetType(), conflicting.GetType());
        }

        return new AuthorizationDeclaration(
            anonymous is not null,
            anonymous is not null || requirements.Any(result => result.Requirements.Length > 0),
            requirements.SelectMany(result => result.Requirements).ToArray());
    }

    AuthorizationDeclaration ResolveMethod(MethodInfo method, Type? type)
    {
        var declaration = Resolve(method, evaluator => evaluator.IsAnonymousAllowed(method), evaluator => evaluator.GetAuthorizationRequirements(method));
        if (declaration.IsExplicit)
        {
            return declaration;
        }

        if (type is not null)
        {
            declaration = Resolve(type, evaluator => evaluator.IsAnonymousAllowed(type), evaluator => evaluator.GetAuthorizationRequirements(type));
            if (declaration.IsExplicit)
            {
                return declaration;
            }
        }

        return Baseline(_fallbackEvaluators.SelectMany(evaluator => evaluator.GetAuthorizationRequirements(method)
            .Concat(type is not null ? evaluator.GetAuthorizationRequirements(type) : [])));
    }
}
