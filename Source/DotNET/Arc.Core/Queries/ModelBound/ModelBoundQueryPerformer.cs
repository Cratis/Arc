// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Identity;
using Cratis.Tasks;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound;

/// <summary>
/// Represents a model bound query performer.
/// </summary>
public class ModelBoundQueryPerformer : IQueryPerformer, IFrameworkAuthorizationQueryTarget
{
    readonly ImmutableArray<ParameterInfo> _parameters;
    readonly ImmutableHashSet<int> _dependencyPositions;
    readonly ImmutableHashSet<int> _cancellationTokenPositions;
    readonly ImmutableDictionary<int, (CallerIdentityPart Part, Type Type)> _callerIdentities;
    readonly IAuthorizationEvaluator? _authorizationEvaluator;
    readonly Func<QueryContext, bool>? _authorizeFromScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelBoundQueryPerformer"/> class.
    /// </summary>
    /// <param name="readModelType">The type of the read model.</param>
    /// <param name="readModelTypeName">The read model type name to use for fully qualified query naming.</param>
    /// <param name="performMethod">The method info of the perform method.</param>
    /// <param name="serviceProviderIsService">Service to determine if a type is registered as a service.</param>
    /// <param name="authorizationEvaluator">The authorization evaluator.</param>
    /// <exception cref="QueryMethodCannotBeGeneric">Thrown when <paramref name="performMethod"/> is generic.</exception>
    public ModelBoundQueryPerformer(Type readModelType, string readModelTypeName, MethodInfo performMethod, IServiceProviderIsService serviceProviderIsService, IAuthorizationEvaluator authorizationEvaluator)
        : this(readModelType, readModelTypeName, performMethod, serviceProviderIsService)
    {
        _authorizationEvaluator = authorizationEvaluator;
    }

    /// <summary>
    /// Creates a performer that resolves authorization from each query's scope, rather than caching the discovery scope.
    /// </summary>
    /// <param name="readModelType">The read model type.</param>
    /// <param name="readModelTypeName">The qualified read model name.</param>
    /// <param name="performMethod">The query method.</param>
    /// <param name="serviceProviderIsService">The service classification.</param>
    /// <param name="scopeFactory">A fallback for direct performer calls without a query scope.</param>
    /// <param name="resolveEvaluator">Resolves the configured evaluator in a scope.</param>
    public ModelBoundQueryPerformer(
        Type readModelType,
        string readModelTypeName,
        MethodInfo performMethod,
        IServiceProviderIsService serviceProviderIsService,
        IServiceScopeFactory scopeFactory,
        Func<IServiceProvider, IAuthorizationEvaluator> resolveEvaluator)
        : this(readModelType, readModelTypeName, performMethod, serviceProviderIsService)
    {
        _authorizeFromScope = context =>
        {
            if (context.ServiceProvider is { } services)
            {
                return resolveEvaluator(services).IsAuthorized(AuthorizationMethod);
            }

            using var scope = scopeFactory.CreateScope();
            return resolveEvaluator(scope.ServiceProvider).IsAuthorized(AuthorizationMethod);
        };
    }

    ModelBoundQueryPerformer(Type readModelType, string readModelTypeName, MethodInfo performMethod, IServiceProviderIsService serviceProviderIsService)
    {
        // Fail while wiring up rather than on every request: invoking an open generic throws a bare BCL message that
        // says nothing about which read model method is at fault.
        if (performMethod.ContainsGenericParameters)
        {
            throw new QueryMethodCannotBeGeneric(performMethod);
        }

        Type = readModelType;
        ReadModelType = readModelType;
        Name = performMethod.Name;
        FullyQualifiedName = $"{readModelTypeName}.{performMethod.Name}";
        Location = readModelType.Namespace?.Split('.') ?? [];

        // A query method's path takes precedence over the read model's path.
        CustomRoute = performMethod.GetCustomAttribute<PathAttribute>(true)?.Path ??
            readModelType.GetCustomAttribute<PathAttribute>(true)?.Path;

        _parameters = performMethod.GetParameters().ToImmutableArray();
        var dependencyPositions = ImmutableHashSet.CreateBuilder<int>();
        var cancellationTokenPositions = ImmutableHashSet.CreateBuilder<int>();
        var callerIdentities = ImmutableDictionary.CreateBuilder<int, (CallerIdentityPart, Type)>();
        var dependencyTypes = ImmutableArray.CreateBuilder<Type>();
        var queryParameters = ImmutableArray.CreateBuilder<QueryParameter>();
        foreach (var parameter in _parameters)
        {
            if (parameter.GetCustomAttribute<CallerIdentityAttribute>() is { } callerIdentity)
            {
                // Filled from the authenticated principal; never bound from the request, so it is not a query parameter.
                ValidateCallerIdentityType(parameter, callerIdentity.Part);
                callerIdentities.Add(parameter.Position, (callerIdentity.Part, parameter.ParameterType));
            }
            else if (parameter.ParameterType == typeof(CancellationToken))
            {
                // A CancellationToken is bound to the request's abort token, the way ASP.NET Core binds it for an endpoint
                // handler. It is neither a dependency nor an argument the caller supplies, so it is not a query parameter.
                cancellationTokenPositions.Add(parameter.Position);
            }
            else if (IsDependency(serviceProviderIsService, parameter))
            {
                dependencyPositions.Add(parameter.Position);
                dependencyTypes.Add(parameter.ParameterType);
            }
            else
            {
                queryParameters.Add(new QueryParameter(parameter.Name ?? string.Empty, parameter.ParameterType, !IsNullableOrOptional(parameter)));
            }
        }

        _dependencyPositions = dependencyPositions.ToImmutable();
        _cancellationTokenPositions = cancellationTokenPositions.ToImmutable();
        _callerIdentities = callerIdentities.ToImmutable();
        Dependencies = dependencyTypes.ToImmutable();
        Parameters = new(queryParameters.ToImmutable());
        AllowsAnonymousAccess = performMethod.IsAnonymousAllowed();
        SupportsPaging = ComputeSupportsPaging(performMethod);
        AuthorizationMethod = performMethod;
    }

    /// <inheritdoc/>
    public QueryName Name { get; }

    /// <inheritdoc/>
    public FullyQualifiedQueryName FullyQualifiedName { get; }

    /// <inheritdoc/>
    public Type Type { get; }

    /// <inheritdoc/>
    public Type ReadModelType { get; }

    /// <inheritdoc/>
    public IEnumerable<string> Location { get; }

    /// <inheritdoc/>
    public string? CustomRoute { get; }

    /// <inheritdoc/>
    public IEnumerable<Type> Dependencies { get; }

    /// <inheritdoc/>
    public QueryParameters Parameters { get; }

    /// <inheritdoc/>
    public bool AllowsAnonymousAccess { get; }

    /// <inheritdoc/>
    public bool SupportsPaging { get; }

    /// <inheritdoc/>
    public MethodInfo AuthorizationMethod { get; }

    /// <inheritdoc/>
    public bool HasIndependentLegacyVerdict => _authorizeFromScope is null;

    /// <summary>
    /// Gets whether the query reads any part of its caller's identity, so it cannot run without an authenticated caller.
    /// </summary>
    internal bool RequiresCallerIdentity => !_callerIdentities.IsEmpty;

    /// <inheritdoc/>
    public bool IsAuthorized(QueryContext context) =>
        (!RequiresCallerIdentity || HasCallerIdentity(CurrentPrincipal(context))) &&
        (_authorizeFromScope is not null
            ? _authorizeFromScope(context)
            : _authorizationEvaluator!.IsAuthorized(AuthorizationMethod));

    /// <inheritdoc/>
    public async ValueTask<object?> Perform(QueryContext context)
    {
        var args = new object?[_parameters.Length];
        BindCallerIdentityArguments(context, args);
        BindMethodArguments(context, args);
        EnsureAuthorizedIdentityIsCurrent(context);
        return await InvokeQueryMethod(args);
    }

    /// <summary>
    /// Gets whether every caller identity part the query needs is present on the principal.
    /// </summary>
    /// <param name="principal">The <see cref="ClaimsPrincipal"/> of the caller, if any.</param>
    /// <returns>True when the principal carries every required part; false otherwise.</returns>
    internal bool HasCallerIdentity(ClaimsPrincipal? principal) =>
        _callerIdentities.Values.All(_ => ClaimFor(principal, _.Part) is not null);

    /// <summary>
    /// Gets whether every caller identity part the query needs is present on the current principal, awaiting a pending authorization evaluation first.
    /// </summary>
    /// <param name="services">The <see cref="IServiceProvider"/> of the request.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> for the evaluation.</param>
    /// <returns>True when the principal carries every required part; false otherwise.</returns>
    internal async Task<bool> HasCallerIdentity(IServiceProvider services, CancellationToken cancellationToken)
    {
        var evaluation = services.GetService<AuthorizationEvaluation>();
        if (evaluation is null)
        {
            return HasCallerIdentity(services.GetService<ICurrentPrincipalAccessor>()?.Current);
        }

        var prepared = await evaluation.Prepare(AuthorizationMethod, services, cancellationToken);
        return HasCallerIdentity(prepared.SelectedPrincipal);
    }

    /// <summary>
    /// Gets whether a request parameter name is a caller identity parameter, whose value comes from the principal and never from the request.
    /// </summary>
    /// <param name="name">The name of the parameter.</param>
    /// <returns>True when the parameter is filled from the caller's identity; false otherwise.</returns>
    internal bool IsCallerIdentityParameter(string name) =>
        RequiresCallerIdentity && _callerIdentities.Keys.Any(position =>
            string.Equals(_parameters[position].Name, name, StringComparison.OrdinalIgnoreCase));

    static ClaimsPrincipal? CurrentPrincipal(QueryContext context) =>
        context.ServiceProvider?.GetService<ICurrentPrincipalAccessor>()?.Current ?? context.AuthorizedPrincipal;

    static void ValidateCallerIdentityType(ParameterInfo parameter, CallerIdentityPart part)
    {
        var type = parameter.ParameterType;
        var supported = type == typeof(string) ||
            (part == CallerIdentityPart.Id && type == typeof(IdentityId)) ||
            (part == CallerIdentityPart.UserName && type == typeof(IdentityUserName));
        if (!supported)
        {
            throw new InvalidCallerIdentityParameter(parameter);
        }
    }

    static string? ClaimFor(ClaimsPrincipal? principal, CallerIdentityPart part)
    {
        if (principal?.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
        {
            return null;
        }

        // A blank claim counts as absent: the user name falls back to the name, and a blank final value refuses the caller.
        // A non-blank value is injected exactly as the principal carries it.
        return part == CallerIdentityPart.Id
            ? NonBlank(identity.Claims.FirstOrDefault(_ => _.Type == "sub")?.Value)
            : NonBlank(identity.Claims.FirstOrDefault(_ => _.Type == "preferred_username")?.Value) ?? NonBlank(identity.Name);
    }

    static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    static object ToParameterType(string value, Type type) =>
        type == typeof(IdentityId) ? new IdentityId(value) :
        type == typeof(IdentityUserName) ? new IdentityUserName(value) :
        value;

    static object? ResolveDependency(object[] dependencies, ref int dependencyIndex)
    {
        if (dependencyIndex < dependencies.Length)
        {
            return dependencies[dependencyIndex++];
        }

        return null;
    }

    static object? ResolveQueryArgument(ParameterInfo parameter, QueryArguments queryStringParameters, FullyQualifiedQueryName queryName)
    {
        var matchingQueryParam = queryStringParameters.FirstOrDefault(kvp =>
            string.Equals(kvp.Key, parameter.Name, StringComparison.OrdinalIgnoreCase));

        var parameterWasProvided = !string.IsNullOrEmpty(matchingQueryParam.Key);
        if (!parameterWasProvided)
        {
            return parameter.HasDefaultValue ? parameter.DefaultValue : null;
        }

        var valueIsEmpty = string.IsNullOrEmpty(matchingQueryParam.Value?.ToString());
        if (valueIsEmpty && !CanRepresentEmptyString(parameter.ParameterType))
        {
            return parameter.HasDefaultValue ? parameter.DefaultValue : null;
        }

        return matchingQueryParam.Value.ConvertQueryArgument(parameter.ParameterType, parameter.Name ?? "unknown", queryName);
    }

    static bool CanRepresentEmptyString(Type type) =>
        type == typeof(string) || (type.IsConcept() && type.GetConceptValueType() == typeof(string));

    /// <summary>
    /// Determines whether a parameter is an injected dependency rather than an argument the caller supplies.
    /// </summary>
    /// <param name="serviceProviderIsService">Used to ask the container whether the type is a registered service.</param>
    /// <param name="parameter">The <see cref="ParameterInfo"/> to classify.</param>
    /// <returns>True when the parameter should be resolved from the container; otherwise false.</returns>
    /// <remarks>
    /// Asking the container alone is not sufficient. Arc excludes enums from convention and self binding, but
    /// structs can still be convention-bound and callers can explicitly register value types, including enums.
    /// A value type is always a caller-supplied query argument here, so it is excluded before the container is consulted.
    /// <para>
    /// The same is true, for a different reason, of an <c>IEnumerable&lt;T&gt;</c> whose element type is a
    /// primitive, a concept, or an enum: the BCL's default <see cref="IServiceProviderIsService"/> answers true for
    /// <em>any</em> <c>IEnumerable&lt;T&gt;</c> unconditionally, because the container can always satisfy it with an
    /// empty collection. Left unchecked, a query parameter like <c>IEnumerable&lt;int&gt; ids</c> is classified as a
    /// dependency, dropped from <see cref="Parameters"/>, and silently injected as an empty collection instead of
    /// the caller-supplied values - see <see cref="ConverterExtensions.IsEnumerableOfQueryArgumentElement"/> for the
    /// classification this excludes and why it cannot simply be shared with the proxy generator's mirror predicate.
    /// A collection-typed <em>service</em> parameter (e.g. <c>IEnumerable&lt;ISomeService&gt;</c>) is unaffected -
    /// its element type is neither a primitive, a concept, nor an enum, so it still defers to the container exactly
    /// as before.
    /// </para>
    /// <para>
    /// A concept (<c>ConceptAs&lt;T&gt;</c>) is also excluded because it is a concrete reference
    /// type, so self-binding registers it and <c>IsService</c> answers true. It was then resolved from the container
    /// instead of bound from the request, and failed trying to construct it from its primitive value. A concept is
    /// always a caller-supplied argument, as it already is inside a collection and in the generated proxy. A nullable
    /// concept (<c>T?</c>) shares the same runtime type, so it is covered too.
    /// </para>
    /// </remarks>
    static bool IsDependency(IServiceProviderIsService serviceProviderIsService, ParameterInfo parameter) =>
        !IsNeverADependency(parameter.ParameterType) &&
        serviceProviderIsService.IsService(parameter.ParameterType);

    static bool IsNeverADependency(Type type) =>
        type.IsValueType || type.IsConcept() || type.IsQueryArgumentCollection();

    static bool IsNullableOrOptional(ParameterInfo parameter)
    {
        if (parameter.HasDefaultValue)
        {
            return true;
        }

        var type = parameter.ParameterType;

        // Value types are only optional when wrapped in Nullable<T>.
        if (type.IsValueType)
        {
            return Nullable.GetUnderlyingType(type) is not null;
        }

        // Concept types are value-like wrappers and are never implicitly nullable.
        // Use T? (nullable annotation) or a default value to make a concept parameter optional.
        if (type.IsConcept())
        {
            var nullabilityInfo = new NullabilityInfoContext().Create(parameter);
            return nullabilityInfo.WriteState is NullabilityState.Nullable;
        }

        // Other reference types (e.g. plain string) remain implicitly optional.
        return true;
    }

    static bool ComputeSupportsPaging(MethodInfo performMethod)
    {
        var returnType = performMethod.ReturnType;

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            returnType = returnType.GetGenericArguments()[0];
        }

        return returnType.IsAssignableTo(typeof(IQueryable));
    }

    static bool IsMissingAsynchronousVerdict(QueryContext context) =>
        context.PreparedAuthorization?.Declaration.RequiresAsynchronousEvaluation == true && context.AuthorizedExecution is null;

    void BindMethodArguments(QueryContext context, object?[] args)
    {
        var dependencies = context.Dependencies?.ToArray() ?? [];
        var queryStringParameters = context.Arguments ?? QueryArguments.Empty;
        var dependencyIndex = 0;
        foreach (var parameter in _parameters)
        {
            var position = parameter.Position;
            if (_cancellationTokenPositions.Contains(position))
            {
                args[position] = context.CancellationToken;
            }
            else if (_dependencyPositions.Contains(position))
            {
                args[position] = ResolveDependency(dependencies, ref dependencyIndex);
            }
            else if (!_callerIdentities.ContainsKey(position))
            {
                args[position] = ResolveQueryArgument(parameter, queryStringParameters, FullyQualifiedName);
            }
        }

        ValidateArguments(_parameters, args);
    }

    void BindCallerIdentityArguments(QueryContext context, object?[] args)
    {
        if (!RequiresCallerIdentity)
        {
            return;
        }

        var principal = CurrentPrincipal(context);
        foreach (var parameter in _parameters)
        {
            if (_callerIdentities.TryGetValue(parameter.Position, out var callerIdentity))
            {
                args[parameter.Position] = ClaimFor(principal, callerIdentity.Part) is { } value
                    ? ToParameterType(value, callerIdentity.Type)
                    : throw new CallerIdentityUnavailable(FullyQualifiedName, parameter.Name ?? "unknown");
            }
        }
    }

    void EnsureAuthorizedIdentityIsCurrent(QueryContext context)
    {
        if (IsMissingAsynchronousVerdict(context) || IsVerdictStale(context))
        {
            throw new AuthorizationIdentityChanged();
        }
    }

    bool IsVerdictStale(QueryContext context)
    {
        if (context.AuthorizedExecution is not { } verdict)
        {
            return false;
        }

        var services = context.ServiceProvider!;
        var declarations = services.GetService<AuthorizationDeclarations>() ??
            throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.");
        return !verdict.IsCurrent(
            AuthorizationMethod,
            services.GetRequiredService<ICurrentPrincipalAccessor>(),
            declarations.For(AuthorizationMethod));
    }

    async ValueTask<object?> InvokeQueryMethod(object?[] args)
    {
        try
        {
            var invocationResult = AuthorizationMethod.Invoke(null, args);
            var (_, result) = await AwaitableHelpers.AwaitIfNeeded(invocationResult);
            return result;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            // Rethrow the inner exception preserving its original stack trace.
            // The trailing 'throw' is unreachable but required because the C# compiler
            // does not propagate [DoesNotReturn] through async state machines.
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    void ValidateArguments(ImmutableArray<ParameterInfo> parameters, object?[] args)
    {
        for (var i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            var arg = args[i];

            if (arg is null && !IsNullableOrOptional(parameter))
            {
                throw new MissingArgumentForQuery(parameter.Name ?? "unknown", parameter.ParameterType, FullyQualifiedName);
            }
        }
    }
}
