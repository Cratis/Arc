// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// States that a holder of a <see cref="Role"/> also holds another role of the application.
/// </summary>
/// <typeparam name="TRole">The carried <see cref="Role"/>.</typeparam>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CarriesAttribute<TRole> : Attribute
    where TRole : Role;
