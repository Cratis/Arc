// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Represents where Chronicle stores the data of the application's event store, as far as the application's configuration tells.
/// </summary>
/// <param name="EventStore">The name of the event store.</param>
/// <param name="ConnectionDetails">The connection details Chronicle stores its data with, <c>Cratis:Chronicle:Storage:ConnectionDetails</c>;
/// empty when the application's configuration does not have them.</param>
/// <remarks>
/// Read model stores read the instances a rehearsal or branch removed from where Chronicle keeps them, with its event store
/// data. The Chronicle integration registers it.
/// </remarks>
public record ChronicleStorageConfiguration(string EventStore, string ConnectionDetails);
