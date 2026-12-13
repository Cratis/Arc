// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Cratis.Arc.Chronicle;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable MA0048 // File name must match type name

/// <summary>
/// Reusable xUnit fixture that runs a released Chronicle kernel, the development image with its own MongoDB, in a container
/// shared by every specification of the collection.
/// </summary>
public class ChronicleKernelFixture : IAsyncLifetime
{
    /// <summary>
    /// The kernel image. Rehearsals need a kernel of 19.241.0 or later: it registers rehearsals with their merge setting and
    /// gives each its own event store.
    /// </summary>
    public const string Image = "cratis/chronicle:19.241.0-development";

    const ushort KernelPort = 35000;

    IContainer _container = null!;

    /// <summary>
    /// Gets the connection string to the kernel, with the development client the image accepts.
    /// </summary>
    public string ConnectionString => $"chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:{_container.GetMappedPublicPort(KernelPort)}";

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _container = new ContainerBuilder(Image)
            .WithPortBinding(KernelPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(new KernelHealthWait(KernelPort)))
            .Build();

        await _container.StartAsync();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

/// <summary>
/// Collection definition for the specifications that run against a Chronicle kernel; they share one kernel.
/// </summary>
[CollectionDefinition(Name)]
public class ChronicleKernelCollection : ICollectionFixture<ChronicleKernelFixture>
{
    /// <summary>
    /// The collection name to use in the [Collection] attribute.
    /// </summary>
    public const string Name = "Chronicle kernel";
}
