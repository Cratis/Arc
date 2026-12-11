// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.Configuration;

/// <summary>
/// Represents an integration whose configuration can differ per rehearsal, reported at startup.
/// </summary>
/// <param name="Name">The name of the integration, such as the type of its options or service.</param>
/// <param name="Section">The configuration section it is configured from.</param>
public record RehearsalIntegration(string Name, string Section);
