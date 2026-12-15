// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Queries.ModelBound;

/// <summary>
/// The exception that is thrown when a <see cref="CallerIdentityAttribute"/> is placed on a parameter of an unsupported type.
/// </summary>
/// <param name="parameter">The offending parameter.</param>
public sealed class InvalidCallerIdentityParameter(ParameterInfo parameter)
    : Exception($"Parameter '{parameter.Name}' of '{parameter.Member.DeclaringType}.{parameter.Member.Name}' is marked [CallerIdentity] but is a {parameter.ParameterType}; use string, IdentityId or IdentityUserName.");
