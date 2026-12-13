// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.Extensions.Configuration;

namespace Cratis.Arc.Chronicle.Rehearsals;

/// <summary>
/// Reads where Chronicle stores its data from the application's configuration.
/// </summary>
/// <remarks>
/// The keys are those the Chronicle kernel itself is configured with, <c>Cratis:Chronicle:Storage:ConnectionDetails</c> and
/// <c>Cratis:Chronicle:Storage:ConnectionDetailsFile</c>. An application that shares its configuration with the kernel, or
/// that is given the same storage, for instance by Aspire, has them.
/// </remarks>
public static class ChronicleStorage
{
    /// <summary>
    /// The configuration key of the connection details Chronicle stores its data with.
    /// </summary>
    public const string ConnectionDetailsKey = "Cratis:Chronicle:Storage:ConnectionDetails";

    /// <summary>
    /// The configuration key of a file holding the connection details, such as a mounted secret.
    /// </summary>
    public const string ConnectionDetailsFileKey = "Cratis:Chronicle:Storage:ConnectionDetailsFile";

    /// <summary>
    /// Get the <see cref="ChronicleStorageConfiguration"/> of an event store.
    /// </summary>
    /// <param name="configuration">The application's <see cref="IConfiguration"/>, if any.</param>
    /// <param name="eventStore">The name of the event store.</param>
    /// <returns>The <see cref="ChronicleStorageConfiguration"/>; its connection details are empty when the configuration does not have them.</returns>
    public static ChronicleStorageConfiguration ConfigurationFor(IConfiguration? configuration, string eventStore)
    {
        var connectionDetails = configuration?[ConnectionDetailsKey];
        if (string.IsNullOrWhiteSpace(connectionDetails) &&
            configuration?[ConnectionDetailsFileKey] is { Length: > 0 } file &&
            File.Exists(file))
        {
            connectionDetails = File.ReadAllText(file).TrimEnd('\r', '\n');
        }

        return new(eventStore, connectionDetails ?? string.Empty);
    }
}
