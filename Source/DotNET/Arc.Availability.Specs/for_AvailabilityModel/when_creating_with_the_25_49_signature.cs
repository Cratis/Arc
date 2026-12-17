// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityModel;

#pragma warning disable CS0618 // Exercises the overload kept for 25.49 callers

/// <summary>
/// Callers compiled against 25.49 and earlier create the model without an override manifest.
/// </summary>
public class when_creating_with_the_25_49_signature : Specification
{
    AvailabilityModel _model;

    void Because() => _model = AvailabilityModel.From(AvailabilityOverrides.None, null, null);

    [Fact] void should_carry_no_override_entries() => _model.Entries.ShouldBeEmpty();
    [Fact] void should_use_the_version_of_the_empty_manifest() => _model.ManifestVersion.ShouldEqual(AvailabilityOverrideManifest.Empty.Version);
}
