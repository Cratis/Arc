// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore;

/// <summary>
/// Represents a <see cref="Microsoft.EntityFrameworkCore.DbContext"/> added with a connection string.
/// </summary>
/// <param name="DbContextType">The type of the context.</param>
/// <param name="ConnectionString">The connection string it was added with.</param>
internal sealed record DatabaseContextRegistration(Type DbContextType, string ConnectionString);
