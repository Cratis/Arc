// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityOverrideEncoding.given;

/// <summary>
/// The v1 override vector published in the availability documentation, computed by an independent producer.
/// </summary>
public static class the_published_vector
{
    public const string ManifestVersion = "69cd5d8b63aa83f5";

    public const string Encoded = $"v1.{ManifestVersion}.gQ";

    public static AvailabilityOverrideManifest Manifest => AvailabilityOverrideManifest.From(["Preview", "Plus"], ["Fleet/Billing", "Fleet"]);
}
