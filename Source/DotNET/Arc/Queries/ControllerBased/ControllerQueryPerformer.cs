// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Cratis.Arc.Authorization;
using Cratis.Arc.Http;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Concepts;
using Cratis.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Cratis.Arc.Queries.ControllerBased;

/// <summary>
/// Represents a query performer for controller-based query actions.
/// </summary>
/// <param name="actionDescriptor">The controller action descriptor.</param>
/// <param name="serviceProviderIsService">Service to determine if a type is registered as a service.</param>
/// <param name="authorizationEvaluator">The authorization evaluator.</param>
public class ControllerQueryPerformer(
    ControllerActionDescriptor actionDescriptor,
    IServiceProviderIsService serviceProviderIsService,
    IAuthorizationEvaluator authorizationEvaluator) : IQueryPerformer, IFrameworkAuthorizationQueryTarget, IMvcAuthorizedQueryTarget, IQueryAuthorizationDeclaration
{
    readonly Func<QueryContext, bool>? _authorizeFromScope;
    readonly ConcurrentDictionary<bool, bool> _endpointAuthorization = new();

    /// <summary>
    /// Creates a controller performer that resolves authorization in the executing scope.
    /// </summary>
    /// <param name="actionDescriptor">The controller action.</param>
    /// <param name="serviceProviderIsService">Service classification.</param>
    /// <param name="scopeFactory">A scope for direct performer calls.</param>
    /// <param name="resolveEvaluator">Resolves the evaluator from a scope.</param>
    public ControllerQueryPerformer(
        ControllerActionDescriptor actionDescriptor,
        IServiceProviderIsService serviceProviderIsService,
        IServiceScopeFactory scopeFactory,
        Func<IServiceProvider, IAuthorizationEvaluator> resolveEvaluator)
        : this(actionDescriptor, serviceProviderIsService, null!)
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

    /// <inheritdoc/>
    public QueryName Name { get; } = actionDescriptor.MethodInfo.Name;

    /// <inheritdoc/>
    public FullyQualifiedQueryName FullyQualifiedName { get; } =
        $"{actionDescriptor.ControllerTypeInfo.FullName}.{actionDescriptor.MethodInfo.Name}";

    /// <inheritdoc/>
    public Type Type { get; } = actionDescriptor.ControllerTypeInfo.AsType();

    /// <inheritdoc/>
    public Type ReadModelType { get; } = actionDescriptor.ControllerTypeInfo.AsType();

    /// <inheritdoc/>
    public IEnumerable<string> Location { get; } = actionDescriptor.ControllerTypeInfo.Namespace?.Split('.') ?? [];

    /// <inheritdoc/>
    public string? CustomRoute { get; } = GetCustomRoute(actionDescriptor);

    /// <inheritdoc/>
    public IEnumerable<Type> Dependencies { get; } = [typeof(IServiceProvider)];

    /// <inheritdoc/>
    public QueryParameters Parameters { get; } = new(actionDescriptor.MethodInfo.GetParameters()
        .Where(_ => !IsDependencyParameter(_, BindingInfoFor(_), serviceProviderIsService))
        .Select(_ => new QueryParameter(_.Name ?? string.Empty, _.ParameterType, !IsNullableOrOptional(_))));

    /// <inheritdoc/>
    public bool AllowsAnonymousAccess { get; } = actionDescriptor.MethodInfo.IsAnonymousAllowed();

    /// <inheritdoc/>
    public bool SupportsPaging { get; } = ComputeSupportsPaging(actionDescriptor.MethodInfo);

    /// <inheritdoc/>
    public MethodInfo AuthorizationMethod { get; } = actionDescriptor.MethodInfo;

    /// <inheritdoc/>
    public bool HasIndependentLegacyVerdict => _authorizeFromScope is null;

    /// <inheritdoc/>
    public bool IsAuthorized(QueryContext context) => _authorizeFromScope is not null
        ? _authorizeFromScope(context)
        : authorizationEvaluator.IsAuthorized(AuthorizationMethod);

    /// <inheritdoc/>
    public async ValueTask<object?> Perform(QueryContext context)
    {
        var serviceProvider = context.Dependencies?.OfType<IServiceProvider>().FirstOrDefault()
            ?? throw new InvalidOperationException($"A service provider dependency was not available when performing controller query '{FullyQualifiedName}'.");

        var controller = CreateControllerInstance(serviceProvider);
        try
        {
            var args = GetMethodArguments(AuthorizationMethod.GetParameters(), context.Arguments ?? QueryArguments.Empty, serviceProvider);
            EnsureAuthorizationIsCurrent(context, serviceProvider);

            var invocationResult = AuthorizationMethod.Invoke(controller, args);
            var (_, result) = await AwaitableHelpers.AwaitIfNeeded(invocationResult);
            return UnwrapMvcResult(result);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        finally
        {
            await DisposeController(controller);
        }
    }

    /// <inheritdoc/>
    AuthorizationDeclaration IQueryAuthorizationDeclaration.DescribeAuthorization(AuthorizationDeclarations declarations) =>
        ControllerAuthorizationDeclaration.DescribeQuery(declarations, AuthorizationMethod, Type);

    /// <inheritdoc/>
    bool IMvcAuthorizedQueryTarget.RequiresMvcAuthorization(IServiceProvider services, bool transportAppliesFallback)
    {
        if (actionDescriptor.FilterDescriptors.Any(ControllerQueryAuthorizationFilters.RequiresMvcAuthorization))
        {
            return true;
        }

        var hasFallbackPolicy = HasUnappliedFallbackPolicy(services, transportAppliesFallback);
        if (_endpointAuthorization.TryGetValue(hasFallbackPolicy, out var cached))
        {
            return cached;
        }

        var endpoints = services.GetService<EndpointDataSource>();
        var requires = ControllerQueryEndpointAuthorization.RequiresMvcAuthorization(actionDescriptor, endpoints, hasFallbackPolicy);
        if (endpoints is not null)
        {
            // The endpoint catalog is complete once the application serves requests, so the scan is only needed once per action.
            _endpointAuthorization[hasFallbackPolicy] = requires;
        }

        return requires;
    }

#pragma warning disable SA1204 // Static members should appear before non-static members
    static async ValueTask DisposeController(object controller)
    {
        switch (controller)
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }

    static bool IsCallerSuppliedType(Type type) =>
        type.IsConcept() ||
        type.IsEnumerableOfQueryArgumentElement(out _) ||
        type.IsNestedQueryArgumentCollection();

    static bool TryResolveConstructorArguments(ConstructorInfo constructor, IServiceProvider serviceProvider, out object?[] args)
    {
        var parameters = constructor.GetParameters();
        args = new object?[parameters.Length];

        for (var index = 0; index < parameters.Length; index++)
        {
            if (!TryResolveConstructorArgument(parameters[index], serviceProvider, out args[index]))
            {
                return false;
            }
        }

        return true;
    }

    static bool TryResolveConstructorArgument(ParameterInfo parameter, IServiceProvider serviceProvider, out object? argument)
    {
        if (parameter.ParameterType == typeof(IServiceProvider))
        {
            argument = serviceProvider;
            return true;
        }

        argument = serviceProvider.GetService(parameter.ParameterType);
        if (argument is not null)
        {
            return true;
        }

        argument = parameter.HasDefaultValue ? parameter.DefaultValue : null;
        return parameter.HasDefaultValue;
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

    /// <summary>
    /// Reads a parameter's binding attributes the way MVC does, including the key of <see cref="FromKeyedServicesAttribute"/>.
    /// </summary>
    /// <param name="parameter">The action parameter.</param>
    /// <returns>The binding information, or null if the parameter declares none.</returns>
    static BindingInfo? BindingInfoFor(ParameterInfo parameter) =>
        BindingInfo.GetBindingInfo(parameter.GetCustomAttributes(inherit: true));

    static bool IsDependencyParameter(ParameterInfo parameter, BindingInfo? bindingInfo, IServiceProviderIsService serviceProviderIsService)
    {
        if (parameter.ParameterType == typeof(CancellationToken))
        {
            return true;
        }

        var bindingSource = bindingInfo?.BindingSource;
        if (bindingSource == BindingSource.Services)
        {
            return true;
        }

        if (bindingSource is not null)
        {
            return false;
        }

        // Concepts and collections of query arguments are caller-supplied, even when the container reports
        // them as services (IEnumerable<T> is always resolvable by the default container).
        if (IsCallerSuppliedType(parameter.ParameterType))
        {
            return false;
        }

        return serviceProviderIsService.IsService(parameter.ParameterType);
    }

    object CreateControllerInstance(IServiceProvider serviceProvider)
    {
        var constructors = Type
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .OrderByDescending(_ => _.GetParameters().Length)
            .ToArray();

        foreach (var constructor in constructors)
        {
            if (TryResolveConstructorArguments(constructor, serviceProvider, out var args))
            {
                return constructor.Invoke(args);
            }
        }

        throw new InvalidOperationException($"Unable to construct controller '{Type.FullName}' for query '{FullyQualifiedName}'.");
    }

    void EnsureAuthorizationIsCurrent(QueryContext context, IServiceProvider serviceProvider)
    {
        if (context.AuthorizedExecution is not { } verdict)
        {
            if (context.PreparedAuthorization?.Declaration.RequiresAsynchronousEvaluation == true)
            {
                throw new AuthorizationIdentityChanged();
            }

            return;
        }

        var principalAccessor = serviceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
        var declaration = (serviceProvider.GetService<AuthorizationDeclarations>() ??
            throw new InvalidAuthorizationConfiguration("Authorization declarations are unavailable.")).For(AuthorizationMethod);
        if (!verdict.IsCurrent(AuthorizationMethod, principalAccessor, declaration))
        {
            throw new AuthorizationIdentityChanged();
        }
    }

    object?[] GetMethodArguments(ParameterInfo[] parameters, QueryArguments queryArguments, IServiceProvider serviceProvider)
    {
        var args = new object?[parameters.Length];

        for (var index = 0; index < parameters.Length; index++)
        {
            var parameter = parameters[index];
            var bindingInfo = BindingInfoFor(parameter);

            if (IsDependencyParameter(parameter, bindingInfo, serviceProviderIsService))
            {
                args[index] = ResolveDependencyParameter(parameter, bindingInfo?.ServiceKey, serviceProvider);
                continue;
            }

            args[index] = ResolveQueryArgument(parameter, queryArguments, FullyQualifiedName);

            if (args[index] is null && !IsNullableOrOptional(parameter))
            {
                throw new MissingArgumentForQuery(parameter.Name ?? "unknown", parameter.ParameterType, FullyQualifiedName);
            }
        }

        return args;
    }

    static object ResolveDependencyParameter(ParameterInfo parameter, object? serviceKey, IServiceProvider serviceProvider)
    {
        if (serviceKey is not null)
        {
            return serviceProvider.GetRequiredKeyedService(parameter.ParameterType, serviceKey);
        }

        if (parameter.ParameterType == typeof(CancellationToken))
        {
            return serviceProvider.GetService<IHttpRequestContextAccessor>()?.Current?.RequestAborted ?? CancellationToken.None;
        }

        if (parameter.ParameterType == typeof(IServiceProvider))
        {
            return serviceProvider;
        }

        return serviceProvider.GetRequiredService(parameter.ParameterType);
    }

    static object? ResolveQueryArgument(ParameterInfo parameter, QueryArguments queryArguments, FullyQualifiedQueryName queryName)
    {
        var parameterWasProvided = queryArguments.TryGetValue(parameter.Name ?? string.Empty, out var value);
        if (!parameterWasProvided)
        {
            return parameter.HasDefaultValue ? parameter.DefaultValue : null;
        }

        var valueIsEmpty = string.IsNullOrEmpty(value?.ToString());
        if (valueIsEmpty && !CanRepresentEmptyString(parameter.ParameterType))
        {
            return parameter.HasDefaultValue ? parameter.DefaultValue : null;
        }

        return value.ConvertQueryArgument(parameter.ParameterType, parameter.Name ?? "unknown", queryName);
    }

    static bool CanRepresentEmptyString(Type type) => type == typeof(string);

    static bool IsNullableOrOptional(ParameterInfo parameter)
    {
        if (parameter.HasDefaultValue)
        {
            return true;
        }

        var type = parameter.ParameterType;
        if (type.IsValueType)
        {
            return Nullable.GetUnderlyingType(type) is not null;
        }

        if (type.IsConcept())
        {
            var nullabilityInfo = new NullabilityInfoContext().Create(parameter);
            return nullabilityInfo.WriteState is NullabilityState.Nullable;
        }

        return true;
    }

    static bool HasUnappliedFallbackPolicy(IServiceProvider services, bool transportAppliesFallback) =>
        !transportAppliesFallback &&
        services.GetService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Authorization.AuthorizationOptions>>()?.Value.FallbackPolicy is not null;

    static object? UnwrapMvcResult(object? result)
    {
        if (result is null)
        {
            return null;
        }

        if (result is ObjectResult objectResult)
        {
            return objectResult.Value;
        }

        if (result is JsonResult jsonResult)
        {
            return jsonResult.Value;
        }

        var resultType = result.GetType();
        if (resultType.IsGenericType && resultType.GetGenericTypeDefinition() == typeof(ActionResult<>))
        {
            var nestedResult = resultType.GetProperty("Result")?.GetValue(result);
            if (nestedResult is not null)
            {
                return UnwrapMvcResult(nestedResult);
            }

            return resultType.GetProperty("Value")?.GetValue(result);
        }

        return result;
    }

    static string? GetCustomRoute(ControllerActionDescriptor actionDescriptor)
    {
        // Check for Route attribute on method or controller type
        var routeAttribute = actionDescriptor.MethodInfo.GetCustomAttributes(true)
            .FirstOrDefault(a => a.GetType().Name == "RouteAttribute") ??
            actionDescriptor.ControllerTypeInfo.GetCustomAttributes(true)
            .FirstOrDefault(a => a.GetType().Name == "RouteAttribute");

        if (routeAttribute != null)
        {
            var routeProperty = routeAttribute.GetType().GetProperty("Route");
            return routeProperty?.GetValue(routeAttribute) as string;
        }

        return null;
    }
#pragma warning restore SA1204 // Static members should appear before non-static members
}
