// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Arc.Queries;

/// <summary>
/// The access metadata of a query that query hub admission resolves once per query.
/// </summary>
/// <param name="AllowsAnonymous">Whether the query allows anonymous endpoint access.</param>
/// <param name="CredentialTarget">The operation to check for rejected credentials, or null for an ordinary anonymous query.</param>
internal sealed record QueryAccess(bool AllowsAnonymous, MemberInfo? CredentialTarget);
