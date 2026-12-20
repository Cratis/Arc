// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Images;
using Testcontainers.MsSql;

namespace Cratis.Arc.EntityFrameworkCore.SqlServer;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable MA0048 // File name must match type name

/// <summary>
/// Reusable xUnit fixture that provides a shared SQL Server container across tests.
/// The container is started once and reused for all tests to avoid startup overhead.
/// </summary>
public class SqlServerFixture : IAsyncLifetime
{
    const string Password = "YourStrong@Passw0rd";

    const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    MsSqlContainer _container = null!;

    /// <summary>
    /// Gets the connection string to the SQL Server container.
    /// </summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _container = Build(PullPolicy.Missing);
        try
        {
            await _container.StartAsync();
        }
        catch (DockerImageNotFoundException)
        {
            // The image can vanish from the runner's cache between the existence check and container creation
            // (a concurrent prune), so pull it explicitly once and try again.
            await _container.DisposeAsync();
            _container = Build(PullPolicy.Always);
            await _container.StartAsync();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    static MsSqlContainer Build(Func<ImageInspectResponse, bool> pullPolicy) =>
        new MsSqlBuilder(Image)
            .WithImagePullPolicy(pullPolicy)
            .WithPassword(Password)
            .WithEnvironment("ACCEPT_EULA", "Y")
            .WithEnvironment("MSSQL_SA_PASSWORD", Password)
            .WithPortBinding(1433, true)
            .Build();
}

/// <summary>
/// Collection definition for SQL Server integration tests.
/// Tests sharing this collection will share the same SQL Server container.
/// </summary>
[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    /// <summary>
    /// The collection name to use in [Collection] attribute.
    /// </summary>
    public const string Name = "SQL Server";
}
