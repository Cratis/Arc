// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// Factory for creating <see cref="IDatabaseChangeNotifier"/> instances based on database type.
/// </summary>
/// <param name="services">The <see cref="IServiceProvider"/> the database providers resolve what their notifiers need from.</param>
public class DatabaseChangeNotifierFactory(IServiceProvider services) : IDatabaseChangeNotifierFactory
{
    /// <inheritdoc/>
    public IDatabaseChangeNotifier Create(DatabaseType databaseType, string connectionString)
    {
        return DatabaseProviders.For(databaseType).CreateChangeNotifier(connectionString, services);
    }
}
