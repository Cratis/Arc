// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Marks a <see cref="Role"/> type as a system owner role: a role for the organization that owns the solution, such as the
/// staff of the company that runs a service for its customers.
/// </summary>
/// <remarks>
/// <para>
/// A system owner role is surfaced, and can be assigned, only in the system owner tenant. Whatever manages role assignments
/// for the application, such as Cratis Identity, refuses to assign it to anyone in another tenant, and a person who holds it
/// in the system owner tenant holds it in every tenant they enter. The marker only describes the role: it grants it to nobody.
/// </para>
/// <code>
/// [SystemOwnerRole]
/// public class Support : Role;
/// </code>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class SystemOwnerRoleAttribute : Attribute;
