// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.ProxyGenerator.Templates;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>
/// Extension methods for working with <see cref="MethodInfo"/>.
/// </summary>
public static class MethodInfoExtensions
{
    /// <summary>
    /// Get the response model for a method.
    /// </summary>
    /// <param name="method">Method to inspect.</param>
    /// <returns>Tuple indicating if there is a response and the response model.</returns>
    public static (bool HasResponse, ModelDescriptor ResponseModel) GetResponseModel(this MethodInfo method) => method.GetResponseModel(true);

    /// <summary>
    /// Get the command type from a method's parameters.
    /// </summary>
    /// <param name="method">Method to inspect.</param>
    /// <returns>The command type if found, otherwise null.</returns>
    public static Type? GetCommandType(this MethodInfo method)
    {
        var parameters = method.GetParameters();

        // For controller-based commands, look for complex types (body parameters)
        // Skip primitives and concepts which are typically route or query parameters
        var bodyParameter = parameters.FirstOrDefault(_ => !_.ParameterType.IsAPrimitiveType() && !_.ParameterType.IsConcept());
        if (bodyParameter != null)
        {
            return bodyParameter.ParameterType;
        }

        // Fall back to first parameter for model-bound commands
        return parameters.FirstOrDefault()?.ParameterType;
    }

    /// <summary>
    /// Get the query type from a method.
    /// </summary>
    /// <param name="method">Method to inspect.</param>
    /// <returns>The query type if this is a query method, otherwise null.</returns>
    public static Type? GetQueryType(this MethodInfo method)
    {
        // For queries, the method itself represents the query, so we use the declaring type
        return method.DeclaringType;
    }

    /// <summary>
    /// Get the roles required to execute a method, extracted from authorization attributes.
    /// </summary>
    /// <param name="method">Method to inspect.</param>
    /// <returns>Collection of role strings required to execute the method.</returns>
    public static IEnumerable<string> GetRoles(this MethodInfo method)
    {
        var roles = new List<string>();
        roles.AddRange(GetRolesFromAttributesData(method.GetCustomAttributesData()));
        if (method.DeclaringType is not null)
        {
            roles.AddRange(GetRolesFromAttributesData(method.DeclaringType.GetCustomAttributesData()));
        }

        return roles.Distinct();
    }

    /// <summary>
    /// Get the roles required from a type, extracted from authorization attributes.
    /// </summary>
    /// <param name="type">Type to inspect.</param>
    /// <returns>Collection of role strings required.</returns>
    public static IEnumerable<string> GetRoles(this Type type)
    {
        return GetRolesFromAttributesData(type.GetCustomAttributesData()).Distinct();
    }

    /// <summary>
    /// Get the response model according to the command's execution path.
    /// </summary>
    /// <param name="method">Method to inspect.</param>
    /// <param name="appliesResponseValueHandlers">True for model-bound execution; false for MVC action outputs.</param>
    /// <returns>Whether there is a response and its model.</returns>
    internal static (bool HasResponse, ModelDescriptor ResponseModel) GetResponseModel(this MethodInfo method, bool appliesResponseValueHandlers)
    {
        var hasResponse = false;
        var responseModel = ModelDescriptor.Empty;

        if (method.ReturnType.IsGenericType && (method.ReturnType.IsAssignableTo<Task>() ||
            method.ReturnType.GetGenericTypeDefinition().FullName == "System.Threading.Tasks.Task`1" ||
            method.ReturnType.GetGenericTypeDefinition().FullName == "System.Threading.Tasks.ValueTask`1"))
        {
            var responseType = method.ReturnType.GetGenericArguments()[0];
            (hasResponse, responseModel) = GetResponseFromType(responseType, appliesResponseValueHandlers);
        }
        else if (method.ReturnType != TypeExtensions._voidType && method.ReturnType != TypeExtensions._taskType &&
            method.ReturnType.FullName != "System.Threading.Tasks.ValueTask")
        {
            (hasResponse, responseModel) = GetResponseFromType(method.ReturnType, appliesResponseValueHandlers);
        }

        return (hasResponse, responseModel);
    }

    /// <summary>
    /// Gets the name of the role a role type stands for: the name <c>[Role(Name = ...)]</c> pins, otherwise the name of the type.
    /// </summary>
    /// <param name="roleType">The role type.</param>
    /// <returns>The role name.</returns>
    static string GetRoleName(Type roleType)
    {
        var pinned = roleType.GetCustomAttributesData()
            .Where(_ => _.AttributeType.FullName == "Cratis.Arc.Authorization.RoleAttribute")
            .SelectMany(_ => _.NamedArguments)
            .FirstOrDefault(_ => _.MemberName == "Name");
        return pinned != default && pinned.TypedValue.Value is string name && !string.IsNullOrWhiteSpace(name) ? name : roleType.Name;
    }

    static IEnumerable<string> GetRolesFromAttributesData(IEnumerable<CustomAttributeData> attributes)
    {
        foreach (var attr in attributes)
        {
            var isAuthorizeAttribute = attr.AttributeType.Name == "AuthorizeAttribute" ||
                              attr.AttributeType.BaseType?.Name == "AuthorizeAttribute";

            if (!isAuthorizeAttribute)
            {
                continue;
            }

            // Named-argument form, e.g. [Authorize(Roles = "Librarian")].
            var rolesArg = attr.NamedArguments.FirstOrDefault(a => a.MemberName == "Roles");
            if (rolesArg != default && rolesArg.TypedValue.Value is string rolesStr && !string.IsNullOrEmpty(rolesStr))
            {
                foreach (var role in rolesStr.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    yield return role;
                }
            }

            // Type form, e.g. [Roles<Librarian>] or [Roles<Librarian, Admin>], where the roles are the types the attribute is closed over.
            if (attr.AttributeType.IsGenericType && attr.AttributeType.Name.StartsWith("RolesAttribute`", StringComparison.Ordinal))
            {
                foreach (var roleType in attr.AttributeType.GetGenericArguments())
                {
                    yield return GetRoleName(roleType);
                }
            }

            // Constructor form, e.g. [Roles("Librarian", "Admin")] where the attribute takes a params string[].
            if (attr.ConstructorArguments.Count > 0 &&
                attr.ConstructorArguments[0].Value is IReadOnlyCollection<CustomAttributeTypedArgument> roleArgs)
            {
                foreach (var role in roleArgs.Select(a => a.Value as string).Where(r => !string.IsNullOrEmpty(r)))
                {
                    yield return role!;
                }
            }
        }
    }

    static (bool HasResponse, ModelDescriptor ResponseModel) GetResponseFromType(Type type, bool appliesResponseValueHandlers)
    {
        if (appliesResponseValueHandlers)
        {
            if (type.ContainsBareCommandOperationCollection())
            {
                throw new UnsupportedCommandOperationCollection(type);
            }

            if (type.IsServerHandledCommandResponseValue())
            {
                return (false, ModelDescriptor.Empty);
            }
        }

        if (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple"))
        {
            return GetResponseFromCandidate(type.GetBestTupleType(appliesResponseValueHandlers));
        }

        if (type.IsCratisMonad() || type.IsOneOf() || type.IsNativeUnion())
        {
            return GetResponseFromCandidate(type.GetBestOneOfResponseType(appliesResponseValueHandlers));
        }

        return (true, type.ToModelDescriptor());
    }

    static (bool HasResponse, ModelDescriptor ResponseModel) GetResponseFromCandidate(Type? type) =>
        type is null ? (false, ModelDescriptor.Empty) : (true, type.ToModelDescriptor());
}
