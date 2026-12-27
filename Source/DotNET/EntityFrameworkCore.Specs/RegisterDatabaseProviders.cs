// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore;

#pragma warning disable CA2255 // The ModuleInitializer attribute should not be used in libraries

/// <summary>
/// Registers the database providers for the whole spec process; most specs here configure a database directly.
/// </summary>
static class RegisterDatabaseProviders
{
    [ModuleInitializer]
    internal static void Register() => new ServiceCollection()
        .AddSqliteDatabaseProvider()
        .AddSqlServerDatabaseProvider()
        .AddPostgreSqlDatabaseProvider();
}
