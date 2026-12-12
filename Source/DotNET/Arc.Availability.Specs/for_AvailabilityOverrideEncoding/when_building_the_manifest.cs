// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Overrides;

namespace Cratis.Arc.Availability.for_AvailabilityOverrideEncoding;

public class when_building_the_manifest : Specification
{
    AvailabilityOverrideManifest _manifest;

    void Because() => _manifest = given.the_published_vector.Manifest;

    [Fact] void should_order_audiences_before_parts_each_sorted_ordinal() => _manifest.Entries.ShouldContainOnly("audience:Plus", "audience:Preview", "part:Fleet", "part:Fleet/Billing");
    [Fact] void should_name_the_entries_with_the_published_version() => _manifest.Version.ShouldEqual(given.the_published_vector.ManifestVersion);
    [Fact] void should_keep_the_entries_in_order() => _manifest.Entries[0].ShouldEqual("audience:Plus");
}
